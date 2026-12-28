using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace ElAmigosChecker
{
    public class AppConfig
    {
        public string language;
        public string siteUrl;
        public List<string> installPaths;
        public List<string> installerPaths;
        public List<string> ignoreFolders;
        public Dictionary<string, string> aliases;
        public List<CustomApp> customApps;
        public Dictionary<string, Dictionary<string, string>> manualVersionsByPc;
        public bool LoadedWithIoError;

        public AppConfig()
        {
            language = "auto";
            siteUrl = "https://elamigos.site/";
            installPaths = new List<string>();
            installerPaths = new List<string>();
            ignoreFolders = DefaultIgnoreFolders();
            aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            customApps = new List<CustomApp>();
            manualVersionsByPc = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        }

        public static List<string> DefaultIgnoreFolders()
        {
            return new List<string> {
                "$RECYCLE.BIN",
                "System Volume Information",
                "Program Files",
                "Steam Controller Configs",
                "Steamworks Shared",
                "WindowsApps",
                "WpSystem",
                "XboxGames",
                "GameSave"
            };
        }

        public AppConfig Clone()
        {
            AppConfig c = new AppConfig();
            c.language = language;
            c.siteUrl = siteUrl;
            c.installPaths = new List<string>(installPaths);
            c.installerPaths = new List<string>(installerPaths);
            c.ignoreFolders = new List<string>(ignoreFolders);
            c.aliases = new Dictionary<string, string>(aliases, StringComparer.OrdinalIgnoreCase);
            c.customApps = new List<CustomApp>(customApps.Count);
            foreach (CustomApp ca in customApps)
                c.customApps.Add(new CustomApp { name = ca.name, siteQuery = ca.siteQuery, gPath = ca.gPath, iPath = ca.iPath });
            c.manualVersionsByPc = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in manualVersionsByPc)
                c.manualVersionsByPc[kv.Key] = new Dictionary<string, string>(kv.Value, StringComparer.OrdinalIgnoreCase);
            return c;
        }

        public static string PcName()
        {
            string n = Environment.MachineName;
            return string.IsNullOrWhiteSpace(n) ? "DEFAULT-PC" : n.Trim();
        }

        public static AppConfig Load(string appDir, out bool isFirstRun)
        {
            string warn;
            return Load(appDir, out isFirstRun, out warn);
        }

        public static AppConfig Load(string appDir, out bool isFirstRun, out string loadWarning)
        {
            loadWarning = "";
            string path = Path.Combine(appDir, "apps.json");
            if (!File.Exists(path))
            {
                isFirstRun = true;
                return new AppConfig();
            }
            isFirstRun = false;
            string raw = null;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    raw = File.ReadAllText(path, Encoding.UTF8);
                    break;
                }
                catch (IOException)
                {
                    if (attempt < 2) System.Threading.Thread.Sleep(120);
                    else
                    {
                        loadWarning = "Unable to read apps.json (file locked or inaccessible). Saving is disabled until restarted to protect your existing file.";
                        return new AppConfig { LoadedWithIoError = true };
                    }
                }
                catch (Exception ex)
                {
                    loadWarning = "Unable to read apps.json: " + ex.Message + " Saving is disabled until restarted to protect your existing file.";
                    return new AppConfig { LoadedWithIoError = true };
                }
            }

            try
            {
                JavaScriptSerializer jss = new JavaScriptSerializer();
                jss.MaxJsonLength = int.MaxValue;
                var root = jss.DeserializeObject(raw) as Dictionary<string, object>;
                if (root == null) throw new InvalidDataException("Invalid JSON root.");

                AppConfig cfg = new AppConfig();
                if (root.ContainsKey("language") && root["language"] != null)
                    cfg.language = root["language"].ToString();
                if (root.ContainsKey("siteUrl") && root["siteUrl"] != null)
                    cfg.siteUrl = root["siteUrl"].ToString();

                cfg.installPaths = ReadStringList(root, "installPaths");
                if (cfg.installPaths.Count == 0 && root.ContainsKey("gDrive") && root["gDrive"] != null)
                {
                    string g = root["gDrive"].ToString().Trim();
                    if (g.Length > 0) cfg.installPaths.Add(g);
                }

                cfg.installerPaths = ReadStringList(root, "installerPaths");
                if (cfg.installerPaths.Count == 0 && root.ContainsKey("iDrive") && root["iDrive"] != null)
                {
                    string i = root["iDrive"].ToString().Trim();
                    if (i.Length > 0) cfg.installerPaths.Add(i);
                }

                if (root.ContainsKey("ignoreFolders"))
                {
                    cfg.ignoreFolders = ReadStringList(root, "ignoreFolders");
                    HashSet<string> existingIg = new HashSet<string>(cfg.ignoreFolders, StringComparer.OrdinalIgnoreCase);
                    foreach (string sysDef in DefaultIgnoreFolders())
                    {
                        if (existingIg.Add(sysDef)) cfg.ignoreFolders.Add(sysDef);
                    }
                }

                if (root.ContainsKey("aliases") && root["aliases"] is Dictionary<string, object>)
                {
                    var d = (Dictionary<string, object>)root["aliases"];
                    foreach (var kv in d)
                        if (kv.Value != null) cfg.aliases[kv.Key] = kv.Value.ToString();
                }

                if (root.ContainsKey("customApps") && root["customApps"] is IEnumerable)
                {
                    foreach (object item in (IEnumerable)root["customApps"])
                    {
                        var cd = item as Dictionary<string, object>;
                        if (cd == null) continue;
                        CustomApp ca = new CustomApp();
                        if (cd.ContainsKey("name") && cd["name"] != null) ca.name = cd["name"].ToString();
                        if (cd.ContainsKey("siteQuery") && cd["siteQuery"] != null) ca.siteQuery = cd["siteQuery"].ToString();
                        if (cd.ContainsKey("gPath") && cd["gPath"] != null) ca.gPath = cd["gPath"].ToString();
                        if (cd.ContainsKey("iPath") && cd["iPath"] != null) ca.iPath = cd["iPath"].ToString();
                        if (!string.IsNullOrWhiteSpace(ca.name)) cfg.customApps.Add(ca);
                    }
                }

                if (root.ContainsKey("manualVersionsByPc") && root["manualVersionsByPc"] is Dictionary<string, object>)
                {
                    var outer = (Dictionary<string, object>)root["manualVersionsByPc"];
                    foreach (var kv in outer)
                    {
                        var innerObj = kv.Value as Dictionary<string, object>;
                        if (innerObj == null) continue;
                        var inner = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        foreach (var ikv in innerObj)
                            if (ikv.Value != null) inner[ikv.Key] = ikv.Value.ToString();
                        cfg.manualVersionsByPc[kv.Key] = inner;
                    }
                }
                else if (root.ContainsKey("manualVersions") && root["manualVersions"] is Dictionary<string, object>)
                {
                    var legacy = (Dictionary<string, object>)root["manualVersions"];
                    var inner = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var ikv in legacy)
                        if (ikv.Value != null) inner[ikv.Key] = ikv.Value.ToString();
                    if (inner.Count > 0) cfg.manualVersionsByPc[PcName()] = inner;
                }

                return cfg;
            }
            catch (Exception ex)
            {
                try
                {
                    string bak = Path.Combine(appDir, "apps.json.corrupt.bak");
                    File.Copy(path, bak, true);
                    loadWarning = "apps.json is invalid (" + ex.Message + "). Backup saved to apps.json.corrupt.bak.";
                }
                catch
                {
                    loadWarning = "apps.json is invalid (" + ex.Message + ").";
                }
                return new AppConfig();
            }
        }

        private static List<string> ReadStringList(Dictionary<string, object> dict, string key)
        {
            List<string> list = new List<string>();
            if (!dict.ContainsKey(key) || dict[key] == null) return list;
            IEnumerable arr = dict[key] as IEnumerable;
            if (arr == null || dict[key] is string) return list;
            foreach (object o in arr)
            {
                if (o != null && !string.IsNullOrWhiteSpace(o.ToString()))
                    list.Add(o.ToString().Trim());
            }
            return list;
        }

        public void Save(string appDir)
        {
            string path = Path.Combine(appDir, "apps.json");
            if (LoadedWithIoError && File.Exists(path))
                throw new IOException("Refusing to overwrite apps.json because it could not be read at startup. Close any locking app and restart.");
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine("  \"language\": " + JsonEsc(language) + ",");
            sb.AppendLine("  \"siteUrl\": " + JsonEsc(siteUrl) + ",");
            WriteJsonArray(sb, "installPaths", installPaths, true);
            WriteJsonArray(sb, "installerPaths", installerPaths, true);
            WriteJsonArray(sb, "ignoreFolders", ignoreFolders, true);

            sb.AppendLine("  \"aliases\": {");
            int ai = 0;
            foreach (var kv in aliases.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                ai++;
                sb.AppendLine("    " + JsonEsc(kv.Key) + ": " + JsonEsc(kv.Value) + (ai < aliases.Count ? "," : ""));
            }
            sb.AppendLine("  },");

            sb.AppendLine("  \"customApps\": [");
            for (int i = 0; i < customApps.Count; i++)
            {
                CustomApp c = customApps[i];
                sb.Append("    { \"name\": " + JsonEsc(c.name) + ", \"siteQuery\": " + JsonEsc(c.siteQuery) +
                          ", \"gPath\": " + JsonEsc(c.gPath) + ", \"iPath\": " + JsonEsc(c.iPath) + " }");
                sb.AppendLine(i + 1 < customApps.Count ? "," : "");
            }
            sb.AppendLine("  ],");

            sb.AppendLine("  \"manualVersionsByPc\": {");
            int pi = 0;
            foreach (var pkv in manualVersionsByPc)
            {
                pi++;
                sb.AppendLine("    " + JsonEsc(pkv.Key) + ": {");
                int mi = 0;
                foreach (var mkv in pkv.Value)
                {
                    mi++;
                    sb.AppendLine("      " + JsonEsc(mkv.Key) + ": " + JsonEsc(mkv.Value) + (mi < pkv.Value.Count ? "," : ""));
                }
                sb.AppendLine("    }" + (pi < manualVersionsByPc.Count ? "," : ""));
            }
            sb.AppendLine("  }");
            sb.AppendLine("}");

            string tmp = path + ".tmp";
            try
            {
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    try
                    {
                        File.Replace(tmp, path, null);
                    }
                    catch
                    {
                        File.Copy(tmp, path, true);
                    }
                }
                else
                {
                    File.Move(tmp, path);
                }
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }

        private static void WriteJsonArray(StringBuilder sb, string name, List<string> items, bool trailingComma)
        {
            if (items.Count == 0)
            {
                sb.AppendLine("  \"" + name + "\": []" + (trailingComma ? "," : ""));
                return;
            }
            sb.AppendLine("  \"" + name + "\": [");
            for (int i = 0; i < items.Count; i++)
                sb.AppendLine("    " + JsonEsc(items[i]) + (i + 1 < items.Count ? "," : ""));
            sb.AppendLine("  ]" + (trailingComma ? "," : ""));
        }

        private static string JsonEsc(string s)
        {
            if (s == null) return "\"\"";
            StringBuilder sb = new StringBuilder(s.Length + 2);
            sb.Append('"');
            foreach (char ch in s)
            {
                switch (ch)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (ch < 0x20)
                            sb.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            sb.Append(ch);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        public string LookupAlias(string rawName, string strippedName, string cleanedName = null)
        {
            string val;
            if (!string.IsNullOrEmpty(rawName) && aliases.TryGetValue(rawName, out val)) return val;
            if (!string.IsNullOrEmpty(strippedName) && aliases.TryGetValue(strippedName, out val)) return val;
            if (!string.IsNullOrEmpty(cleanedName) && aliases.TryGetValue(cleanedName, out val)) return val;
            return null;
        }

        public string GetManualVersion(string pc, string manualKey, string gameKey)
        {
            Dictionary<string, string> map;
            if (!manualVersionsByPc.TryGetValue(pc, out map)) return "";
            string v;
            if (!string.IsNullOrEmpty(manualKey) && map.TryGetValue(manualKey, out v)) return v;
            if (!string.IsNullOrEmpty(gameKey) && map.TryGetValue(gameKey, out v)) return v;
            return "";
        }
    }
}
