using Core.Models;
using Core.ViewModels.Admin;
using Data;
using Services.Interfaces;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Threading.Tasks;

namespace Services.Implementations
{
    public class VrService : IVrService
    {
        private readonly AppDbContext _db;

        public VrService(AppDbContext db)
        {
            _db = db;
        }

        // =========================
        // USER
        // =========================
        public async Task<IList<VrScene>> GetScenesForPropertyAsync(int propertyId)
        {
            return await _db.VrScenes
                .AsNoTracking()
                .Where(s => s.PropertyId == propertyId)
                .Include(s => s.Translations)
                .Include(s => s.Hotspots.Select(h => h.Translations))
                .OrderByDescending(s => s.IsDefault)
                .ThenBy(s => s.Id)
                .ToListAsync();
        }

        // =========================
        // ADMIN SCENE CORE
        // =========================
        public async Task<int> AdminUpsertSceneAsync(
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
        )
        {
            if (isDefault)
            {
                var olds = await _db.VrScenes
                    .Where(s => s.PropertyId == propertyId && s.IsDefault)
                    .ToListAsync();

                foreach (var s in olds)
                {
                    s.IsDefault = false;
                }
            }

            var exist = await _db.VrScenes
                .FirstOrDefaultAsync(s => s.PropertyId == propertyId && s.SceneKey == sceneKey);

            if (exist == null)
            {
                exist = new VrScene
                {
                    PropertyId = propertyId,
                    SceneKey = sceneKey
                };
                _db.VrScenes.Add(exist);
            }

            exist.Title = title;
            exist.IsDefault = isDefault;

            exist.PanoType = panoType;
            exist.PanoramaUrl = panoramaUrl;
            exist.PreviewUrl = previewUrl;

            exist.TileResolution = tileResolution;
            exist.MaxLevel = maxLevel;
            exist.CubeResolution = cubeResolution;
            exist.MrPath = mrPath;
            exist.MrFallbackPath = mrFallbackPath;
            exist.MrExtension = mrExtension;

            exist.Hfov = hfov;
            exist.Pitch = pitch;
            exist.Yaw = yaw;

            await _db.SaveChangesAsync();
            return exist.Id;
        }

        // =========================
        // ADMIN SCENE
        // =========================
        public async Task<VrScene> AdminGetSceneAsync(int id)
        {
            return await _db.VrScenes.FirstOrDefaultAsync(s => s.Id == id);
        }

        public async Task<VrScene> AdminGetSceneForDeleteAsync(int id)
        {
            return await _db.VrScenes
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<(double Hfov, double Pitch, double Yaw)> AdminGetSceneDefaultViewAsync(
            int propertyId,
            string targetSceneKey)
        {
            var scene = await _db.VrScenes
                .AsNoTracking()
                .FirstOrDefaultAsync(s =>
                    s.PropertyId == propertyId &&
                    s.SceneKey == targetSceneKey);

            if (scene == null)
                return (110, 0, 0);

            return (scene.Hfov, scene.Pitch, scene.Yaw);
        }

        public async Task<List<VrScene>> AdminListScenesAsync(int propertyId)
        {
            return await _db.VrScenes
                .AsNoTracking()
                .Where(x => x.PropertyId == propertyId)
                .OrderByDescending(x => x.IsDefault)
                .ThenBy(x => x.Id)
                .ToListAsync();
        }

        public async Task<VrSceneEditVm> AdminGetSceneEditVmAsync(int id)
        {
            var s = await _db.VrScenes
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id);

            if (s == null) return null;

            return new VrSceneEditVm
            {
                Id = s.Id,
                PropertyId = s.PropertyId,
                SceneKey = s.SceneKey,
                Title = s.Title,
                IsDefault = s.IsDefault,

                Hfov = s.Hfov,
                Pitch = s.Pitch,
                Yaw = s.Yaw,

                PanoramaUrl = s.PanoramaUrl,

                PanoType = s.PanoType,
                PreviewUrl = s.PreviewUrl,
                TileResolution = s.TileResolution,
                MaxLevel = s.MaxLevel,
                CubeResolution = s.CubeResolution,
                MrPath = s.MrPath,
                MrFallbackPath = s.MrFallbackPath,
                MrExtension = s.MrExtension
            };
        }

        public async Task<int> AdminCreateSceneAsync(VrSceneEditVm vm)
        {
            return await AdminUpsertSceneAsync(
                vm.PropertyId,
                vm.SceneKey,
                vm.Title,
                vm.IsDefault,
                "equirectangular",
                vm.PanoramaUrl,
                null,
                512,
                5,
                0,
                "/%l/%s%y_%x",
                "/fallback/%s",
                "jpg",
                vm.Hfov,
                vm.Pitch,
                vm.Yaw
            );
        }

        public async Task<int> AdminUpdateSceneAsync(VrSceneEditVm vm)
        {
            if (!vm.Id.HasValue)
                return await AdminCreateSceneAsync(vm);

            var exist = await _db.VrScenes.FirstOrDefaultAsync(x => x.Id == vm.Id.Value);
            if (exist == null)
                return await AdminCreateSceneAsync(vm);

            return await AdminUpsertSceneAsync(
                exist.PropertyId,
                vm.SceneKey,
                vm.Title,
                vm.IsDefault,
                string.IsNullOrWhiteSpace(exist.PanoType) ? "equirectangular" : exist.PanoType,
                string.IsNullOrWhiteSpace(vm.PanoramaUrl) ? exist.PanoramaUrl : vm.PanoramaUrl,
                exist.PreviewUrl,
                exist.TileResolution,
                exist.MaxLevel,
                exist.CubeResolution,
                string.IsNullOrWhiteSpace(exist.MrPath) ? "/%l/%s%y_%x" : exist.MrPath,
                string.IsNullOrWhiteSpace(exist.MrFallbackPath) ? "/fallback/%s" : exist.MrFallbackPath,
                string.IsNullOrWhiteSpace(exist.MrExtension) ? "jpg" : exist.MrExtension,
                vm.Hfov,
                vm.Pitch,
                vm.Yaw
            );
        }

        public async Task<bool> AdminDeleteSceneAsync(int id)
        {
            var scene = await _db.VrScenes.FirstOrDefaultAsync(x => x.Id == id);
            if (scene == null)
                return false;

            // Xóa translation của chính scene này
            var sceneTranslations = await _db.VrSceneTranslations
                .Where(x => x.SceneId == id)
                .ToListAsync();

            if (sceneTranslations.Count > 0)
            {
                _db.VrSceneTranslations.RemoveRange(sceneTranslations);
            }

            // Xóa hotspot thuộc chính scene này
            var ownHotspots = await _db.VrHotspots
                .Where(h => h.SceneId == id)
                .ToListAsync();

            if (ownHotspots.Count > 0)
            {
                var ownHotspotIds = ownHotspots.Select(x => x.Id).ToList();

                var ownHotspotTranslations = await _db.VrHotspotTranslations
                    .Where(x => ownHotspotIds.Contains(x.HotspotId))
                    .ToListAsync();

                if (ownHotspotTranslations.Count > 0)
                {
                    _db.VrHotspotTranslations.RemoveRange(ownHotspotTranslations);
                }

                _db.VrHotspots.RemoveRange(ownHotspots);
            }

            // Xóa hotspot ở scene khác nhưng đang trỏ tới scene này
            if (!string.IsNullOrWhiteSpace(scene.SceneKey))
            {
                var refHotspots = await _db.VrHotspots
                    .Where(h => h.TargetSceneKey == scene.SceneKey && h.SceneId != id)
                    .ToListAsync();

                if (refHotspots.Count > 0)
                {
                    var refHotspotIds = refHotspots.Select(x => x.Id).ToList();

                    var refHotspotTranslations = await _db.VrHotspotTranslations
                        .Where(x => refHotspotIds.Contains(x.HotspotId))
                        .ToListAsync();

                    if (refHotspotTranslations.Count > 0)
                    {
                        _db.VrHotspotTranslations.RemoveRange(refHotspotTranslations);
                    }

                    _db.VrHotspots.RemoveRange(refHotspots);
                }
            }

            _db.VrScenes.Remove(scene);
            await _db.SaveChangesAsync();
            return true;
        }

        // =========================
        // ADMIN HOTSPOT
        // =========================
        public async Task<List<VrHotspot>> AdminListHotspotsAsync(int sceneId)
        {
            return await _db.VrHotspots
                .AsNoTracking()
                .Where(x => x.SceneId == sceneId)
                .OrderBy(x => x.Id)
                .ToListAsync();
        }

        public async Task<VrHotspotEditVm> AdminGetHotspotEditVmAsync(int id)
        {
            var h = await _db.VrHotspots
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id);

            if (h == null) return null;

            var type = string.IsNullOrEmpty(h.TargetSceneKey) ? "info" : "scene";

            return new VrHotspotEditVm
            {
                Id = h.Id,
                SceneId = h.SceneId,
                Pitch = h.Pitch,
                Yaw = h.Yaw,
                Text = h.Text,
                Type = type,
                TargetSceneKey = h.TargetSceneKey,
                TargetPitch = h.TargetPitch,
                TargetYaw = h.TargetYaw,
                TargetHfov = h.TargetHfov
            };
        }

        public async Task<int> AdminCreateHotspotAsync(VrHotspotEditVm vm)
        {
            var type = string.IsNullOrWhiteSpace(vm.Type) ? "scene" : vm.Type.Trim().ToLower();

            var entity = new VrHotspot
            {
                SceneId = vm.SceneId,
                Pitch = vm.Pitch,
                Yaw = vm.Yaw,
                Text = vm.Text,
                TargetSceneKey = (type == "scene") ? vm.TargetSceneKey : null,
                TargetPitch = vm.TargetPitch,
                TargetYaw = vm.TargetYaw,
                TargetHfov = vm.TargetHfov
            };

            _db.VrHotspots.Add(entity);
            await _db.SaveChangesAsync();
            return entity.Id;
        }

        public async Task AdminUpdateHotspotAsync(VrHotspotEditVm vm)
        {
            if (!vm.Id.HasValue) return;

            var entity = await _db.VrHotspots.FirstOrDefaultAsync(x => x.Id == vm.Id.Value);
            if (entity == null) return;

            var type = string.IsNullOrWhiteSpace(vm.Type) ? "scene" : vm.Type.Trim().ToLower();

            entity.SceneId = vm.SceneId;
            entity.Pitch = vm.Pitch;
            entity.Yaw = vm.Yaw;
            entity.Text = vm.Text;
            entity.TargetSceneKey = (type == "scene") ? vm.TargetSceneKey : null;
            entity.TargetPitch = vm.TargetPitch;
            entity.TargetYaw = vm.TargetYaw;
            entity.TargetHfov = vm.TargetHfov;

            await _db.SaveChangesAsync();
        }

        public async Task<bool> AdminDeleteHotspotAsync(int id)
        {
            var entity = await _db.VrHotspots.FirstOrDefaultAsync(x => x.Id == id);
            if (entity == null) return false;

            _db.VrHotspots.Remove(entity);
            await _db.SaveChangesAsync();
            return true;
        }

        // =========================
        // MULTIRES
        // =========================
        public async Task<bool> AdminMarkSceneAsMultiresAsync(
            int sceneId,
            string previewUrl,
            int tileResolution,
            int maxLevel,
            int cubeResolution,
            string mrPath,
            string mrFallbackPath,
            string mrExtension)
        {
            var scene = await _db.VrScenes.FirstOrDefaultAsync(x => x.Id == sceneId);
            if (scene == null) return false;

            scene.PanoType = "multires";
            scene.PreviewUrl = previewUrl;
            scene.TileResolution = tileResolution;
            scene.MaxLevel = maxLevel;
            scene.CubeResolution = cubeResolution;
            scene.MrPath = mrPath;
            scene.MrFallbackPath = mrFallbackPath;
            scene.MrExtension = mrExtension;

            await _db.SaveChangesAsync();
            return true;
        }
    }
}