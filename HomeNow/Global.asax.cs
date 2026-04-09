using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Principal;
using System.Threading;
using System.Web;
using System.Web.Mvc;
using System.Web.Optimization;
using System.Web.Routing;
using System.Web.Security;

namespace HomeNow
{
    public class MvcApplication : System.Web.HttpApplication
    {
        protected void Application_Start()
        {
            AreaRegistration.RegisterAllAreas();
            FilterConfig.RegisterGlobalFilters(GlobalFilters.Filters);
            RouteConfig.RegisterRoutes(RouteTable.Routes);
            BundleConfig.RegisterBundles(BundleTable.Bundles);

            // ===== ADD (không ảnh hưởng logic cũ) =====
            UnityConfig.RegisterComponents();
        }

        // 👇 GIỮ NGUYÊN LOGIC CŨ
        protected void Application_BeginRequest(object sender, EventArgs e)
        {
            // Mặc định: tiếng Việt
            var cultureName = "vi-VN";

            // Đọc cookie lang nếu có
            var cookie = HttpContext.Current.Request.Cookies["lang"];
            if (cookie != null && !string.IsNullOrEmpty(cookie.Value))
            {
                cultureName = cookie.Value;   // vi-VN / en-US / zh-CN
            }

            var culture = CultureInfo.CreateSpecificCulture(cultureName);

            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = culture;
        }

        protected void Application_AuthenticateRequest(object sender, EventArgs e)
        {
            var cookie = Request.Cookies[FormsAuthentication.FormsCookieName];
            if (cookie == null || string.IsNullOrWhiteSpace(cookie.Value)) return;

            try
            {
                var ticket = FormsAuthentication.Decrypt(cookie.Value);
                if (ticket == null) return;

                // userData = "userId|role|displayName"
                var parts = (ticket.UserData ?? "").Split('|');
                var role = parts.Length > 1 ? parts[1] : "";

                var identity = new FormsIdentity(ticket);
                var principal = new GenericPrincipal(identity, string.IsNullOrWhiteSpace(role) ? new string[0] : new[] { role });

                Context.User = principal;
                System.Threading.Thread.CurrentPrincipal = principal;
            }
            catch
            {
                // ignore
            }
        }
    }
}