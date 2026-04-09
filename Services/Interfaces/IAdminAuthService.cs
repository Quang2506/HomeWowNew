using System.Threading.Tasks;

namespace Services.Interfaces
{
    public interface IAdminAuthService
    {
        Task<(bool Ok, int UserId, string DisplayName, string Role, string Message)> ValidateAdminLoginAsync(
            string emailOrPhone,
            string password);
    }
}