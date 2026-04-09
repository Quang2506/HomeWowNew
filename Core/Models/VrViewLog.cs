using System;

namespace Core.Models
{
    public class VrViewLog
    {
        public int Id { get; set; }


    public int PropertyId { get; set; }

        public string SceneKey { get; set; }

        public double Pitch { get; set; }

        public double Yaw { get; set; }

        public DateTime Time { get; set; }
    }


}
