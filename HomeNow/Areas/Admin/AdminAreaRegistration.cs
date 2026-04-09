using System.Web.Mvc;
namespace HomeNow.Areas.Admin
{
    public class AdminAreaRegistration : AreaRegistration
    {
        public override string AreaName => "Admin";
        public override void RegisterArea(AreaRegistrationContext context)
        {
            var route = context.MapRoute(
                "Admin_default",
                "Admin/{controller}/{action}/{id}",
                new { controller = "Dashboard", action = "Index", id = UrlParameter.Optional },
                new[] { "HomeNow.Areas.Admin.Controllers" }
            );
            //  QUAN TRỌNG: tắt fallback sang namespace khác
            route.DataTokens["UseNamespaceFallback"] = false;
        }
    }
}