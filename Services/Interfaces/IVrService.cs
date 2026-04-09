using Core.Models;
using Core.ViewModels;
using Core.ViewModels.Admin;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Services.Interfaces
{
    public interface IVrService
    {
        // USER
        Task<IList<VrScene>> GetScenesForPropertyAsync(int propertyId);
       
        // ADMIN SCENE CORE
        Task<int> AdminUpsertSceneAsync(
            int propertyId,
            string sceneKey,
            string title,
            bool isDefault,
            string panoType,
            string panoramaUrl,
            string previewUrl,
            int tileResolution,
            int maxLevel,
            int cubeResolution,
            string mrPath,
            string mrFallbackPath,
            string mrExtension,
            double hfov,
            double pitch,
            double yaw
        );

        // ADMIN SCENE
        Task<List<VrScene>> AdminListScenesAsync(int propertyId);
        Task<VrScene> AdminGetSceneAsync(int id);
        Task<VrScene> AdminGetSceneForDeleteAsync(int id);
        Task<VrSceneEditVm> AdminGetSceneEditVmAsync(int id);
        Task<int> AdminCreateSceneAsync(VrSceneEditVm vm);
        Task<int> AdminUpdateSceneAsync(VrSceneEditVm vm);
        Task<bool> AdminDeleteSceneAsync(int id);
        Task<(double Hfov, double Pitch, double Yaw)> AdminGetSceneDefaultViewAsync(
            int propertyId,
            string targetSceneKey
        );

        // ADMIN HOTSPOT
        Task<List<VrHotspot>> AdminListHotspotsAsync(int sceneId);
        Task<VrHotspotEditVm> AdminGetHotspotEditVmAsync(int id);
        Task<int> AdminCreateHotspotAsync(VrHotspotEditVm vm);
        Task AdminUpdateHotspotAsync(VrHotspotEditVm vm);
        Task<bool> AdminDeleteHotspotAsync(int id);

        // MULTIRES
        Task<bool> AdminMarkSceneAsMultiresAsync(
            int sceneId,
            string previewUrl,
            int tileResolution,
            int maxLevel,
            int cubeResolution,
            string mrPath,
            string mrFallbackPath,
            string mrExtension
        );
    }
}