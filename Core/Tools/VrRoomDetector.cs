using System;
using System.IO;

namespace Core.Tools
{
    public class VrRoomDetector
    {
        public static string Detect(string file)
        {
            var name = Path.GetFileName(file).ToLower();


            if (name.Contains("kitchen"))
                return "Kitchen";

            if (name.Contains("bed"))
                return "Bedroom";

            if (name.Contains("bath"))
                return "Bathroom";

            if (name.Contains("living"))
                return "Living Room";

            return "Room";
        }
    }


}
