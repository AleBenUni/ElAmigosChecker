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
                "XboxGames"
            };
        }

        public static string PcName()
        {
            string n = Environment.MachineName;
            return string.IsNullOrWhiteSpace(n) ? "DEFAULT-PC" : n.Trim();
        }

        public static AppConfig Load(string appDir, out bool isFirstRun)
        {
            string path = Path.Combine(appDir, "apps.json");
            if (!File.Exists(path))
            {
                isFirstRun = true;
                return new AppConfig();
            }
            isFirstRun = false;
            try
            {
                string raw = File.ReadAllText(path, Encoding.UTF8);
                JavaScriptSerializer jss = new JavaScriptSerializer();
                jss.MaxJsonLength = int.MaxValue;
                var root = jss.DeserializeObject(raw) as Dictionary<string, object>;
                if (root == null) return new AppConfig();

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
                    cfg.ignoreFolders = ReadStringList(root, "ignoreFolders");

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
            catch
            {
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

            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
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
            if (s == null) s = "";
            return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n") + "\"";
        }

        public string LookupAlias(string rawName, string strippedName)
        {
            string val;
            if (!string.IsNullOrEmpty(rawName) && aliases.TryGetValue(rawName, out val)) return val;
            if (!string.IsNullOrEmpty(strippedName) && aliases.TryGetValue(strippedName, out val)) return val;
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
