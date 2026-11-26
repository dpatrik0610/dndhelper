using dndhelper.Core;
using dndhelper.Database;
using dndhelper.Repositories.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using System;
using System.IO;
using System.Linq;

// Local runs (Visual Studio, dotnet run) take secrets from .env; Docker passes it with --env-file.
// Variables already set in the real environment win.
var envFile = Path.Combine(Directory.GetCurrentDirectory(), ".env");
if (File.Exists(envFile))
{
    foreach (var raw in File.ReadAllLines(envFile))
    {
        var line = raw.Trim();
        var eq = line.IndexOf('=');
        if (line.StartsWith('#') || eq <= 0) continue;
        var key = line[..eq].Trim();
        if (Environment.GetEnvironmentVariable(key) == null)
            Environment.SetEnvironmentVariable(key, line[(eq + 1)..].Trim().Trim('"'));
    }
}

var builder = WebApplication.CreateBuilder(args);
var MyAllowSpecificOrigins = "_myAllowSpecificOrigins";

builder.Host.UseSerilog();
builder.Services.InjectServices(builder.Configuration);

builder.Services.AddControllers(options =>
    options.Filters.Add<dndhelper.Authorization.CampaignMembershipFilter>());
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSignalR();

builder.Services.AddCors(options =>
{
    options.AddPolicy(MyAllowSpecificOrigins, policy =>
    {
        if (builder.Environment.IsDevelopment())
        {
            policy
                .SetIsOriginAllowed(origin =>
                {
                    var uri = new Uri(origin);
                    return uri.Host == "localhost" || uri.Host == "127.0.0.1";
                })
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        }
        else
        {
            policy
                .WithOrigins(builder.Configuration["AllowedOrigins"]?.Split(",") ?? new[] { "*" })
                .SetIsOriginAllowed(origin => true)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        }
    });
});


var repositoryTypes = builder.Services
    .Where(d => d.ServiceType.Namespace == typeof(IUserRepository).Namespace)
    .Select(d => d.ServiceType)
    .Distinct()
    .ToList();

var app = builder.Build();

// Warm-up: connect to Mongo, seed, and build every repository (which creates its indexes) now,
// so the first requests after a restart don't pay for it. A failure here only logs; that repository retries on first use.
using (var scope = app.Services.CreateScope())
{
    var mongo = scope.ServiceProvider.GetRequiredService<MongoDbContext>();
    if (await mongo.IsHealthyAsync())
    {
        foreach (var type in repositoryTypes)
        {
            try { scope.ServiceProvider.GetRequiredService(type); }
            catch (Exception ex) { Log.Warning(ex, "Warm-up failed for {Repository}", type.Name); }
        }

        try { await scope.ServiceProvider.GetRequiredService<dndhelper.Database.Migrations.SessionModelMigration>().RunAsync(); }
        catch (Exception ex) { Log.Error(ex, "Session model migration failed"); }
        try { await scope.ServiceProvider.GetRequiredService<dndhelper.Database.Migrations.RuleModelMigration>().RunAsync(); }
        catch (Exception ex) { Log.Error(ex, "Rule model migration failed"); }
    }
    else
    {
        Log.Warning("MongoDB unreachable at startup; repositories will connect on first use.");
    }
}

Log.Information("🚀 Application started");

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseMiddleware<ExceptionMiddleware>();

if (!app.Environment.IsDevelopment() && Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") != "true")
{
    app.UseHttpsRedirection();
}

app.UseSerilogRequestLogging();
app.UseCors(MyAllowSpecificOrigins);
app.UseRateLimiter(); // after CORS, so the browser can read a 429
app.UseAuthentication();
app.UseAuthorization();

app.MapHub<NotificationHub>("/hubs/notifications");
app.MapHub<TabletopHub>("/hubs/tabletop");
app.MapHub<ChatHub>("/hubs/chat");
app.MapHealthChecks("/health");
app.MapControllers();

app.Run();
