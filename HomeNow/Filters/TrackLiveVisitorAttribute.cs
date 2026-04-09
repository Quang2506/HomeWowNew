using System.Web.Mvc;
using Services.Implementations;

namespace HomeNow.Filters
{
    public class TrackLiveVisitorAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            LiveVisitorService.Touch(filterContext.HttpContext);
            base.OnActionExecuting(filterContext);
        }
    }
}