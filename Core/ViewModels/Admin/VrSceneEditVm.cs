using System.ComponentModel.DataAnnotations;

namespace Core.ViewModels.Admin
{
    public class VrSceneEditVm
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

        // ảnh pano đã upload (controller set url)
        public string PanoramaUrl { get; set; }

        // ===== thêm để hỗ trợ multires, không phá logic cũ =====
        public string PanoType { get; set; }
        public string PreviewUrl { get; set; }

        public int TileResolution { get; set; } = 512;
        public int MaxLevel { get; set; } = 5;
        public int CubeResolution { get; set; } = 0;

        public string MrPath { get; set; } = "/%l/%s%y_%x";
        public string MrFallbackPath { get; set; } = "/fallback/%s";
        public string MrExtension { get; set; } = "jpg";
    }
}