using dndhelper.Authentication.Interfaces;
using dndhelper.Services.Interfaces;
using dndhelper.Repositories;
using dndhelper.Repositories.Interfaces;
using dndhelper.Utils;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace dndhelper.Authentication
{
    /// <summary>
    /// Provides authentication services for users.
    /// </summary>
    public class AuthService : IAuthService
    {
        private readonly IUserService _userService;
        private readonly IConfiguration _config;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly LoginThrottle _throttle;
        private readonly ILogger _logger;
        private readonly IUserRepository _users;
        private readonly RefreshSessionRepository _sessions;

        private static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(30);
        private static readonly TimeSpan RotationRetryWindow = TimeSpan.FromSeconds(30);

        // Checked when the username doesn't exist, so a miss takes as long as a wrong password (no timing-based account discovery).
        private static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString());

        public AuthService(IUserService userService, IConfiguration config, IHttpContextAccessor httpContextAccessor,
            LoginThrottle throttle, ILogger logger, IUserRepository users, RefreshSessionRepository sessions)
        {
            _throttle = throttle ?? throw new ArgumentNullException(nameof(throttle));
            _logger = logger ?? throw CustomExceptions.ThrowArgumentNullException(Log.Logger, nameof(logger));
            _config = config ?? throw CustomExceptions.ThrowArgumentNullException(_logger, nameof(config));
            _userService = userService ?? throw CustomExceptions.ThrowArgumentNullException(_logger, nameof(userService));
            _httpContextAccessor = httpContextAccessor ?? throw CustomExceptions.ThrowArgumentNullException(_logger, nameof(httpContextAccessor));
            _users = users;
            _sessions = sessions;
        }

        public async Task<AuthSession> AuthenticateAsync(string username, string password, bool createRefreshSession)
        {
            ValidateCredentials(username, password);

            var lockedFor = _throttle.LockedFor(username);
            if (lockedFor != null)
            {
                _logger.Warning("Sign-in blocked for locked username: {Username}", username);
                throw new RateLimitException($"Too many failed sign-ins. Try again in {Math.Ceiling(lockedFor.Value.TotalMinutes)} minutes.")
                {
                    RetryAfter = lockedFor,
                };
            }

            User? user;
            try
            {
                user = await _userService.GetByUsernameAsync(username);
            }
            catch (NotFoundException)
            {
                user = null; // same 401 as a wrong password, so sign-in never reveals whether an account exists
            }

            if (user == null)
            {
                BCrypt.Net.BCrypt.Verify(password, DummyHash);
                _throttle.Failed(username);
                _logger.Warning("User not found with username: {Username}", username);
                CustomExceptions.ThrowUnauthorizedAccessException(_logger, nameof(username));
            }

            if (!IsValidUser(user, password))
            {
                _throttle.Failed(username);
                CustomExceptions.ThrowUnauthorizedAccessException(_logger, nameof(username));
            }

            _throttle.Succeeded(username);

            if (user!.IsActive != UserStatus.Active || user.IsDeleted)
            {
                _logger.Warning("User {Username} is inactive.", username);
                CustomExceptions.ThrowUnauthorizedAccessException(_logger, nameof(user.IsActive));
            }

            await _userService.RefreshLastLogin(username);
            if (!createRefreshSession)
                return new AuthSession(GenerateJwtToken(user));

            var id = Guid.NewGuid().ToString("N");
            var secret = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
            var expiresAt = DateTime.UtcNow + RefreshLifetime;
            await _sessions.InsertAsync(new RefreshSession
            {
                Id = id,
                UserId = user.Id,
                PasswordVersion = Hash(user.PasswordHash),
                TokenHash = Hash(secret),
                ExpiresAt = expiresAt,
            });
            return new AuthSession(GenerateJwtToken(user, id), $"{id}.{secret}", expiresAt);
        }

        public async Task<AuthSession?> RefreshAsync(string refreshToken, string sessionId)
        {
            if (!TryReadRefreshToken(refreshToken, sessionId, out var secret))
                return null;

            var now = DateTime.UtcNow;
            var hash = Hash(secret);
            var session = await _sessions.FindAsync(sessionId, now);
            if (session == null || (session.TokenHash != hash && session.PreviousTokenHash != hash))
                return null;

            var user = await _users.GetActiveForAuthenticationAsync(session.UserId);
            if (user == null || Hash(user.PasswordHash) != session.PasswordVersion)
            {
                await _sessions.RevokeAsync(sessionId, hash);
                return null;
            }

            var nextSecret = Base64UrlEncoder.Encode(HMACSHA256.HashData(
                SigningKey(), Encoding.UTF8.GetBytes($"refresh:{sessionId}:{secret}")));
            var nextHash = Hash(nextSecret);
            var expiresAt = now + RefreshLifetime;
            if (session.TokenHash == hash && now - session.RotatedAt >= RotationRetryWindow)
            {
                if (await _sessions.RotateAsync(session, nextHash, now, expiresAt))
                    return new AuthSession(GenerateJwtToken(user, sessionId), $"{sessionId}.{nextSecret}", expiresAt);

                session = await _sessions.FindAsync(sessionId, now);
            }

            // Concurrent requests and lost responses can recover the same rotation briefly.
            if (session == null || DateTime.UtcNow - session.RotatedAt >= RotationRetryWindow)
                return null;
            if (session.TokenHash == hash)
                return new AuthSession(GenerateJwtToken(user, sessionId), refreshToken, session.ExpiresAt);
            if (session.PreviousTokenHash == hash && session.TokenHash == nextHash)
                return new AuthSession(GenerateJwtToken(user, sessionId), $"{sessionId}.{nextSecret}", session.ExpiresAt);
            return null;
        }

        public Task RevokeAsync(string refreshToken, string sessionId) => TryReadRefreshToken(refreshToken, sessionId, out var secret)
            ? _sessions.RevokeAsync(sessionId, Hash(secret))
            : Task.CompletedTask;

        private static bool TryReadRefreshToken(string token, string sessionId, out string secret)
        {
            secret = string.Empty;
            if (token.Length != 76 || token[32] != '.' || !token.AsSpan(0, 32).SequenceEqual(sessionId))
                return false;
            secret = token[33..];
            return true;
        }

        private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

        private byte[] SigningKey() => Encoding.UTF8.GetBytes(
            _config["Jwt:Key"] ?? throw new InvalidOperationException("JWT key not configured."));

        /// <summary>
        /// Registers a new user.
        /// </summary>
        public async Task RegisterAsync(string username, string password)
        {
            ValidateCredentials(username, password);

            if (await _userService.CheckExistsByUsername(username))
            {
                _logger.Warning("User already exists with username: {Username}", username);
                CustomExceptions.ThrowInvalidOperationException(_logger, nameof(username));
            }

            var user = CreateNewUser(username, password);
            await _userService.CreateAsync(user);
            _logger.Information("User registered successfully: {Username}", username);
        }

        /// <summary>
        /// Retrieves the user ID from the current JWT token.
        /// </summary>
        public string GetUserIdFromToken()
        {
            var userId = _httpContextAccessor.HttpContext?.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            _logger.Debug("Retrieved user ID: {UserId} from token.", userId);
            return userId ?? string.Empty;
        }

        /// <summary>
        /// Retrieves the user object from the current JWT token.
        /// </summary>
        public async Task<User> GetUserFromTokenAsync()
        {
            var userId = GetUserIdFromToken();
            if (string.IsNullOrWhiteSpace(userId))
            {
                CustomExceptions.ThrowUnauthorizedAccessException(_logger, nameof(userId));
            }

            var user = await _userService.GetByIdAsync(userId);
            if (user == null)
            {
                _logger.Warning("Could not find user with ID: {UserId}", userId);
                CustomExceptions.ThrowNotFoundException(_logger, nameof(userId));
            }
            _logger.Debug("User retrieved from token: {Username}", user!.Username);
            return user;
        }

        /// <summary>
        /// Changes the current user's password (requires valid current password).
        /// </summary>
        public async Task ChangePasswordAsync(string currentPassword, string newPassword)
        {
            if (string.IsNullOrWhiteSpace(currentPassword))
                CustomExceptions.ThrowArgumentException(_logger, nameof(currentPassword));
            if (string.IsNullOrWhiteSpace(newPassword))
                CustomExceptions.ThrowArgumentException(_logger, nameof(newPassword));

            var user = await GetUserFromTokenAsync();

            if (!BCrypt.Net.BCrypt.Verify(currentPassword, user.PasswordHash))
            {
                _logger.Warning("Invalid current password for user {Username}", user.Username);
                CustomExceptions.ThrowUnauthorizedAccessException(_logger, nameof(currentPassword));
            }

            if (BCrypt.Net.BCrypt.Verify(newPassword, user.PasswordHash))
            {
                _logger.Warning("New password is the same as the current one for user {Username}", user.Username);
                CustomExceptions.ThrowArgumentException(_logger, nameof(newPassword));
            }

            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);

            await _userService.UpdateAsync(user);

            _logger.Information("Password changed successfully for user {Username}", user.Username);
        }

        /// <summary>
        /// Resets the specified user's password without requiring the old password.
        /// Intended for admin / forgot-password flows.
        /// </summary>
        public async Task ResetPasswordAsync(string username, string newPassword)
        {
            if (string.IsNullOrWhiteSpace(username))
                CustomExceptions.ThrowArgumentException(_logger, nameof(username));
            if (string.IsNullOrWhiteSpace(newPassword))
                CustomExceptions.ThrowArgumentException(_logger, nameof(newPassword));

            var user = await _userService.GetByUsernameAsync(username);
            if (user == null)
            {
                _logger.Warning("Attempted password reset for non-existent user: {Username}", username);
                CustomExceptions.ThrowNotFoundException(_logger, nameof(username));
            }

            if (BCrypt.Net.BCrypt.Verify(newPassword, user.PasswordHash))
            {
                _logger.Warning("Reset password is the same as existing password for user {Username}", user.Username);
                CustomExceptions.ThrowArgumentException(_logger, nameof(newPassword));
            }

            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);

            await _userService.UpdateAsync(user);

            _logger.Information("Password reset successfully for user {Username}", user.Username);
        }

        private void ValidateCredentials(string username, string password)
        {
            if (string.IsNullOrWhiteSpace(username))
                CustomExceptions.ThrowArgumentException(_logger, nameof(username));
            if (string.IsNullOrWhiteSpace(password))
                CustomExceptions.ThrowArgumentException(_logger, nameof(password));
        }

        private bool IsValidUser(User? user, string password)
        {
            return user != null && BCrypt.Net.BCrypt.Verify(password, user.PasswordHash);
        }

        private string GenerateJwtToken(User user, string? sessionId = null)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id),
                new Claim(ClaimTypes.Name, user.Username),
                new Claim(ClaimTypes.Email, user.Email ?? string.Empty),
                new Claim("IsActive", user.IsActive.ToString())
            };
            if (sessionId != null)
                claims.Add(new Claim(JwtRegisteredClaimNames.Sid, sessionId));

            if (user.Roles != null && user.Roles.Any())
            {
                claims.AddRange(user.Roles.Select(r => new Claim(ClaimTypes.Role, r.ToString())));
            }
            else
            {
                claims.Add(new Claim(ClaimTypes.Role, UserRole.User.ToString()));
            }

            var tokenDescriptor = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(claims),
                Expires = DateTime.UtcNow.AddMinutes(sessionId == null ? 1440 : 15),
                Issuer = _config["Jwt:Issuer"],
                Audience = _config["Jwt:Audience"],
                SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(SigningKey()), SecurityAlgorithms.HmacSha256Signature)
            };

            var tokenHandler = new JwtSecurityTokenHandler();
            var token = tokenHandler.CreateToken(tokenDescriptor);
            return tokenHandler.WriteToken(token);
        }

        private User CreateNewUser(string username, string password)
        {
            return new User
            {
                Username = username,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
                DateCreated = DateTime.UtcNow,
                LastLogin = null,
            };
        }
    }
}
