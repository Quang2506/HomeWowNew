using System.ComponentModel.DataAnnotations;
using System.Web;

namespace HomeNow.ViewModels.Admin
{
    public class VrUploadViewModel
    {
        [Required]
        public int PropertyId { get; set; }

        [Required]
        [Display(Name = "Scene Key")]
        public string SceneKey { get; set; }

        [Required]
        [Display(Name = "Title")]
        public string Title { get; set; }

        [Display(Name = "Set as Default")]
        public bool IsDefault { get; set; }

        [Required]
        [Display(Name = "Panorama Image")]
        public HttpPostedFileBase PanoramaFile { get; set; }

        // optional preview
        public HttpPostedFileBase PreviewFile { get; set; }

        // default view
        public double Hfov { get; set; } = 110;
        public double Pitch { get; set; } = 0;
        public double Yaw { get; set; } = 0;
    }
}