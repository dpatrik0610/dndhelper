using dndhelper.Database;
using dndhelper.Services.Interfaces;
using dndhelper.Repositories;
using Serilog;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace dndhelper.Services
{
    public class BackupService : IBackupService
    {
        private readonly MongoDbContext _dbContext;
        private readonly ICacheService _cacheService;
        private readonly ILogger _logger;
        private readonly string _mongodumpPath;
        private readonly string _mongorestorePath;

        public BackupService(MongoDbContext dbContext, ICacheService cacheService, ILogger logger)
        {
            _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
            _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _mongodumpPath = ResolveMongoToolPath("MONGODUMP_PATH", "mongodump");
            _mongorestorePath = ResolveMongoToolPath("MONGORESTORE_PATH", "mongorestore", _mongodumpPath);
        }

        public async Task<BackupResult> ExportCollectionAsync(string collectionName, CancellationToken cancellationToken = default)
        {
            ValidateCollection(collectionName);

            var archiveStream = CreateTempStream();
            try
            {
                await DumpCollectionToAsync(collectionName, archiveStream, cancellationToken);
            }
            catch
            {
                await archiveStream.DisposeAsync();
                throw;
            }

            archiveStream.Position = 0;
            _logger.Information("mongodump completed for collection {Collection} ({Bytes} bytes)", collectionName, archiveStream.Length);

            var fileName = $"{collectionName}-dump-{DateTime.UtcNow:yyyyMMddHHmmss}.gz";
            return new BackupResult(archiveStream, fileName, "application/gzip");
        }

        private static void ValidateCollection(string collectionName)
        {
            if (string.IsNullOrWhiteSpace(collectionName))
                throw new ArgumentNullException(nameof(collectionName));
            if (IsSessionCollection(collectionName))
                throw new ArgumentException("Refresh sessions are excluded from backups.", nameof(collectionName));
        }

        private static bool IsSessionCollection(string collectionName) =>
            string.Equals(collectionName, RefreshSessionRepository.CollectionName, StringComparison.OrdinalIgnoreCase);

        private static FileStream CreateTempStream() =>
            new(Path.GetTempFileName(), FileMode.Create, FileAccess.ReadWrite, FileShare.None, 81920,
                FileOptions.DeleteOnClose | FileOptions.Asynchronous);

        private async Task DumpCollectionToAsync(string collectionName, Stream destination, CancellationToken cancellationToken)
        {
            var psi = new ProcessStartInfo
            {
                FileName = _mongodumpPath,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };

            psi.ArgumentList.Add($"--uri={_dbContext.ConnectionString}");
            psi.ArgumentList.Add($"--db={_dbContext.DatabaseName}");
            psi.ArgumentList.Add($"--collection={collectionName}");
            psi.ArgumentList.Add("--archive");
            psi.ArgumentList.Add("--gzip");

            using var process = new Process { StartInfo = psi };

            try
            {
                _logger.Information("Starting mongodump for collection {Collection} on database {Database} using {Executable}", collectionName, _dbContext.DatabaseName, _mongodumpPath);
                process.Start();
            }
            catch (Exception ex)
            {
                _logger.Error(ex,
                    "Failed to start mongodump process. FileName={FileName}, PATH={Path}",
                    _mongodumpPath, Environment.GetEnvironmentVariable("PATH"));
                throw new InvalidOperationException("mongodump is not available on the host. Install MongoDB Database Tools or set MONGODUMP_PATH.", ex);
            }

            await using var _ = cancellationToken.Register(() =>
            {
                if (!process.HasExited)
                    process.Kill();
            });

            var readStdErrTask = process.StandardError.ReadToEndAsync();
            var copyStdOutTask = process.StandardOutput.BaseStream.CopyToAsync(destination, cancellationToken);

            await Task.WhenAll(copyStdOutTask, process.WaitForExitAsync(cancellationToken));
            var stdErr = await readStdErrTask;

            if (process.ExitCode != 0)
            {
                _logger.Error("mongodump failed for collection {Collection}. ExitCode: {ExitCode}. Error: {Error}", collectionName, process.ExitCode, stdErr);
                var detail = string.IsNullOrWhiteSpace(stdErr) ? $"mongodump failed for collection '{collectionName}'." : stdErr.Trim();
                throw new InvalidOperationException(detail);
            }
        }

        public async Task<BackupResult> ExportAllCollectionsAsync(CancellationToken cancellationToken = default)
        {
            var collections = await _dbContext.ListCollectionsAsync(cancellationToken);
            collections.RemoveAll(IsSessionCollection);
            if (collections.Count == 0)
                throw new InvalidOperationException("No collections found to back up.");

            var zipStream = CreateTempStream();
            try
            {
                using var archive = new ZipArchive(zipStream, ZipArchiveMode.Create, leaveOpen: true);
                foreach (var collection in collections)
                {
                    var entry = archive.CreateEntry($"{collection}.gz", CompressionLevel.NoCompression);
                    await using var entryStream = entry.Open();
                    await DumpCollectionToAsync(collection, entryStream, cancellationToken);
                    _logger.Information("mongodump completed for collection {Collection}", collection);
                }
            }
            catch
            {
                await zipStream.DisposeAsync();
                throw;
            }

            zipStream.Position = 0;
            var fileName = $"backup {DateTime.UtcNow:yyyy.MM.dd}.zip";
            _logger.Information("Created zip backup for all collections: {FileName}, {Bytes} bytes", fileName, zipStream.Length);

            return new BackupResult(zipStream, fileName, "application/zip");
        }

        public async Task RestoreCollectionAsync(string collectionName, Stream archiveStream, CancellationToken cancellationToken = default)
        {
            ValidateCollection(collectionName);

            if (archiveStream == null || !archiveStream.CanRead)
                throw new ArgumentException("Archive stream is not readable.", nameof(archiveStream));

            var workingStream = archiveStream;
            if (!archiveStream.CanSeek)
            {
                var buffered = new MemoryStream();
                await archiveStream.CopyToAsync(buffered, cancellationToken);
                buffered.Position = 0;
                workingStream = buffered;
            }
            else
            {
                workingStream.Position = 0;
            }

            var namespaces = await ExtractNamespacesAsync(workingStream, cancellationToken);
            if (namespaces.Count == 0)
                throw new InvalidOperationException("Archive does not contain any collections.");
            if (namespaces.Exists(IsSessionCollection))
                throw new ArgumentException("Refresh sessions cannot be restored.");

            var matchesRequested = namespaces.Exists(ns => ns.Equals(collectionName, StringComparison.OrdinalIgnoreCase));
            if (!matchesRequested)
            {
                var list = string.Join(", ", namespaces);
                throw new InvalidOperationException($"Archive contains collections [{list}] but restore was requested for '{collectionName}'.");
            }

            if (workingStream.CanSeek)
                workingStream.Position = 0;

            var psi = new ProcessStartInfo
            {
                FileName = _mongorestorePath,
                RedirectStandardInput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };

            psi.ArgumentList.Add($"--uri={_dbContext.ConnectionString}");
            psi.ArgumentList.Add($"--nsInclude={_dbContext.DatabaseName}.{collectionName}");
            psi.ArgumentList.Add("--archive");
            psi.ArgumentList.Add("--gzip");
            psi.ArgumentList.Add("--drop");

            using var process = new Process { StartInfo = psi };

            try
            {
                _logger.Information("Starting mongorestore for collection {Collection} on database {Database} using {Executable}", collectionName, _dbContext.DatabaseName, _mongorestorePath);
                process.Start();
            }
            catch (Exception ex)
            {
                _logger.Error(ex,
                    "Failed to start mongorestore process. FileName={FileName}, PATH={Path}",
                    _mongorestorePath, Environment.GetEnvironmentVariable("PATH"));
                throw new InvalidOperationException("mongorestore is not available on the host. Install MongoDB Database Tools or set MONGORESTORE_PATH.", ex);
            }

            await using var _ = cancellationToken.Register(() =>
            {
                if (!process.HasExited)
                    process.Kill();
            });

            var stdErrTask = process.StandardError.ReadToEndAsync();

            try
            {
                await workingStream.CopyToAsync(process.StandardInput.BaseStream, cancellationToken);
                await process.StandardInput.FlushAsync();
                process.StandardInput.Close();
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error writing archive stream to mongorestore stdin for collection {Collection}", collectionName);
                throw;
            }

            await process.WaitForExitAsync(cancellationToken);
            var stdErr = await stdErrTask;

            if (process.ExitCode != 0)
            {
                _logger.Error("mongorestore failed for collection {Collection}. ExitCode: {ExitCode}. Error: {Error}", collectionName, process.ExitCode, stdErr);
                var detail = string.IsNullOrWhiteSpace(stdErr) ? $"mongorestore failed for collection '{collectionName}'." : stdErr.Trim();
                throw new InvalidOperationException(detail);
            }

            _logger.Information("mongorestore completed for collection {Collection}", collectionName);

            var cachePrefix = GetCachePrefix(collectionName);
            _cacheService.ClearByPrefix(cachePrefix);
            _logger.Information("Cache cleared after restoring collection {Collection} using prefix {Prefix}", collectionName, cachePrefix);
        }

        private async Task<List<string>> ExtractNamespacesAsync(Stream archiveStream, CancellationToken cancellationToken)
        {
            var psi = new ProcessStartInfo
            {
                FileName = _mongorestorePath,
                RedirectStandardInput = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false
            };

            psi.ArgumentList.Add("--dryRun");
            psi.ArgumentList.Add("--verbose");
            psi.ArgumentList.Add("--archive");
            psi.ArgumentList.Add("--gzip");

            using var process = new Process { StartInfo = psi };

            try
            {
                _logger.Information("Inspecting archive namespaces via mongorestore --dryRun");
                process.Start();
            }
            catch (Exception ex)
            {
                _logger.Error(ex,
                    "Failed to start mongorestore --dryRun. FileName={FileName}, PATH={Path}",
                    _mongorestorePath, Environment.GetEnvironmentVariable("PATH"));
                throw new InvalidOperationException("mongorestore is not available on the host. Install MongoDB Database Tools or set MONGORESTORE_PATH.", ex);
            }

            await using var _ = cancellationToken.Register(() =>
            {
                if (!process.HasExited)
                    process.Kill();
            });

            var stdErrTask = process.StandardError.ReadToEndAsync();
            var stdOutTask = process.StandardOutput.ReadToEndAsync();

            try
            {
                await archiveStream.CopyToAsync(process.StandardInput.BaseStream, cancellationToken);
                await process.StandardInput.FlushAsync();
                process.StandardInput.Close();
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error writing archive stream to mongorestore --dryRun stdin");
                throw;
            }

            await process.WaitForExitAsync(cancellationToken);
            var stdErr = await stdErrTask;
            var stdOut = await stdOutTask;

            if (process.ExitCode != 0)
            {
                _logger.Error("mongorestore --dryRun failed. ExitCode: {ExitCode}. Error: {Error}", process.ExitCode, stdErr);
                var detail = string.IsNullOrWhiteSpace(stdErr) ? "mongorestore --dryRun failed to read archive." : stdErr.Trim();
                throw new InvalidOperationException(detail);
            }

            var namespaces = ParseNamespaces(stdOut + Environment.NewLine + stdErr);
            _logger.Information("Archive namespaces detected: {Namespaces}", string.Join(", ", namespaces));
            return namespaces;
        }

        private static List<string> ParseNamespaces(string output)
        {
            var regex = new Regex(@"(?<!\S)([A-Za-z0-9_.-]+)\.([A-Za-z0-9_.-]+)(?!\S)", RegexOptions.Compiled);
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            using var reader = new StringReader(output);
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                var match = regex.Match(line);
                while (match.Success)
                {
                    var collection = match.Groups[2].Value;
                    if (!string.IsNullOrWhiteSpace(collection))
                        found.Add(collection);

                    match = match.NextMatch();
                }
            }

            return new List<string>(found);
        }

        private static string GetCachePrefix(string collectionName)
        {
            var prefix = collectionName.Trim();

            if (prefix.EndsWith("ies", StringComparison.OrdinalIgnoreCase))
                return prefix[..^3] + "y";

            if (prefix.EndsWith("s", StringComparison.OrdinalIgnoreCase))
                return prefix[..^1];

            return prefix;
        }

        private static string ResolveMongoToolPath(string envVarName, string toolName, string? siblingToolPath = null)
        {
            var envPath = Environment.GetEnvironmentVariable(envVarName);
            if (!string.IsNullOrWhiteSpace(envPath) && File.Exists(envPath))
            {
                return envPath;
            }

            if (!string.IsNullOrWhiteSpace(siblingToolPath) && Path.IsPathRooted(siblingToolPath))
            {
                var dir = Path.GetDirectoryName(siblingToolPath);
                if (!string.IsNullOrWhiteSpace(dir))
                {
                    var ext = Path.GetExtension(siblingToolPath);
                    var candidate = Path.Combine(dir, string.IsNullOrWhiteSpace(ext) ? toolName : $"{toolName}{ext}");
                    if (File.Exists(candidate))
                        return candidate;
                }
            }

            return toolName;
        }
    }
}
