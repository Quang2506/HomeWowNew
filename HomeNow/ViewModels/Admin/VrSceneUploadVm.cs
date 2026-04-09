using System.ComponentModel.DataAnnotations;
using System.Web;

namespace HomeNow.ViewModels.Admin
{
    public class VrSceneUploadVm
    {
        public int? Id { get; set; }

        [Required]
        public int PropertyId { get; set; }

        [Required(ErrorMessage = "Scene Key is required")]
        [MaxLength(50)]
        public string SceneKey { get; set; }

        [Required(ErrorMessage = "Scene Title is required")]
        [MaxLength(100)]
        public string Title { get; set; }

        public bool IsDefault { get; set; }

        public double Hfov { get; set; } = 110;
        public double Pitch { get; set; } = 0;
        public double Yaw { get; set; } = 0;

        // Upload file chỉ nằm ở Web
        public HttpPostedFileBase PanoramaFile { get; set; }

        // url lưu DB
        public string PanoramaUrl { get; set; }
    }
}