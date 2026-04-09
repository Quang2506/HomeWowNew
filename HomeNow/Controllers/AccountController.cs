using Core.Models;
using Core.Resources;
using Services.Implementations;
using Services.Interfaces;
using System;
using System.Text.RegularExpressions;
using System.Web;
using System.Web.Mvc;
using System.Web.Security;

namespace HomeNow.Controllers
{
    public class AccountController : Controller
    {
        private readonly IUserService _userService;

        public AccountController()
        {
            _userService = new UserService();
        }

        private static string GetDeepestMessage(Exception ex)
        {
            if (ex == null) return "Unknown error.";

            while (ex.InnerException != null)
                ex = ex.InnerException;

            return ex.Message;
        }

        private void SignInUser(User user)
        {
            var displayName = !string.IsNullOrWhiteSpace(user.DisplayName)
                ? user.DisplayName
                : (!string.IsNullOrWhiteSpace(user.Email) ? user.Email : user.PhoneNumber);

            Session["CurrentUserId"] = user.Id;
            Session["UserId"] = user.Id;
            Session["CurrentUserName"] = displayName;

            var ticket = new FormsAuthenticationTicket(
                1,
                user.Id.ToString(),
                DateTime.Now,
                DateTime.Now.AddDays(7),
                true,
                "",
                FormsAuthentication.FormsCookiePath
            );

            var encrypted = FormsAuthentication.Encrypt(ticket);

            var cookie = new HttpCookie(FormsAuthentication.FormsCookieName, encrypted)
            {
                HttpOnly = true,
                Expires = ticket.Expiration
            };

            Response.Cookies.Remove(FormsAuthentication.FormsCookieName);
            Response.Cookies.Add(cookie);
        }

        private static string NormalizeVietnamPhone(string phone)
        {
            phone = (phone ?? "").Trim();
            phone = Regex.Replace(phone, @"[\s\.\-]", "");

            if (phone.StartsWith("+84"))
            {
                phone = "0" + phone.Substring(3);
            }
            else if (phone.StartsWith("84") && phone.Length >= 11)
            {
                phone = "0" + phone.Substring(2);
            }

            return phone;
        }

        private static bool IsValidEmailFormat(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return false;

            return Regex.IsMatch(
                email.Trim(),
                @"^[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}$",
                RegexOptions.IgnoreCase
            );
        }

        private static bool IsValidVietnamPhone(string phone)
        {
            if (string.IsNullOrWhiteSpace(phone)) return false;

            phone = NormalizeVietnamPhone(phone);

            return Regex.IsMatch(phone, @"^0(3|5|7|8|9)\d{8}$");
        }

        [HttpPost]
        [AllowAnonymous]
        public JsonResult LoginAjax(string loginName, string password)
        {
            try
            {
                loginName = (loginName ?? "").Trim();

                if (string.IsNullOrWhiteSpace(loginName) || string.IsNullOrWhiteSpace(password))
                {
                    return Json(new
                    {
                        success = false,
                        message = AuthTexts.Msg_InvalidCredentials
                    });
                }

                if (loginName.Contains("@"))
                {
                    loginName = loginName.ToLowerInvariant();
                }
                else
                {
                    loginName = NormalizeVietnamPhone(loginName);
                }

                var user = _userService.ValidateLogin(loginName, password);
                if (user == null)
                {
                    return Json(new
                    {
                        success = false,
                        message = AuthTexts.Msg_InvalidCredentials
                    });
                }

                if (!string.Equals(user.Status, "active", StringComparison.OrdinalIgnoreCase))
                {
                    return Json(new
                    {
                        success = false,
                        message = "Tài khoản chưa được kích hoạt."
                    });
                }

                SignInUser(user);

                return Json(new
                {
                    success = true
                });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = GetDeepestMessage(ex)
                });
            }
        }

        [HttpPost]
        [AllowAnonymous]
        public JsonResult RegisterAjax(string email, string phoneNumber, string displayName, string password, string confirmPassword)
        {
            try
            {
                email = (email ?? "").Trim().ToLowerInvariant();
                phoneNumber = NormalizeVietnamPhone(phoneNumber);
                displayName = (displayName ?? "").Trim();

                if (string.IsNullOrWhiteSpace(email) ||
                    string.IsNullOrWhiteSpace(displayName) ||
                    string.IsNullOrWhiteSpace(password) ||
                    string.IsNullOrWhiteSpace(confirmPassword))
                {
                    return Json(new
                    {
                        success = false,
                        needVerify = false,
                        message = "Vui lòng nhập đầy đủ thông tin."
                    });
                }

                if (!IsValidEmailFormat(email))
                {
                    return Json(new
                    {
                        success = false,
                        needVerify = false,
                        message = "Email không đúng định dạng."
                    });
                }

                if (!string.IsNullOrWhiteSpace(phoneNumber) && !IsValidVietnamPhone(phoneNumber))
                {
                    return Json(new
                    {
                        success = false,
                        needVerify = false,
                        message = "Số điện thoại Việt Nam không đúng định dạng."
                    });
                }

                if (!string.Equals(password, confirmPassword, StringComparison.Ordinal))
                {
                    return Json(new
                    {
                        success = false,
                        needVerify = false,
                        message = AuthTexts.Msg_PasswordNotMatch
                    });
                }

                if (_userService.IsEmailExists(email))
                {
                    return Json(new
                    {
                        success = false,
                        needVerify = false,
                        message = AuthTexts.Msg_EmailExists
                    });
                }

                if (!string.IsNullOrWhiteSpace(phoneNumber) && _userService.IsPhoneExists(phoneNumber))
                {
                    return Json(new
                    {
                        success = false,
                        needVerify = false,
                        message = AuthTexts.Msg_PhoneExists
                    });
                }

                var user = _userService.CreateOrUpdatePendingUser(email, phoneNumber, displayName, password);
                if (user == null)
                {
                    return Json(new
                    {
                        success = false,
                        needVerify = false,
                        message = AuthTexts.Msg_RegisterFailed
                    });
                }

                SignInUser(user);

                return Json(new
                {
                    success = true,
                    needVerify = false,
                    message = "Đăng ký thành công."
                });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    needVerify = false,
                    message = GetDeepestMessage(ex)
                });
            }
        }

        [HttpPost]
        [AllowAnonymous]
        public JsonResult VerifyEmailOtpAjax(string email, string code)
        {
            try
            {
                User user;
                string error;

                var ok = _userService.VerifyEmailOtp(email, code, out user, out error);
                if (!ok)
                {
                    return Json(new
                    {
                        success = false,
                        message = string.IsNullOrWhiteSpace(error) ? AuthTexts.Msg_VerifyFailed : error
                    });
                }

                SignInUser(user);

                return Json(new
                {
                    success = true,
                    message = AuthTexts.Msg_VerifySuccess
                });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = GetDeepestMessage(ex)
                });
            }
        }

        [HttpPost]
        [AllowAnonymous]
        public JsonResult ResendVerifyOtpAjax(string email)
        {
            try
            {
                string error;
                var ok = _userService.ResendVerifyEmailOtp(email, out error);

                return Json(new
                {
                    success = ok,
                    message = ok
                        ? "OTP đã được gửi lại. Vui lòng nhập trong vòng 1 phút."
                        : (string.IsNullOrWhiteSpace(error) ? AuthTexts.Msg_ResendFailed : error)
                });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = GetDeepestMessage(ex)
                });
            }
        }

        [HttpPost]
        [AllowAnonymous]
        public JsonResult SendResetOtpAjax(string email)
        {
            try
            {
                email = (email ?? "").Trim().ToLowerInvariant();

                if (string.IsNullOrWhiteSpace(email))
                {
                    return Json(new
                    {
                        success = false,
                        message = "Vui lòng nhập email."
                    });
                }

                if (!IsValidEmailFormat(email))
                {
                    return Json(new
                    {
                        success = false,
                        message = "Email không đúng định dạng."
                    });
                }

                string error;
                var ok = _userService.SendResetPasswordOtp(email, out error);

                return Json(new
                {
                    success = ok,
                    message = ok
                        ? "OTP đã được gửi, vui lòng nhập trong vòng 1 phút."
                        : (string.IsNullOrWhiteSpace(error) ? AuthTexts.Msg_SendFailed : error)
                });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = GetDeepestMessage(ex)
                });
            }
        }

        [HttpPost]
        [AllowAnonymous]
        public JsonResult ResetPasswordByOtpAjax(string email, string code, string newPassword, string confirmPassword)
        {
            try
            {
                email = (email ?? "").Trim().ToLowerInvariant();

                if (string.IsNullOrWhiteSpace(email))
                {
                    return Json(new
                    {
                        success = false,
                        message = "Vui lòng nhập email."
                    });
                }

                if (!IsValidEmailFormat(email))
                {
                    return Json(new
                    {
                        success = false,
                        message = "Email không đúng định dạng."
                    });
                }

                if (string.IsNullOrWhiteSpace(newPassword) || !string.Equals(newPassword, confirmPassword, StringComparison.Ordinal))
                {
                    return Json(new
                    {
                        success = false,
                        message = AuthTexts.Msg_PasswordNotMatch
                    });
                }

                string error;
                var ok = _userService.ResetPasswordByOtp(email, code, newPassword, out error);

                return Json(new
                {
                    success = ok,
                    message = ok
                        ? AuthTexts.Msg_ResetSuccess
                        : (string.IsNullOrWhiteSpace(error) ? AuthTexts.Msg_ResetFailed : error)
                });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = GetDeepestMessage(ex)
                });
            }
        }

        [HttpGet]
        public ActionResult Logout()
        {
            FormsAuthentication.SignOut();

            Session["CurrentUserId"] = null;
            Session["UserId"] = null;
            Session["CurrentUserName"] = null;

            Session.Clear();
            Session.Abandon();

            return RedirectToAction("Index", "Home");
        }
    }
}