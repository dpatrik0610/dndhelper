using dndhelper.Authentication;
using dndhelper.Authentication.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Hosting;
using System;
using System.Security.Claims;
using System.Threading.Tasks;

namespace dndhelper.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class AuthController : ControllerBase
    {
        private const string CookieName = "reforged-refresh";
        private const string SessionHeader = "X-Refresh-Session";
        private const string SessionIdHeader = "X-Session-Id";
        private const string CookiePath = "/api/auth/session";
        private readonly IAuthService _authService;
        private readonly bool _secureCookies;

        public AuthController(IAuthService authService, IHostEnvironment environment)
        {
            _authService = authService;
            _secureCookies = !environment.IsDevelopment();
        }

        [HttpPost("register")]
        [EnableRateLimiting(AuthRateLimits.Register)]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        {
            await _authService.RegisterAsync(request.Username, request.Password);

            return await SignIn(request.Username, request.Password);
        }

        [HttpPost("login")]
        [EnableRateLimiting(AuthRateLimits.Login)]
        public Task<IActionResult> Login([FromBody] LoginRequest request) =>
            SignIn(request.Username, request.Password);

        private async Task<IActionResult> SignIn(string username, string password)
        {
            var session = await _authService.AuthenticateAsync(username, password, UsesSession);
            return SetSession(session);
        }

        [HttpPost("refresh")]
        [EnableRateLimiting(AuthRateLimits.Refresh)]
        public async Task<IActionResult> Refresh()
        {
            if (!UsesSession || !Request.Cookies.TryGetValue(CookieName, out var refreshToken))
                return Unauthorized();

            var session = await _authService.RefreshAsync(refreshToken, Request.Headers[SessionIdHeader].ToString());
            return session == null ? Unauthorized() : SetSession(session);
        }

        [HttpPost("logout")]
        [EnableRateLimiting(AuthRateLimits.Refresh)]
        public async Task<IActionResult> Logout()
        {
            if (!UsesSession)
                return BadRequest();

            var sessionId = Request.Headers[SessionIdHeader].ToString();
            if (Request.Cookies.TryGetValue(CookieName, out var refreshToken)
                && sessionId.Length == 32 && refreshToken.StartsWith(sessionId + ".", StringComparison.Ordinal))
            {
                await _authService.RevokeAsync(refreshToken, sessionId);
                Response.Cookies.Delete(CookieName, SessionCookie());
            }

            return NoContent();
        }

        private bool UsesSession => Request.Headers[SessionHeader] == "1";

        private IActionResult SetSession(AuthSession session)
        {
            if (session.RefreshToken != null)
                Response.Cookies.Append(CookieName, session.RefreshToken, SessionCookie(session.RefreshExpiresAt));
            return Ok(new { session.Token });
        }

        private CookieOptions SessionCookie(DateTime? expires = null) => new()
        {
            HttpOnly = true,
            Secure = _secureCookies,
            SameSite = SameSiteMode.Strict,
            Path = CookiePath,
            Expires = expires,
        };

        [HttpGet("me")]
        [Authorize]
        public IActionResult GetMyUserId()
        {
            return Ok(new
            {
                UserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                UserName = User.Identity?.Name,
                IsAuthenticated = User.Identity?.IsAuthenticated ?? false
            });
        }

        [HttpPost("change-password")]
        [Authorize]
        [EnableRateLimiting(AuthRateLimits.Login)] // it checks the current password, so it's a guessing target too
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
        {
            await _authService.ChangePasswordAsync(request.CurrentPassword, request.NewPassword);
            return Ok(new { Message = "Password changed successfully." });
        }

        [HttpPost("reset-password")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
        {
            await _authService.ResetPasswordAsync(request.Username, request.NewPassword);
            return Ok(new { Message = "Password reset successfully." });
        }
    }

    public class ChangePasswordRequest
    {
        public string CurrentPassword { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
    }

    public class ResetPasswordRequest
    {
        public string Username { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
    }
}
