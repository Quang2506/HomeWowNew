using System.Collections.Generic;
using Core.Models;

namespace Core.Tools
{
    public class VrSceneGraphBuilder
    {
        public static List<VrHotspot> Build(List<VrScene> scenes)
        {
            var result = new List<VrHotspot>();


            for (int i = 0; i < scenes.Count - 1; i++)
            {
                var a = scenes[i];
                var b = scenes[i + 1];

                result.Add(new VrHotspot
                {

                    SceneId = a.Id,
                    TargetSceneKey = b.SceneKey,
                    Pitch = 0,
                    Yaw = 0,
                    TargetYaw = 180,
                    TargetPitch = 0,
                    TargetHfov = 110,
                    Text = "Next"

                });

                result.Add(new VrHotspot
                {

                    SceneId = b.Id,
                    TargetSceneKey = a.SceneKey,
                    Pitch = 0,
                    Yaw = 180,
                    TargetYaw = 0,
                    TargetPitch = 0,
                    TargetHfov = 110,
                    Text = "Back"

                });
            }

            return result;
        }
    }


}
