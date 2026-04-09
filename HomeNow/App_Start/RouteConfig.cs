using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Web.Routing;

namespace HomeNow
{
    public class RouteConfig
    {
        public static void RegisterRoutes(RouteCollection routes)
        {
            routes.IgnoreRoute("{resource}.axd/{*pathInfo}");

            // Default route cho USER (khóa namespace + tắt fallback)
            var route = routes.MapRoute(
                name: "Default",
                url: "{controller}/{action}/{id}",
                defaults: new { controller = "Home", action = "Index", id = UrlParameter.Optional },
                namespaces: new[] { "HomeNow.Controllers" }
            );
            //  QUAN TRỌNG: tắt fallback sang namespace khác
            route.DataTokens["UseNamespaceFallback"] = false;
        }
    }
}
