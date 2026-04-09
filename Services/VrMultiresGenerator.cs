using System;
using System.Collections.Generic;
using System.Configuration;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Web.Hosting;
using System.Web.Script.Serialization;

namespace HomeNow.Services
{
    public class VrMultiresResult
    {
        public bool Success { get; set; }
        public string Error { get; set; }

        public string OutputFolderPhysical { get; set; }
        public string OutputFolderVirtual { get; set; }

        public int TileResolution { get; set; }
        public int MaxLevel { get; set; }
        public int CubeResolution { get; set; }
        public string MrPath { get; set; }
        public string MrFallbackPath { get; set; }
        public string MrExtension { get; set; }

        public string RawStdOut { get; set; }
        public string RawStdErr { get; set; }
        public string ConfigJsonPhysical { get; set; }
    }

    public class VrMultiresGenerator
    {
        public VrMultiresResult Generate(
            string inputPanoramaPhysical,
            string outputFolderPhysical,
            string outputFolderVirtual)
        {
            var result = new VrMultiresResult
            {
                Success = false,
                OutputFolderPhysical = outputFolderPhysical,
                OutputFolderVirtual = outputFolderVirtual,
                TileResolution = 512,
                MaxLevel = 0,
                CubeResolution = 6144,
                MrPath = "/%l/%s%y_%x",
                MrFallbackPath = "/fallback/%s",
                MrExtension = "png"
            };

            try
            {
                var pythonExe = ConfigurationManager.AppSettings["VrTools.PythonExe"];
                var nonaExe = ConfigurationManager.AppSettings["VrTools.NonaExe"];
                var generatePyVirtual = ConfigurationManager.AppSettings["VrTools.GeneratePyVirtual"];
                var generatePyPhysical = HostingEnvironment.MapPath(generatePyVirtual);

                if (string.IsNullOrWhiteSpace(pythonExe) || !File.Exists(pythonExe))
                {
                    result.Error = "Python executable not found. Check appSettings: VrTools.PythonExe";
                    return result;
                }

                if (string.IsNullOrWhiteSpace(generatePyVirtual) || string.IsNullOrWhiteSpace(generatePyPhysical) || !File.Exists(generatePyPhysical))
                {
                    result.Error = "generate.py not found. Check appSettings: VrTools.GeneratePyVirtual";
                    return result;
                }

                if (string.IsNullOrWhiteSpace(nonaExe) || !File.Exists(nonaExe))
                {
                    result.Error = "nona.exe not found. Check appSettings: VrTools.NonaExe";
                    return result;
                }

                if (string.IsNullOrWhiteSpace(inputPanoramaPhysical) || !File.Exists(inputPanoramaPhysical))
                {
                    result.Error = "Input panorama file not found.";
                    return result;
                }

                var outputParent = Path.GetDirectoryName(outputFolderPhysical);
                if (!string.IsNullOrWhiteSpace(outputParent) && !Directory.Exists(outputParent))
                {
                    Directory.CreateDirectory(outputParent);
                }

                if (Directory.Exists(outputFolderPhysical))
                {
                    Directory.Delete(outputFolderPhysical, true);
                }

                var args = BuildArgs(generatePyPhysical, nonaExe, inputPanoramaPhysical, outputFolderPhysical);

                var psi = new ProcessStartInfo
                {
                    FileName = pythonExe,
                    Arguments = args,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                    WorkingDirectory = Path.GetDirectoryName(generatePyPhysical)
                };

                string stdout;
                string stderr;

                using (var p = new Process())
                {
                    p.StartInfo = psi;
                    p.Start();

                    stdout = p.StandardOutput.ReadToEnd();
                    stderr = p.StandardError.ReadToEnd();

                    p.WaitForExit();

                    result.RawStdOut = stdout;
                    result.RawStdErr = stderr;

                    if (p.ExitCode != 0)
                    {
                        result.Error = "generate.py failed.\r\nSTDOUT:\r\n" + stdout + "\r\nSTDERR:\r\n" + stderr;
                        return result;
                    }
                }

                if (!Directory.Exists(outputFolderPhysical))
                {
                    result.Error = "Output folder was not created.";
                    return result;
                }

                var configJson = Path.Combine(outputFolderPhysical, "config.json");
                result.ConfigJsonPhysical = configJson;

                if (File.Exists(configJson))
                {
                    LoadConfigJson(configJson, result);
                }
                else
                {
                    result.MaxLevel = DetectMaxLevel(outputFolderPhysical);
                    result.CubeResolution = 6144;
                }

                result.Success = true;
                return result;
            }
            catch (Exception ex)
            {
                result.Error = ex.ToString();
                return result;
            }
        }

        private string BuildArgs(string generatePy, string nonaExe, string inputFile, string outputFolder)
        {
            var tileSize = ReadSetting("VrTools.TileSize", "512");
            var fallbackSize = ReadSetting("VrTools.FallbackSize", "1024");
            var cubeSize = ReadSetting("VrTools.DefaultCubeSize", "6144");
            var quality = ReadSetting("VrTools.DefaultQuality", "96");
            var usePng = ReadSetting("VrTools.UsePng", "true").Equals("true", StringComparison.OrdinalIgnoreCase);

            var sb = new StringBuilder();
            sb.Append("\"").Append(generatePy).Append("\" ");
            sb.Append("-n ").Append("\"").Append(nonaExe).Append("\" ");
            sb.Append("-o ").Append("\"").Append(outputFolder).Append("\" ");
            sb.Append("-s ").Append(tileSize).Append(" ");
            sb.Append("-f ").Append(fallbackSize).Append(" ");
            sb.Append("-c ").Append(cubeSize).Append(" ");
            sb.Append("-q ").Append(quality).Append(" ");
            sb.Append("--cleanconfig ");

            if (usePng)
            {
                sb.Append("--png ");
            }

            sb.Append("\"").Append(inputFile).Append("\"");
            return sb.ToString();
        }

        private string ReadSetting(string key, string defaultValue)
        {
            var v = ConfigurationManager.AppSettings[key];
            return string.IsNullOrWhiteSpace(v) ? defaultValue : v.Trim();
        }

        private void LoadConfigJson(string configJsonPath, VrMultiresResult result)
        {
            var json = File.ReadAllText(configJsonPath);
            var serializer = new JavaScriptSerializer();
            var root = serializer.DeserializeObject(json) as IDictionary<string, object>;
            if (root == null) return;

            IDictionary<string, object> multiRes = null;

            if (root.ContainsKey("multiRes"))
            {
                multiRes = root["multiRes"] as IDictionary<string, object>;
            }
            else
            {
                multiRes = root;
            }

            if (multiRes == null) return;

            result.TileResolution = GetInt(multiRes, "tileResolution", result.TileResolution);
            result.MaxLevel = GetInt(multiRes, "maxLevel", result.MaxLevel);
            result.CubeResolution = GetInt(multiRes, "cubeResolution", result.CubeResolution);
            result.MrPath = GetString(multiRes, "path", result.MrPath);
            result.MrFallbackPath = GetString(multiRes, "fallbackPath", result.MrFallbackPath);
            result.MrExtension = GetString(multiRes, "extension", result.MrExtension);
        }

        private int DetectMaxLevel(string outputFolderPhysical)
        {
            var max = 0;
            foreach (var dir in Directory.GetDirectories(outputFolderPhysical))
            {
                var name = Path.GetFileName(dir);
                int level;
                if (int.TryParse(name, out level) && level > max)
                {
                    max = level;
                }
            }
            return max;
        }

        private int GetInt(IDictionary<string, object> dict, string key, int defaultValue)
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null)
                return defaultValue;

            try
            {
                return Convert.ToInt32(dict[key]);
            }
            catch
            {
                return defaultValue;
            }
        }

        private string GetString(IDictionary<string, object> dict, string key, string defaultValue)
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null)
                return defaultValue;

            var s = dict[key].ToString();
            return string.IsNullOrWhiteSpace(s) ? defaultValue : s;
        }
    }
}