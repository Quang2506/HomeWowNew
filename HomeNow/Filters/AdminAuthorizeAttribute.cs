using System;
using System.Web;
using System.Web.Mvc;
using System.Web.Security;
namespace HomeNow.Filters
{
    public class AdminAuthorizeAttribute : AuthorizeAttribute
    {
        protected override bool AuthorizeCore(HttpContextBase httpContext)
        {
            if (httpContext == null)
                return false;
            var authCookie = httpContext.Request.Cookies[FormsAuthentication.FormsCookieName];
            if (authCookie == null || string.IsNullOrWhiteSpace(authCookie.Value))
                return false;
            try
            {
                var ticket = FormsAuthentication.Decrypt(authCookie.Value);
                if (ticket == null)
                    return false;
                // userData format: userId|role|displayName
                var parts = (ticket.UserData ?? "").Split('|');
                if (parts.Length < 2)
                    return false;
                var role = parts[1];
                return role.Equals("admin", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }
        protected override void HandleUnauthorizedRequest(AuthorizationContext filterContext)
        {
            var request = filterContext.HttpContext.Request;
            var returnUrl = request.RawUrl ?? "~/Admin";
            var loginUrl = VirtualPathUtility.ToAbsolute("~/Admin/Auth/Login");
            filterContext.Result = new RedirectResult(
                loginUrl + "?returnUrl=" + HttpUtility.UrlEncode(returnUrl)
            );
        }
    }
}