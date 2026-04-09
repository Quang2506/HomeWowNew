using Services.Interfaces;
using System;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using System.Web.Security;
using HomeNow.ViewModels.Admin;
namespace HomeNow.Areas.Admin.Controllers
{
    public class AuthController : Controller
    {
        private readonly IAdminAuthService _auth;
        public AuthController(IAdminAuthService auth)
        {
            _auth = auth;
        }
        [AllowAnonymous]
        public ActionResult Login(string returnUrl)
        {
            return View(new AdminLoginVm
            {
                ReturnUrl = returnUrl
            });
        }
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Login(AdminLoginVm vm)
        {
            if (!ModelState.IsValid)
                return View(vm);
            var rs = await _auth.ValidateAdminLoginAsync(vm.EmailOrPhone, vm.Password);
            if (!rs.Ok)
            {
                ModelState.AddModelError("", rs.Message);
                return View(vm);
            }
            // format cũ: userId|role|displayName
            var userData = string.Format(
                "{0}|{1}|{2}",
                rs.UserId,
                rs.Role,
                rs.DisplayName ?? ""
            );
            var ticket = new FormsAuthenticationTicket(
                1,
                rs.UserId.ToString(),
                DateTime.Now,
                DateTime.Now.AddDays(30),
                true,
                userData
            );
            var enc = FormsAuthentication.Encrypt(ticket);
            var cookie = new HttpCookie(FormsAuthentication.FormsCookieName, enc)
            {
                HttpOnly = true,
                Secure = Request.IsSecureConnection,
                Path = FormsAuthentication.FormsCookiePath
            };
            Response.Cookies.Add(cookie);
            if (!string.IsNullOrWhiteSpace(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl))
                return Redirect(vm.ReturnUrl);
            return RedirectToAction("Index", "Property", new { area = "Admin" });
        }
        public ActionResult Logout()
        {
            FormsAuthentication.SignOut();
            var cookie = new HttpCookie(FormsAuthentication.FormsCookieName, "")
            {
                Expires = DateTime.Now.AddDays(-1),
                HttpOnly = true,
                Secure = Request.IsSecureConnection,
                Path = FormsAuthentication.FormsCookiePath
            };
            Response.Cookies.Add(cookie);
            return RedirectToAction("Login", "Auth", new { area = "Admin" });
        }
    }
}