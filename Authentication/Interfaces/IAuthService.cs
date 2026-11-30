using System.Threading.Tasks;

namespace dndhelper.Authentication.Interfaces
{
    public interface IAuthService
    {
        Task<AuthSession> AuthenticateAsync(string username, string password, bool createRefreshSession);
        Task<AuthSession?> RefreshAsync(string refreshToken, string sessionId);
        Task RevokeAsync(string refreshToken, string sessionId);
        Task RegisterAsync(string username, string password);
        string GetUserIdFromToken();
        Task<User> GetUserFromTokenAsync();

        Task ChangePasswordAsync(string currentPassword, string newPassword);
        Task ResetPasswordAsync(string username, string newPassword);
    }
}
