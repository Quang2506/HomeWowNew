using System.Collections.Generic;
using Core.Models;

namespace Core.Tools
{
    public class VrHotspotAutoBuilder
    {

        public static List<VrHotspot> Build(List<VrScene> scenes)
        {

            var list = new List<VrHotspot>();

            for (int i = 0; i < scenes.Count - 1; i++)
            {

                var current = scenes[i];
                var next = scenes[i + 1];

                list.Add(new VrHotspot
                {

                    SceneId = current.Id,
                    TargetSceneKey = next.SceneKey,

                    Pitch = 0,
                    Yaw = 0,

                    TargetPitch = 0,
                    TargetYaw = 180,
                    TargetHfov = 110

                });

            }

            return list;

        }

    }
}