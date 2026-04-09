using Core.Models;
using Services.Interfaces;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Hosting;
using System.Web.Script.Serialization;

namespace HomeNow.Services
{
    public class VrAutoPipelineService
    {
        private readonly IVrService _vr;

        public VrAutoPipelineService(IVrService vr)
        {
            _vr = vr;
        }

        public async Task<VrAutoPipelineResult> RunAsync(int propertyId)
        {
            var result = new VrAutoPipelineResult
            {
                PropertyId = propertyId,
                Lines = new List<string>()
            };

            try
            {
                var pythonExe = ReadRequiredSetting("VrTools.PythonExe");
                var generatePyVirtual = ReadRequiredSetting("VrTools.GeneratePyVirtual");
                var tileRootVirtual = ReadRequiredSetting("VrTools.TileRootVirtual");
                var nonaExe = ReadRequiredSetting("VrTools.NonaExe");

                var generatePyPhysical = HostingEnvironment.MapPath(generatePyVirtual);
                var tileRootPhysical = HostingEnvironment.MapPath(tileRootVirtual);

                if (string.IsNullOrWhiteSpace(generatePyPhysical) || !File.Exists(generatePyPhysical))
                    throw new Exception("generate.py not found: " + generatePyVirtual);

                if (string.IsNullOrWhiteSpace(tileRootPhysical))
                    throw new Exception("Tile root path invalid: " + tileRootVirtual);

                if (!File.Exists(pythonExe))
                    throw new Exception("Python executable not found: " + pythonExe);

                if (!File.Exists(nonaExe))
                    throw new Exception("Nona executable not found: " + nonaExe);

                if (!Directory.Exists(tileRootPhysical))
                    Directory.CreateDirectory(tileRootPhysical);

                var scenes = await _vr.AdminListScenesAsync(propertyId);

                if (scenes == null || scenes.Count == 0)
                {
                    result.Success = false;
                    result.Message = "No VR scenes found.";
                    return result;
                }

                foreach (var scene in scenes)
                {
                    try
                    {
                        if (string.IsNullOrWhiteSpace(scene.PanoramaUrl))
                        {
                            result.Lines.Add("Scene [" + scene.SceneKey + "] skipped: PanoramaUrl is empty.");
                            continue;
                        }

                        var panoPhysical = HostingEnvironment.MapPath("~" + scene.PanoramaUrl);
                        if (string.IsNullOrWhiteSpace(panoPhysical) || !File.Exists(panoPhysical))
                        {
                            result.Lines.Add("Scene [" + scene.SceneKey + "] skipped: panorama file not found.");
                            continue;
                        }

                        var propertyTileRootPhysical = Path.Combine(tileRootPhysical, propertyId.ToString());
                        if (!Directory.Exists(propertyTileRootPhysical))
                        {
                            Directory.CreateDirectory(propertyTileRootPhysical);
                        }

                        var outputPhysical = Path.Combine(propertyTileRootPhysical, scene.SceneKey);
                        var outputVirtual = CombineVirtual(tileRootVirtual, propertyId.ToString(), scene.SceneKey);

                        if (Directory.Exists(outputPhysical))
                        {
                            Directory.Delete(outputPhysical, true);
                        }

                        var processResult = RunGeneratePy(
                            pythonExe,
                            generatePyPhysical,
                            nonaExe,
                            panoPhysical,
                            outputPhysical);

                        if (processResult.ExitCode != 0)
                        {
                            result.Lines.Add("Scene [" + scene.SceneKey + "] failed: " + processResult.ErrorSummary);
                            continue;
                        }

                        var configPath = Path.Combine(outputPhysical, "config.json");
                        if (!File.Exists(configPath))
                        {
                            result.Lines.Add("Scene [" + scene.SceneKey + "] failed: config.json not found.");
                            continue;
                        }

                        var cfg = ReadConfig(configPath);
                        if (cfg == null || cfg.MultiRes == null)
                        {
                            result.Lines.Add("Scene [" + scene.SceneKey + "] failed: config.json invalid.");
                            continue;
                        }

                        var previewVirtual = ResolvePreviewVirtual(outputPhysical, outputVirtual, cfg.MultiRes.Extension);

                        await _vr.AdminMarkSceneAsMultiresAsync(
                            scene.Id,
                            previewVirtual,
                            cfg.MultiRes.TileResolution,
                            cfg.MultiRes.MaxLevel,
                            cfg.MultiRes.CubeResolution,
                            cfg.MultiRes.Path,
                            cfg.MultiRes.FallbackPath,
                            cfg.MultiRes.Extension
                        );

                        result.Lines.Add(
                            "Scene [" + scene.SceneKey + "] OK | tile=" + cfg.MultiRes.TileResolution +
                            " | level=" + cfg.MultiRes.MaxLevel +
                            " | cube=" + cfg.MultiRes.CubeResolution +
                            " | ext=" + cfg.MultiRes.Extension +
                            " | preview=" + previewVirtual);
                    }
                    catch (Exception exScene)
                    {
                        result.Lines.Add("Scene [" + scene.SceneKey + "] failed: " + exScene.Message);
                    }
                }

                result.Success = result.Lines.Any(x => x.Contains(" OK |"));
                result.Message = result.Success
                    ? "Generate multires completed."
                    : "Generate multires failed.";

                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = ex.Message;
                result.Lines.Add(ex.ToString());
                return result;
            }
        }

        private static string ReadRequiredSetting(string key)
        {
            var value = ConfigurationManager.AppSettings[key];
            if (string.IsNullOrWhiteSpace(value))
                throw new Exception("Missing appSettings: " + key);

            return value.Trim();
        }

        private static string ReadSetting(string key, string defaultValue)
        {
            var value = ConfigurationManager.AppSettings[key];
            return string.IsNullOrWhiteSpace(value) ? defaultValue : value.Trim();
        }

        private static string CombineVirtual(params string[] parts)
        {
            var s = string.Join("/",
                parts
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Select(x => x.Replace("\\", "/").Trim('/')));

            return "/" + s.Trim('/');
        }

        private static VrGenerateProcessResult RunGeneratePy(
            string pythonExe,
            string generatePyPhysical,
            string nonaExe,
            string panoPhysical,
            string outputPhysical)
        {
            var psi = new ProcessStartInfo
            {
                FileName = pythonExe,
                Arguments = BuildArguments(generatePyPhysical, nonaExe, panoPhysical, outputPhysical),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = Path.GetDirectoryName(generatePyPhysical)
            };

            using (var p = new Process())
            {
                p.StartInfo = psi;

                var stdout = new StringBuilder();
                var stderr = new StringBuilder();

                p.OutputDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrWhiteSpace(e.Data))
                        stdout.AppendLine(e.Data);
                };

                p.ErrorDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrWhiteSpace(e.Data))
                        stderr.AppendLine(e.Data);
                };

                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                p.WaitForExit();

                return new VrGenerateProcessResult
                {
                    ExitCode = p.ExitCode,
                    StdOut = stdout.ToString(),
                    StdErr = stderr.ToString(),
                    ErrorSummary = BuildErrorSummary(stdout.ToString(), stderr.ToString(), p.ExitCode)
                };
            }
        }

        private static string BuildArguments(
            string generatePyPhysical,
            string nonaExe,
            string panoPhysical,
            string outputPhysical)
        {
            var tileSize = ReadSetting("VrTools.TileSize", "512");
            var fallbackSize = ReadSetting("VrTools.FallbackSize", "1024");
            var cubeSize = ReadSetting("VrTools.DefaultCubeSize", "6144");
            var quality = ReadSetting("VrTools.DefaultQuality", "96");
            var usePng = ReadSetting("VrTools.UsePng", "true").Equals("true", StringComparison.OrdinalIgnoreCase);

            var sb = new StringBuilder();

            sb.Append(Quote(generatePyPhysical)).Append(" ");
            sb.Append(Quote(panoPhysical)).Append(" ");
            sb.Append("-o ").Append(Quote(outputPhysical)).Append(" ");

            sb.Append("-s ").Append(tileSize).Append(" ");
            sb.Append("-f ").Append(fallbackSize).Append(" ");
            sb.Append("-c ").Append(cubeSize).Append(" ");
            sb.Append("-q ").Append(quality).Append(" ");
            sb.Append("--cleanconfig ");

            if (usePng)
            {
                sb.Append("--png ");
            }

            sb.Append("-n ").Append(Quote(nonaExe));

            return sb.ToString();
        }

        private static string ResolvePreviewVirtual(
            string outputPhysical,
            string outputVirtual,
            string extension)
        {
            extension = string.IsNullOrWhiteSpace(extension) ? "png" : extension.Trim().TrimStart('.');

            var fallbackDir = Path.Combine(outputPhysical, "fallback");

            var fPath = Path.Combine(fallbackDir, "f." + extension);
            if (File.Exists(fPath))
            {
                return CombineVirtual(outputVirtual, "fallback", "f." + extension);
            }

            var bPath = Path.Combine(fallbackDir, "b." + extension);
            if (File.Exists(bPath))
            {
                return CombineVirtual(outputVirtual, "fallback", "b." + extension);
            }

            return CombineVirtual(outputVirtual, "fallback", "f." + extension);
        }

        private static string Quote(string s)
        {
            return "\"" + (s ?? "").Replace("\"", "\\\"") + "\"";
        }

        private static string BuildErrorSummary(string stdout, string stderr, int exitCode)
        {
            var msg = new StringBuilder();

            msg.Append("ExitCode=").Append(exitCode);

            var allLines = new List<string>();

            if (!string.IsNullOrWhiteSpace(stderr))
            {
                allLines.AddRange(
                    stderr.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                          .Select(x => x.Trim()));
            }

            if (!string.IsNullOrWhiteSpace(stdout))
            {
                allLines.AddRange(
                    stdout.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                          .Select(x => x.Trim()));
            }

            var importantLine = allLines.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(importantLine))
            {
                msg.Append(" | ").Append(importantLine);
            }

            return msg.ToString();
        }

        private static VrGenerateConfig ReadConfig(string configPath)
        {
            var json = File.ReadAllText(configPath);
            var serializer = new JavaScriptSerializer();
            return serializer.Deserialize<VrGenerateConfig>(json);
        }
    }

    public class VrAutoPipelineResult
    {
        public int PropertyId { get; set; }
        public bool Success { get; set; }
        public string Message { get; set; }
        public List<string> Lines { get; set; }
    }

    public class VrGenerateProcessResult
    {
        public int ExitCode { get; set; }
        public string StdOut { get; set; }
        public string StdErr { get; set; }
        public string ErrorSummary { get; set; }
    }

    public class VrGenerateConfig
    {
        public string Type { get; set; }
        public double Hfov { get; set; }
        public VrGenerateMultiRes MultiRes { get; set; }
    }

    public class VrGenerateMultiRes
    {
        public string Path { get; set; }
        public string FallbackPath { get; set; }
        public string Extension { get; set; }
        public int TileResolution { get; set; }
        public int MaxLevel { get; set; }
        public int CubeResolution { get; set; }
    }
}