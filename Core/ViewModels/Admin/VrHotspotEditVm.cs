namespace Core.ViewModels.Admin
{
    public class VrHotspotEditVm
    {
        public int? Id { get; set; }
        public int SceneId { get; set; }
        public double Pitch { get; set; }
        public double Yaw { get; set; }
        public string Text { get; set; }

        // "scene" hoặc "info"
        public string Type { get; set; }

        // đúng theo model của bạn
        public string TargetSceneKey { get; set; }
        public double? TargetPitch { get; set; }
        public double? TargetYaw { get; set; }
        public double? TargetHfov { get; set; }
    }
}