using Data;
using Services.Interfaces;
using System;
using System.Data.Entity;
using System.Linq;
using System.Threading.Tasks;


namespace Services.Implementations
{
    public class AdminAuthService : IAdminAuthService
    {
        public async Task<(bool Ok, int UserId, string DisplayName, string Role, string Message)> ValidateAdminLoginAsync(
            string emailOrPhone,
            string password)
        {
            if (string.IsNullOrWhiteSpace(emailOrPhone) || string.IsNullOrWhiteSpace(password))
                return (false, 0, null, null, "Thiếu email/sđt hoặc mật khẩu.");

            var key = emailOrPhone.Trim();

            using (var db = new AppDbContext())
            {
                var user = await db.Users
                    .AsNoTracking()
                    .Where(u =>
                        (u.Email != null && u.Email.ToLower() == key.ToLower()) ||
                        (u.PhoneNumber != null && u.PhoneNumber == key)
                    )
                    .FirstOrDefaultAsync();

                if (user == null)
                    return (false, 0, null, null, "Tài khoản không tồn tại.");

                // chỉ cho admin vào
                var role = (user.Role ?? "user").ToLower();
                if (role != "admin" && role != "superadmin")
                    return (false, 0, null, null, "Tài khoản không có quyền Admin.");

                // trạng thái (tuỳ bạn đang dùng pending/active/blocked…)
                var status = (user.Status ?? "").ToLower();
                if (status == "blocked" || status == "disabled")
                    return (false, 0, null, null, "Tài khoản đang bị khóa.");

                if (string.IsNullOrWhiteSpace(user.PasswordHash))
                    return (false, 0, null, null, "Tài khoản chưa thiết lập mật khẩu.");

                // BCrypt verify
                var ok = BCrypt.Net.BCrypt.Verify(password, user.PasswordHash);
                if (!ok)
                    return (false, 0, null, null, "Sai mật khẩu.");

                return (true, user.Id, user.DisplayName, user.Role, "OK");
            }
        }
    }
}