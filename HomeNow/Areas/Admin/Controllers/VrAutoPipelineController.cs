using System.Text;
using System.Threading.Tasks;
using System.Web.Mvc;
using HomeNow.Filters;
using HomeNow.Services;
using Services.Interfaces;

namespace HomeNow.Areas.Admin.Controllers
{
    [AdminAuthorize]
    public class VrAutoPipelineController : Controller
    {
        private readonly IVrService _vr;

        public VrAutoPipelineController(IVrService vr)
        {
            _vr = vr;
        }

        public async Task<ActionResult> Run(int propertyId)
        {
            var service = new VrAutoPipelineService(_vr);
            var result = await service.RunAsync(propertyId);

            if (result.Success)
            {
                TempData["ok"] = result.Message;
            }
            else
            {
                TempData["pipelineError"] = result.Message;
            }

            if (result.Lines != null && result.Lines.Count > 0)
            {
                var sb = new StringBuilder();
                foreach (var line in result.Lines)
                {
                    sb.AppendLine(line);
                }
                TempData["pipelineLines"] = sb.ToString();
            }

            return RedirectToAction("Index", "VrScene", new { area = "Admin", propertyId = propertyId });
        }
    }
}