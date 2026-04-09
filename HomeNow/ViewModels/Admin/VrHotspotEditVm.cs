using System.ComponentModel.DataAnnotations;

namespace HomeNow.ViewModels.Admin
{
    public class VrHotspotEditVm
    {
        public int? Id { get; set; }

        [Required] public int SceneId { get; set; } // scene hiện tại
        [Required] public string Text { get; set; }

        [Required] public double Pitch { get; set; }
        [Required] public double Yaw { get; set; }

        [Required] public string TargetSceneKey { get; set; } // scene_key của scene đích

        // target view override (optional)
        public double? TargetPitch { get; set; }
        public double? TargetYaw { get; set; }
        public double? TargetHfov { get; set; }

        // Mode: Forward / Back
        public string NavMode { get; set; } = "Forward";
    }
}