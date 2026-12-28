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
    public static class Scanner
    {
        private static readonly Regex RxRegMulti = new Regex(@"\s+MULTi\d+.*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxRegEl = new Regex(@"\s*-\s*ElAmigos.*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxRegVer = new Regex(@"\s+(?:versione|version)\s+.*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static Dictionary<string, RegistryEntryInfo> ReadRegistryMap(List<string> activeInstallRoots, List<string> extraExactPaths)
        {
            var map = new Dictionary<string, RegistryEntryInfo>(StringComparer.OrdinalIgnoreCase);
            List<string> prefixes = activeInstallRoots
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.TrimEnd('\\').ToLowerInvariant() + "\\")
                .ToList();
            HashSet<string> exacts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (extraExactPaths != null)
            {
                foreach (string p in extraExactPaths)
                    if (!string.IsNullOrWhiteSpace(p)) exacts.Add(p.TrimEnd('\\').ToLowerInvariant());
            }
            if (prefixes.Count == 0 && exacts.Count == 0) return map;

            ScanHive(RegistryHive.LocalMachine, RegistryView.Registry64, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", false, false, prefixes, exacts, map);
            ScanHive(RegistryHive.LocalMachine, RegistryView.Registry64, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", false, true, prefixes, exacts, map);
            ScanHive(RegistryHive.CurrentUser, RegistryView.Registry64, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", true, false, prefixes, exacts, map);
            ScanHive(RegistryHive.CurrentUser, RegistryView.Registry64, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", true, true, prefixes, exacts, map);
            return map;
        }

        private static void ScanHive(RegistryHive hive, RegistryView view, string baseSub, bool isHkcu, bool isWow, List<string> prefixes, HashSet<string> exacts, Dictionary<string, RegistryEntryInfo> map)
        {
            try
            {
                using (RegistryKey root = RegistryKey.OpenBaseKey(hive, view))
                using (RegistryKey uninst = root.OpenSubKey(baseSub, false))
                {
                    if (uninst == null) return;
                    foreach (string sub in uninst.GetSubKeyNames())
                    {
                        try
                        {
                            using (RegistryKey k = uninst.OpenSubKey(sub, false))
                            {
                                if (k == null) continue;
                                string loc = (k.GetValue("InstallLocation") as string) ?? "";
                                if (string.IsNullOrWhiteSpace(loc)) continue;
                                string norm = loc.TrimEnd('\\').ToLowerInvariant();
                                string normSlash = norm + "\\";
                                bool matched = exacts.Contains(norm);
                                if (!matched)
                                {
                                    foreach (string px in prefixes)
                                    {
                                        if (normSlash.StartsWith(px, StringComparison.OrdinalIgnoreCase)) { matched = true; break; }
                                    }
                                }
                                if (!matched) continue;

                                string dispVer = ((k.GetValue("DisplayVersion") as string) ?? "").Trim();
                                RegistryEntryInfo existing;
                                if (map.TryGetValue(norm, out existing) && !string.IsNullOrEmpty(existing.DisplayVersion) && string.IsNullOrEmpty(dispVer))
                                    continue;

                                RegistryEntryInfo info = new RegistryEntryInfo();
                                info.IsHkcu = isHkcu;
                                info.IsWow6432 = isWow;
                                info.SubKey = baseSub + "\\" + sub;
                                info.DisplayName = ((k.GetValue("DisplayName") as string) ?? "").Trim();
                                info.DisplayVersion = dispVer;
                                map[norm] = info;
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        public static string GetInstalledVersion(string folderPath, Dictionary<string, RegistryEntryInfo> regMap, string manualVer)
        {
            if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath)) return "";
            if (!string.IsNullOrWhiteSpace(manualVer)) return manualVer.Trim();
            try
            {
                DirectoryInfo di = new DirectoryInfo(folderPath);
                FileInfo[] xxh = di.GetFiles("*.xxh128");
                if (xxh.Length > 0)
                {
                    Array.Sort(xxh, (a, b) => a.LastWriteTimeUtc.CompareTo(b.LastWriteTimeUtc));
                    List<string> vers = new List<string>(xxh.Length);
                    foreach (FileInfo f in xxh)
                    {
                        string stem = (Path.GetFileNameWithoutExtension(f.Name) ?? "").Trim();
                        if (stem.Length >= 2 && (stem[0] == 'v' || stem[0] == 'V') && char.IsDigit(stem[1]))
                            stem = stem.Substring(1);
                        if (stem.Length > 0 && char.IsDigit(stem[0]))
                            vers.Add(stem);
                    }
                    string best = VersionEngine.MaxVersion(vers, true);
                    if (!string.IsNullOrEmpty(best)) return best;
                }
            }
            catch { }

            string key = folderPath.TrimEnd('\\').ToLowerInvariant();
            RegistryEntryInfo reg;
            if (regMap.TryGetValue(key, out reg) && !string.IsNullOrEmpty(reg.DisplayVersion))
                return reg.DisplayVersion;

            return "";
        }

        private static readonly Regex RxExeCleanVer = new Regex(@"^(\d+(?:\.\d+){1,3})$", RegexOptions.Compiled);
        private static readonly string[] SkipExeDirs = new string[] {
            "_commonredist", "redist", "redistributables", "directx", "installers",
            "support", "easyanticheat", "battleye", "monobleedingedge", "crashreporter",
            "extras"
        };
        private static readonly string[] SkipExeTokens = new string[] {
            "unins", "vc_redist", "vcredist", "dxsetup", "dxwebsetup", "ue4prereq", "ueprereq",
            "crashreport", "crashhandler", "unitycrash", "easyanticheat", "beservice", "battleye",
            "dotnet", "ndp", "oalinst", "physx", "createdump", "cefsharp", "zfgamebrowser",
            "rapidcrc", "quicksfv", "md5summer", "egodumper", "dowser", "epicwebhelper",
            "protocolselector", "gamelaunchhelper", "start_protected_game", "bootstrapper"
        };

        public static string NormalizeAndValidateExeVersion(string rawVer, string onlineVer)
        {
            if (string.IsNullOrWhiteSpace(rawVer) || string.IsNullOrWhiteSpace(onlineVer)) return "";
            string s = rawVer.Trim();
            int spIdx = s.IndexOfAny(new char[] { ' ', '(', '+' });
            if (spIdx > 0 && s.IndexOf(',') < 0) s = s.Substring(0, spIdx).Trim();
            s = s.Replace(",", ".").Replace(" ", "");
            if (s.Length >= 2 && (s[0] == 'v' || s[0] == 'V') && char.IsDigit(s[1]))
                s = s.Substring(1);
            if (!RxExeCleanVer.IsMatch(s)) return "";

            string[] segs = s.Split('.');
            List<long> nums = new List<long>(segs.Length);
            foreach (string seg in segs)
            {
                long n;
                if (!long.TryParse(seg, NumberStyles.None, CultureInfo.InvariantCulture, out n)) return "";
                nums.Add(n);
            }

            // Trim redundant trailing .0 down to min 2 segments (e.g. 3.0.16.0 -> 3.0.16, 2.31.0.0 -> 2.31)
            while (nums.Count > 2 && nums[nums.Count - 1] == 0)
                nums.RemoveAt(nums.Count - 1);

            bool allZero = true;
            foreach (long n in nums) if (n != 0) { allZero = false; break; }
            if (allZero) return "";

            // Reject generic untouched placeholder 1.0 / 1.0.0 / 1.0.0.0
            if (nums[0] == 1 && nums.Skip(1).All(n => n == 0)) return "";

            string cand = string.Join(".", nums.Select(n => n.ToString(CultureInfo.InvariantCulture)));
            if (VersionEngine.IsIncompatibleFormat(cand, onlineVer)) return "";

            var po = VersionEngine.Parse(onlineVer);
            if (po == null || po.IsDate || po.Parts == null || po.Parts.Count == 0 || !po.Parts[0].IsNum) return "";
            long oMaj = po.Parts[0].Num;

            // Reject 0.x stub version when online is >= 1.x
            if (nums[0] == 0 && oMaj >= 1) return "";

            // Reject Unity/Year-like major (2017..2035 or 6000..6999) unless online shares the same major
            if (((nums[0] >= 2017 && nums[0] <= 2035) || (nums[0] >= 6000 && nums[0] <= 6999)) && nums[0] != oMaj)
                return "";

            // Reject wildly higher major (stray runtime/engine DLL/EXE)
            if (oMaj <= 5 && nums[0] > oMaj + 2 && nums[0] >= 10) return "";

            // Reject internal 4-part PE build numbers (e.g. 1.0.95.9964 vs marketing patch 1.05)
            bool onlineHasLargeSub = po.Parts.Skip(1).Any(t => t.IsNum && t.Num >= 1000);
            bool candHasLargeSub = nums.Skip(2).Any(n => n >= 1000);
            if (candHasLargeSub && !onlineHasLargeSub && nums.Count > po.Parts.Count)
                return "";

            return cand;
        }

        private static bool IsSkippedExeName(string fileName)
        {
            string low = (fileName ?? "").ToLowerInvariant();
            foreach (string tok in SkipExeTokens)
                if (low.IndexOf(tok, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        private static void CollectCandidateExes(DirectoryInfo dir, int depth, List<FileInfo> acc)
        {
            try
            {
                foreach (FileInfo fi in dir.GetFiles("*.exe"))
                {
                    if (fi.Length < 512 * 1024) continue; // skip small stub launchers / helper tools
                    if (IsSkippedExeName(fi.Name)) continue;
                    acc.Add(fi);
                }
                if (depth < 2)
                {
                    foreach (DirectoryInfo sub in dir.GetDirectories())
                    {
                        string low = sub.Name.ToLowerInvariant();
                        bool skip = false;
                        foreach (string sd in SkipExeDirs)
                            if (low == sd) { skip = true; break; }
                        if (skip) continue;
                        if (low == "engine")
                        {
                            // Skip Engine\Binaries\... (CrashReportClient etc.)
                            continue;
                        }
                        CollectCandidateExes(sub, depth + 1, acc);
                    }
                }
            }
            catch { }
        }

        public static string ExtractExeFallbackVersion(string folderPath, string gameName, string onlineVer)
        {
            if (string.IsNullOrWhiteSpace(folderPath) || string.IsNullOrWhiteSpace(onlineVer) || !Directory.Exists(folderPath))
                return "";
            // Unity games always embed the Unity Editor version (2021.3.x / 6000.x) in the PE executable, never the game version
            if (File.Exists(Path.Combine(folderPath, "UnityPlayer.dll")))
                return "";

            List<FileInfo> exes = new List<FileInfo>();
            CollectCandidateExes(new DirectoryInfo(folderPath), 0, exes);
            if (exes.Count == 0) return "";

            string normGame = VersionEngine.NormalizeKey(gameName ?? "");
            exes.Sort((a, b) => {
                bool aShip = a.Name.EndsWith("-Win64-Shipping.exe", StringComparison.OrdinalIgnoreCase);
                bool bShip = b.Name.EndsWith("-Win64-Shipping.exe", StringComparison.OrdinalIgnoreCase);
                string aNorm = VersionEngine.NormalizeKey(Path.GetFileNameWithoutExtension(a.Name));
                string bNorm = VersionEngine.NormalizeKey(Path.GetFileNameWithoutExtension(b.Name));
                bool aMatch = aShip || (!string.IsNullOrEmpty(normGame) && !string.IsNullOrEmpty(aNorm) && (aNorm.IndexOf(normGame, StringComparison.Ordinal) >= 0 || normGame.IndexOf(aNorm, StringComparison.Ordinal) >= 0));
                bool bMatch = bShip || (!string.IsNullOrEmpty(normGame) && !string.IsNullOrEmpty(bNorm) && (bNorm.IndexOf(normGame, StringComparison.Ordinal) >= 0 || normGame.IndexOf(bNorm, StringComparison.Ordinal) >= 0));
                if (aMatch != bMatch) return aMatch ? -1 : 1;
                return b.Length.CompareTo(a.Length);
            });

            int checkedCount = 0;
            foreach (FileInfo fi in exes)
            {
                if (++checkedCount > 4) break;
                try
                {
                    FileVersionInfo vi = FileVersionInfo.GetVersionInfo(fi.FullName);
                    string desc = (vi.FileDescription ?? "").Trim();
                    string co = (vi.CompanyName ?? "").Trim();
                    if (string.Equals(desc, "BootstrapPackagedGame", StringComparison.OrdinalIgnoreCase)) continue;
                    if (co.IndexOf("Epic Games", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                    string pv = NormalizeAndValidateExeVersion(vi.ProductVersion, onlineVer);
                    if (!string.IsNullOrEmpty(pv)) return pv;
                    string fv = NormalizeAndValidateExeVersion(vi.FileVersion, onlineVer);
                    if (!string.IsNullOrEmpty(fv)) return fv;
                }
                catch { }
            }
            return "";
        }

        private static readonly Regex RxMultiVolExt = new Regex(@"\.(?:7z|zip|rar)\.\d+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static bool IsAllowedInstallerFile(string fileName, string ext)
        {
            string low = (fileName ?? "").ToLowerInvariant();
            if (low.StartsWith("unins") || low.StartsWith("vc_redist") || low.StartsWith("vcredist") || low.StartsWith("dxwebsetup"))
                return false;
            string e = (ext ?? "").ToLowerInvariant();
            if (e == ".exe" || e == ".iso" || e == ".zip" || e == ".rar" || e == ".7z" || e == ".msi")
                return true;
            return RxMultiVolExt.IsMatch(low);
        }

        private static void CollectInstallerEntries(
            DirectoryInfo dir,
            int depth,
            List<KeyValuePair<DateTime, string>> baseTimed,
            List<KeyValuePair<DateTime, string>> updateCands)
        {
            try
            {
                foreach (FileSystemInfo fsi in dir.GetFileSystemInfos())
                {
                    bool isDir = (fsi.Attributes & FileAttributes.Directory) != 0;
                    if (!isDir && !IsAllowedInstallerFile(fsi.Name, fsi.Extension))
                        continue;

                    string vc = VersionEngine.ExtractVersionFromName(fsi.Name);
                    if (!string.IsNullOrEmpty(vc))
                    {
                        if (fsi.Name.IndexOf("update", StringComparison.OrdinalIgnoreCase) >= 0)
                            updateCands.Add(new KeyValuePair<DateTime, string>(fsi.LastWriteTimeUtc, vc));
                        else
                            baseTimed.Add(new KeyValuePair<DateTime, string>(fsi.LastWriteTimeUtc, vc));
                    }

                    if (isDir && depth < 1)
                        CollectInstallerEntries((DirectoryInfo)fsi, depth + 1, baseTimed, updateCands);
                }
            }
            catch { }
        }

        public static string GetInstallerVersion(string itemPath)
        {
            if (string.IsNullOrWhiteSpace(itemPath)) return "";
            List<string> baseCands = new List<string>();
            List<KeyValuePair<DateTime, string>> updateCands = new List<KeyValuePair<DateTime, string>>();

            if (Directory.Exists(itemPath))
            {
                DirectoryInfo di = new DirectoryInfo(itemPath);
                string vf = VersionEngine.ExtractVersionFromName(di.Name);
                if (!string.IsNullOrEmpty(vf)) baseCands.Add(vf);

                List<KeyValuePair<DateTime, string>> baseTimed = new List<KeyValuePair<DateTime, string>>();
                CollectInstallerEntries(di, 0, baseTimed, updateCands);
                baseTimed.Sort((a, b) => a.Key.CompareTo(b.Key));
                foreach (var kv in baseTimed) baseCands.Add(kv.Value);
            }
            else if (File.Exists(itemPath))
            {
                string vf = VersionEngine.ExtractVersionFromName(Path.GetFileName(itemPath));
                if (!string.IsNullOrEmpty(vf)) baseCands.Add(vf);
            }

            updateCands.Sort((a, b) => a.Key.CompareTo(b.Key));
            List<string> ordered = new List<string>(baseCands);
            foreach (var kv in updateCands) ordered.Add(kv.Value);
            return VersionEngine.MaxVersion(ordered, true);
        }

        public static CatalogEntry ResolveSiteEntry(
            string siteKey,
            string displayName,
            string regDisplayName,
            Dictionary<string, CatalogEntry> exactMap,
            Dictionary<string, CatalogEntry> siteMap,
            Dictionary<string, CatalogEntry> slugMap,
            List<CatalogEntry> catalog)
        {
            CatalogEntry found;
            if (!string.IsNullOrEmpty(siteKey))
            {
                if (exactMap != null && exactMap.TryGetValue(siteKey, out found)) return found;
                if (siteMap.TryGetValue(siteKey, out found)) return found;
                if (slugMap.TryGetValue(siteKey, out found)) return found;
            }

            string strippedDisp = VersionEngine.StripEditionName(VersionEngine.CleanLocalTitle(displayName));
            string strippedKey = VersionEngine.NormalizeKey(strippedDisp);
            if (!string.IsNullOrEmpty(strippedKey) && !string.Equals(strippedKey, siteKey, StringComparison.OrdinalIgnoreCase))
            {
                if (exactMap != null && exactMap.TryGetValue(strippedKey, out found)) return found;
                if (siteMap.TryGetValue(strippedKey, out found)) return found;
                if (slugMap.TryGetValue(strippedKey, out found)) return found;
            }

            if (!string.IsNullOrWhiteSpace(regDisplayName))
            {
                string c = RxRegMulti.Replace(regDisplayName, "");
                c = RxRegEl.Replace(c, "");
                c = RxRegVer.Replace(c, "");
                string rkExact = VersionEngine.NormalizeKey(c);
                if (!string.IsNullOrEmpty(rkExact) && exactMap != null && exactMap.TryGetValue(rkExact, out found)) return found;
                c = VersionEngine.StripEditionName(c);
                string rk = VersionEngine.NormalizeKey(c);
                if (!string.IsNullOrEmpty(rk))
                {
                    if (siteMap.TryGetValue(rk, out found)) return found;
                    if (slugMap.TryGetValue(rk, out found)) return found;
                }
            }

            List<string> qTokens = Tokenize(strippedDisp.Length > 0 ? strippedDisp : displayName);
            if (qTokens.Count >= 2)
            {
                HashSet<string> qNums = ExtractNumericTokens(qTokens);
                string anchorTok = PickAnchorToken(qTokens);
                CatalogEntry best = null;
                double bestScore = 0.0;
                foreach (CatalogEntry entry in catalog)
                {
                    string entryClean = VersionEngine.StripEditionName(entry.Title);
                    if (!string.IsNullOrEmpty(anchorTok) && entryClean.IndexOf(anchorTok, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    List<string> cTokens = Tokenize(entryClean);
                    if (cTokens.Count == 0) continue;
                    HashSet<string> cNums = ExtractNumericTokens(cTokens);
                    if (!qNums.SetEquals(cNums)) continue;
                    int common = 0;
                    foreach (string qt in qTokens)
                        if (cTokens.Contains(qt)) common++;
                    if (common == qTokens.Count)
                    {
                        double score = (double)common / (double)cTokens.Count;
                        if (score >= 0.75 && (score > bestScore || (Math.Abs(score - bestScore) < 1e-9 && best != null && VersionEngine.Compare(entry.Version, best.Version) > 0)))
                        {
                            bestScore = score;
                            best = entry;
                        }
                    }
                }
                if (best != null) return best;
            }
            return null;
        }

        private static bool IsAllDigits(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
                if (s[i] < '0' || s[i] > '9') return false;
            return true;
        }

        private static string TryRomanToArabic(string tok, int wordIdx)
        {
            // Never convert single "i" (e.g. "I Am Alive") or leading tokens (e.g. "V Rising", "X Rebirth")
            if (wordIdx <= 0 || string.IsNullOrEmpty(tok)) return null;
            switch (tok)
            {
                case "ii": return "2";
                case "iii": return "3";
                case "iv": return "4";
                case "v": return "5";
                case "vi": return "6";
                case "vii": return "7";
                case "viii": return "8";
                case "ix": return "9";
                case "x": return "10";
                case "xi": return "11";
                case "xii": return "12";
                case "xiii": return "13";
                case "xiv": return "14";
                case "xv": return "15";
                default: return null;
            }
        }

        private static HashSet<string> ExtractNumericTokens(List<string> tokens)
        {
            HashSet<string> nums = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string t in tokens)
                if (IsAllDigits(t)) nums.Add(t);
            return nums;
        }

        private static string PickAnchorToken(List<string> tokens)
        {
            string best = "";
            foreach (string t in tokens)
            {
                if (!IsAllDigits(t) && t.Length > best.Length) best = t;
            }
            return best;
        }

        private static List<string> Tokenize(string s)
        {
            List<string> res = new List<string>();
            if (string.IsNullOrWhiteSpace(s)) return res;
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            StringBuilder cur = new StringBuilder();
            string low = s.ToLowerInvariant();
            int wordIdx = 0;
            for (int i = 0; i <= low.Length; i++)
            {
                char ch = i < low.Length ? low[i] : ' ';
                if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9'))
                {
                    cur.Append(ch);
                }
                else if (cur.Length > 0)
                {
                    string tok = cur.ToString();
                    cur.Clear();
                    string roman = TryRomanToArabic(tok, wordIdx);
                    if (roman != null) tok = roman;
                    wordIdx++;
                    if ((tok.Length >= 2 || IsAllDigits(tok)) && seen.Add(tok)) res.Add(tok);
                }
            }
            return res;
        }

        private class InstallerAgg
        {
            public string Name;
            public string BestPath;
            public string BestVer;
            public string RawFolder;
            public int Count;
        }

        private class GameBucket
        {
            public string Key;
            public string Name;
            public string SiteKey;
            public List<InstallCopyView> Copies = new List<InstallCopyView>();
            public string InstallerPath = "";
            public string InstallerVer = "";
            public int InstallerCount = 0;
            public string RawFolderI = "";
            public bool IsCustom = false;
        }

        public static ScanOutput RunScan(string appDir, AppConfig cfg, string lang, bool cacheOnly, bool forceFull)
        {
            string pc = AppConfig.PcName();
            var T = I18n.Get(lang);
            HashSet<string> ignore = new HashSet<string>(cfg.ignoreFolders, StringComparer.OrdinalIgnoreCase);
            foreach (string sysDef in AppConfig.DefaultIgnoreFolders()) ignore.Add(sysDef);
            List<string> warnings = new List<string>();

            List<string> activeInst = cfg.installPaths.Where(p => !string.IsNullOrWhiteSpace(p) && Directory.Exists(p)).ToList();
            List<string> activeSetup = cfg.installerPaths.Where(p => !string.IsNullOrWhiteSpace(p) && Directory.Exists(p)).ToList();

            if (cfg.installPaths.Count > 0 && activeInst.Count == 0) warnings.Add(T["WarnNoInstall"]);
            if (cfg.installerPaths.Count > 0 && activeSetup.Count == 0) warnings.Add(T["WarnNoInstaller"]);

            List<string> customGPaths = cfg.customApps
                .Where(c => !string.IsNullOrWhiteSpace(c.gPath) && Directory.Exists(c.gPath))
                .Select(c => c.gPath)
                .ToList();
            var regMap = ReadRegistryMap(activeInst, customGPaths);
            CatalogFetchResult catRes = cacheOnly
                ? CatalogService.LoadCacheOnly(appDir)
                : CatalogService.FetchWithEtag(appDir, cfg.siteUrl, forceFull);
            if (!string.IsNullOrEmpty(catRes.Warning)) warnings.Add(catRes.Warning);

            var exactMap = new Dictionary<string, CatalogEntry>(StringComparer.OrdinalIgnoreCase);
            var siteMap = new Dictionary<string, CatalogEntry>(StringComparer.OrdinalIgnoreCase);
            var slugMap = new Dictionary<string, CatalogEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (CatalogEntry ce in catRes.Items)
            {
                CatalogEntry cur;
                if (!string.IsNullOrEmpty(ce.ExactKey))
                {
                    if (!exactMap.TryGetValue(ce.ExactKey, out cur) || VersionEngine.Compare(ce.Version, cur.Version) > 0)
                        exactMap[ce.ExactKey] = ce;
                }
                if (!string.IsNullOrEmpty(ce.Key))
                {
                    if (!siteMap.TryGetValue(ce.Key, out cur) || VersionEngine.Compare(ce.Version, cur.Version) > 0)
                        siteMap[ce.Key] = ce;
                }
                if (!string.IsNullOrEmpty(ce.SlugKey))
                {
                    if (!slugMap.TryGetValue(ce.SlugKey, out cur) || VersionEngine.Compare(ce.Version, cur.Version) > 0)
                        slugMap[ce.SlugKey] = ce;
                }
            }

            // 1. Scan installers across all active installerPaths
            var installersByKey = new Dictionary<string, InstallerAgg>(StringComparer.OrdinalIgnoreCase);
            foreach (string root in activeSetup)
            {
                try
                {
                    DirectoryInfo di = new DirectoryInfo(root);
                    foreach (FileSystemInfo fsi in di.GetFileSystemInfos())
                    {
                        if (ignore.Contains(fsi.Name)) continue;
                        bool isDir = (fsi.Attributes & FileAttributes.Directory) != 0;
                        if (!isDir && !IsAllowedInstallerFile(fsi.Name, fsi.Extension)) continue;
                        string baseName = isDir ? fsi.Name : VersionEngine.StripArchiveExt(fsi.Name);
                        string legacyStripped = VersionEngine.StripTrailingFolderVersion(baseName);
                        string cleaned = VersionEngine.CleanLocalTitle(baseName);
                        string disp = cfg.LookupAlias(fsi.Name, legacyStripped, cleaned) ?? cleaned;
                        string k = VersionEngine.NormalizeKey(disp);
                        if (string.IsNullOrEmpty(k)) continue;
                        string ver = GetInstallerVersion(fsi.FullName);

                        InstallerAgg agg;
                        if (!installersByKey.TryGetValue(k, out agg))
                        {
                            installersByKey[k] = new InstallerAgg {
                                Name = disp, BestPath = fsi.FullName, BestVer = ver, RawFolder = fsi.Name, Count = 1
                            };
                        }
                        else
                        {
                            agg.Count++;
                            if (!string.IsNullOrEmpty(ver) && (string.IsNullOrEmpty(agg.BestVer) || VersionEngine.Compare(ver, agg.BestVer) > 0))
                            {
                                agg.BestVer = ver;
                                agg.BestPath = fsi.FullName;
                                agg.RawFolder = fsi.Name;
                            }
                        }
                    }
                }
                catch { }
            }

            // 2. Scan installed apps across all active installPaths -> group copies into 1 row per game!
            var buckets = new Dictionary<string, GameBucket>(StringComparer.OrdinalIgnoreCase);
            foreach (string root in activeInst)
            {
                try
                {
                    DirectoryInfo di = new DirectoryInfo(root);
                    foreach (DirectoryInfo sub in di.GetDirectories())
                    {
                        if (ignore.Contains(sub.Name)) continue;
                        string legacyStripped = VersionEngine.StripTrailingFolderVersion(sub.Name);
                        string cleaned = VersionEngine.CleanLocalTitle(sub.Name);
                        string disp = cfg.LookupAlias(sub.Name, legacyStripped, cleaned) ?? cleaned;
                        string k = VersionEngine.NormalizeKey(disp);
                        if (string.IsNullOrEmpty(k)) continue;

                        string manualKey = sub.FullName.TrimEnd('\\').ToLowerInvariant();
                        string manualVer = cfg.GetManualVersion(pc, manualKey, k);
                        string ver = GetInstalledVersion(sub.FullName, regMap, manualVer);
                        RegistryEntryInfo reg;
                        regMap.TryGetValue(manualKey, out reg);

                        InstallCopyView copy = BuildCopyView(disp, sub.FullName, manualKey, sub.Name, ver, reg);

                        GameBucket b;
                        if (!buckets.TryGetValue(k, out b))
                        {
                            b = new GameBucket { Key = k, Name = disp, SiteKey = k };
                            buckets[k] = b;
                        }
                        b.Copies.Add(copy);
                    }
                }
                catch { }
            }

            foreach (var kv in installersByKey)
            {
                GameBucket b;
                if (!buckets.TryGetValue(kv.Key, out b))
                {
                    b = new GameBucket { Key = kv.Key, Name = kv.Value.Name, SiteKey = kv.Key };
                    buckets[kv.Key] = b;
                }
                b.InstallerPath = kv.Value.BestPath;
                b.InstallerVer = kv.Value.BestVer;
                b.InstallerCount = kv.Value.Count;
                b.RawFolderI = kv.Value.RawFolder;
            }

            foreach (CustomApp ca in cfg.customApps)
            {
                if (string.IsNullOrWhiteSpace(ca.name)) continue;
                string trimmedName = ca.name.Trim();
                string k = VersionEngine.NormalizeKey(trimmedName);
                string sk = string.IsNullOrWhiteSpace(ca.siteQuery) ? k : VersionEngine.NormalizeKey(ca.siteQuery);
                GameBucket b;
                if (!buckets.TryGetValue(k, out b))
                {
                    b = new GameBucket { Key = k, Name = trimmedName, SiteKey = sk, IsCustom = true };
                    buckets[k] = b;
                }
                else
                {
                    b.Name = trimmedName;
                    b.SiteKey = sk;
                    b.IsCustom = true;
                }
                if (!string.IsNullOrWhiteSpace(ca.gPath) && Directory.Exists(ca.gPath))
                {
                    string mk = ca.gPath.TrimEnd('\\').ToLowerInvariant();
                    if (!b.Copies.Any(c => string.Equals(c.ManualKey, mk, StringComparison.OrdinalIgnoreCase)))
                    {
                        string mv = cfg.GetManualVersion(pc, mk, k);
                        string ver = GetInstalledVersion(ca.gPath, regMap, mv);
                        RegistryEntryInfo reg;
                        regMap.TryGetValue(mk, out reg);
                        b.Copies.Add(BuildCopyView(b.Name, ca.gPath, mk, "", ver, reg));
                    }
                }
                if (!string.IsNullOrWhiteSpace(ca.iPath))
                {
                    b.InstallerPath = ca.iPath;
                    b.InstallerVer = GetInstallerVersion(ca.iPath);
                    b.InstallerCount = 1;
                }
            }

            Dictionary<string, DetailCacheEntry> detailCache = catRes.DetailCache ?? new Dictionary<string, DetailCacheEntry>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, RecentUpdateEntry> recentUpdates = catRes.RecentUpdates ?? new Dictionary<string, RecentUpdateEntry>(StringComparer.OrdinalIgnoreCase);
            catRes.DetailCache = detailCache;
            catRes.RecentUpdates = recentUpdates;
            bool detailCacheDirty = false;
            int detailFetches = 0;
            const int MaxDetailFetchesPerScan = 15;

            List<GameRow> rows = new List<GameRow>(buckets.Count);
            foreach (GameBucket b in buckets.Values)
            {
                string regName = "";
                foreach (var c in b.Copies)
                    if (c.Reg != null && !string.IsNullOrEmpty(c.Reg.DisplayName)) { regName = c.Reg.DisplayName; break; }

                CatalogEntry site = ResolveSiteEntry(b.SiteKey, b.Name, regName, exactMap, siteMap, slugMap, catRes.Items);
                string oVer = site != null ? site.Version : "";
                bool isHyp = site != null && site.IsHypervisor;
                string url = site != null ? site.Url : "";

                bool hasG = b.Copies.Count > 0;
                bool hasI = !string.IsNullOrEmpty(b.InstallerPath) && (Directory.Exists(b.InstallerPath) || File.Exists(b.InstallerPath));

                bool hasUnknownCopy = b.Copies.Any(c => string.IsNullOrEmpty(c.Version));
                List<string> copyVers = b.Copies.Where(c => !string.IsNullOrEmpty(c.Version)).Select(c => c.Version).ToList();
                string maxG = VersionEngine.MaxVersion(copyVers, true);
                string minG = "";
                foreach (string cv in copyVers)
                    if (minG.Length == 0 || VersionEngine.Compare(cv, minG) < 0) minG = cv;

                string instDisp = copyVers.Count == 0 ? "-"
                    : (!string.IsNullOrEmpty(minG) && minG != maxG ? (minG + " / " + maxG) : maxG);
                if (hasUnknownCopy && copyVers.Count > 0) instDisp += " / ?";

                bool regMis = b.Copies.Any(c => c.IsRegMismatch);
                string regDisp = "-";
                foreach (var c in b.Copies)
                    if (c.IsRegMismatch && c.Reg != null && !string.IsNullOrEmpty(c.Reg.DisplayVersion)) { regDisp = c.Reg.DisplayVersion; break; }
                if (regDisp == "-")
                {
                    foreach (var c in b.Copies)
                        if (c.Reg != null && !string.IsNullOrEmpty(c.Reg.DisplayVersion)) { regDisp = c.Reg.DisplayVersion; break; }
                }

                string effG = !string.IsNullOrEmpty(minG) ? minG : maxG;
                string refLocalVer = !string.IsNullOrEmpty(effG) ? effG : (hasI ? b.InstallerVer : "");

                if (site != null && !string.IsNullOrEmpty(url))
                {
                    bool needsDetail = string.IsNullOrEmpty(oVer)
                        || (!string.IsNullOrEmpty(refLocalVer) && VersionEngine.IsIncompatibleFormat(refLocalVer, oVer));
                    if (needsDetail)
                    {
                        List<string> detailVers = null;
                        DetailCacheEntry dce;
                        bool hasValidCache = detailCache.TryGetValue(url, out dce)
                            && dce != null
                            && string.Equals(dce.RawTitle ?? "", site.RawTitle ?? "", StringComparison.Ordinal);

                        if (hasValidCache && !forceFull)
                        {
                            detailVers = dce.Versions;
                        }
                        else if (!cacheOnly && catRes.Source != CatalogSource.Offline && detailFetches < MaxDetailFetchesPerScan)
                        {
                            detailFetches++;
                            try
                            {
                                detailVers = CatalogService.FetchDetailVersions(url);
                                detailCache[url] = new DetailCacheEntry { RawTitle = site.RawTitle ?? "", Versions = detailVers };
                                detailCacheDirty = true;
                            }
                            catch
                            {
                                if (hasValidCache) detailVers = dce.Versions;
                            }
                        }
                        else if (hasValidCache)
                        {
                            detailVers = dce.Versions;
                        }

                        string picked = PickDetailVersion(detailVers, oVer, refLocalVer);
                        if (!string.IsNullOrEmpty(picked)) oVer = picked;
                    }
                }

                // Fallback: read validated PE FileVersion/ProductVersion for copies missing manual/.xxh128/Registry version
                if (hasG && !string.IsNullOrEmpty(oVer) && b.Copies.Any(c => string.IsNullOrEmpty(c.Version)))
                {
                    bool filledAny = false;
                    foreach (InstallCopyView c in b.Copies)
                    {
                        if (!string.IsNullOrEmpty(c.Version)) continue;
                        string exeVer = ExtractExeFallbackVersion(c.CopyPath, b.Name, oVer);
                        if (!string.IsNullOrEmpty(exeVer))
                        {
                            c.Version = exeVer;
                            c.VersionDisplay = "v: " + exeVer;
                            c.RegFg = c.IsRegMismatch ? "#FAB387" : "#9399B2";
                            c.RegBtnVis = c.IsRegMismatch ? Visibility.Visible : Visibility.Collapsed;
                            filledAny = true;
                        }
                    }
                    if (filledAny)
                    {
                        hasUnknownCopy = b.Copies.Any(c => string.IsNullOrEmpty(c.Version));
                        copyVers = b.Copies.Where(c => !string.IsNullOrEmpty(c.Version)).Select(c => c.Version).ToList();
                        maxG = VersionEngine.MaxVersion(copyVers, true);
                        minG = "";
                        foreach (string cv in copyVers)
                            if (minG.Length == 0 || VersionEngine.Compare(cv, minG) < 0) minG = cv;
                        instDisp = copyVers.Count == 0 ? "-"
                            : (!string.IsNullOrEmpty(minG) && minG != maxG ? (minG + " / " + maxG) : maxG);
                        if (hasUnknownCopy && copyVers.Count > 0) instDisp += " / ?";
                        effG = !string.IsNullOrEmpty(minG) ? minG : maxG;
                    }
                }

                string onlineDisp = (!string.IsNullOrEmpty(oVer) && isHyp) ? (oVer + " [Hypervisor]")
                    : (!string.IsNullOrEmpty(oVer) ? oVer : (isHyp ? "[Hypervisor]" : "-"));

                StatusCode code;
                int prio;
                if (site == null)
                {
                    code = (catRes.Source == CatalogSource.Offline) ? StatusCode.OfflineLocal : StatusCode.NotOnSite;
                    prio = 4;
                }
                else if (string.IsNullOrEmpty(oVer))
                {
                    code = StatusCode.NoVersionTag;
                    prio = 4;
                }
                else if (hasG)
                {
                    if (string.IsNullOrEmpty(effG))
                    {
                        code = StatusCode.UnknownInstalled;
                        prio = 1;
                    }
                    else if (VersionEngine.IsIncompatibleFormat(effG, oVer))
                    {
                        code = StatusCode.FormatMismatch;
                        prio = 1;
                    }
                    else if (VersionEngine.Compare(effG, oVer) >= 0)
                    {
                        if (hasUnknownCopy)
                        {
                            code = StatusCode.UnknownInstalled;
                            prio = 1;
                        }
                        else if (hasI && !string.IsNullOrEmpty(b.InstallerVer) && !VersionEngine.IsIncompatibleFormat(b.InstallerVer, oVer) && VersionEngine.Compare(b.InstallerVer, oVer) < 0)
                        {
                            code = StatusCode.UpToDateOldInst;
                            prio = 3;
                        }
                        else
                        {
                            code = hasI ? StatusCode.UpToDate : StatusCode.UpToDateInstallOnly;
                            prio = 3;
                        }
                    }
                    else if (hasI && !string.IsNullOrEmpty(b.InstallerVer) && !VersionEngine.IsIncompatibleFormat(b.InstallerVer, oVer) && VersionEngine.Compare(b.InstallerVer, oVer) >= 0)
                    {
                        code = StatusCode.InstallReady;
                        prio = 1;
                    }
                    else
                    {
                        code = hasI ? StatusCode.Download : StatusCode.DownloadInstallOnly;
                        prio = 0;
                    }
                }
                else if (hasI)
                {
                    if (!string.IsNullOrEmpty(b.InstallerVer) && VersionEngine.IsIncompatibleFormat(b.InstallerVer, oVer))
                    {
                        code = StatusCode.FormatMismatch;
                        prio = 1;
                    }
                    else if (!string.IsNullOrEmpty(b.InstallerVer) && VersionEngine.Compare(b.InstallerVer, oVer) >= 0)
                    {
                        code = StatusCode.ReadyNotInstalled;
                        prio = 2;
                    }
                    else
                    {
                        code = StatusCode.DownloadNotInstalled;
                        prio = 0;
                    }
                }
                else
                {
                    code = StatusCode.DownloadTracked;
                    prio = 0;
                }

                string bg = "#282938", fg = "#9399B2";
                switch (code)
                {
                    case StatusCode.Download:
                    case StatusCode.DownloadInstallOnly:
                    case StatusCode.DownloadNotInstalled:
                    case StatusCode.DownloadTracked:
                        bg = "#3B1F2B"; fg = "#F38BA8"; break;
                    case StatusCode.InstallReady:
                    case StatusCode.ReadyNotInstalled:
                        bg = "#38301E"; fg = "#F9E2AF"; break;
                    case StatusCode.UpToDateOldInst:
                        bg = "#1C3434"; fg = "#94E2D5"; break;
                    case StatusCode.UpToDate:
                    case StatusCode.UpToDateInstallOnly:
                        bg = "#1E3528"; fg = "#A6E3A1"; break;
                    case StatusCode.FormatMismatch:
                        bg = "#1B323D"; fg = "#89DCEB"; break;
                    case StatusCode.UnknownInstalled:
                        bg = "#252742"; fg = "#B4BEFE"; break;
                }

                string titleDisp = b.Copies.Count > 1 ? (b.Name + " [" + b.Copies.Count + "]") : b.Name;

                bool isNewRel = false;
                string prevOnlineVer = "";
                string onlineTip = null;
                RecentUpdateEntry rue;
                if (site != null && !string.IsNullOrEmpty(url) && recentUpdates.TryGetValue(url, out rue) && rue != null)
                {
                    bool alreadyHandled = (code == StatusCode.UpToDate || code == StatusCode.UpToDateInstallOnly
                        || code == StatusCode.UpToDateOldInst || code == StatusCode.InstallReady || code == StatusCode.ReadyNotInstalled);
                    if (!alreadyHandled)
                    {
                        isNewRel = true;
                        prevOnlineVer = rue.PrevVersion ?? "";
                        onlineTip = string.IsNullOrEmpty(prevOnlineVer)
                            ? string.Format(T["OnlineNewTagTip"], oVer)
                            : string.Format(T["OnlineNewTip"], prevOnlineVer, oVer);
                    }
                }

                rows.Add(new GameRow {
                    Key = b.Key,
                    BaseName = b.Name,
                    Gioco = titleDisp,
                    InstallataG = instDisp,
                    Registro = regDisp,
                    InstallerI = string.IsNullOrEmpty(b.InstallerVer) ? "-" : b.InstallerVer,
                    Online = onlineDisp,
                    Code = code,
                    Stato = I18n.StatusLabel(code, lang),
                    BadgeBg = bg,
                    BadgeFg = fg,
                    RegFg = regMis ? "#FAB387" : "#9399B2",
                    OnlineFg = isNewRel ? "#F9E2AF" : "#E2E8F0",
                    IsNewRelease = isNewRel,
                    PrevOnlineVer = prevOnlineVer,
                    NewBadgeVis = isNewRel ? Visibility.Visible : Visibility.Collapsed,
                    NewBadgeText = isNewRel ? T["BadgeNew"] : "",
                    OnlineTooltip = onlineTip,
                    Copies = b.Copies,
                    IPath = b.InstallerPath,
                    ICount = b.InstallerCount,
                    RawFolderI = b.RawFolderI,
                    Url = url,
                    IsCustom = b.IsCustom,
                    Priority = prio,
                    HasRegMismatch = regMis
                });
            }

            if (detailCacheDirty)
            {
                CatalogService.SaveCacheSnapshot(appDir, catRes);
            }

            rows.Sort((a, b) => {
                int c = a.Priority.CompareTo(b.Priority);
                return c != 0 ? c : string.Compare(a.BaseName, b.BaseName, StringComparison.OrdinalIgnoreCase);
            });

            return new ScanOutput {
                Rows = rows,
                Catalog = catRes.Items,
                Source = catRes.Source,
                Warnings = warnings,
                NoPaths = (cfg.installPaths.Count == 0 && cfg.installerPaths.Count == 0 && cfg.customApps.Count == 0)
            };
        }

        public static string PickDetailVersion(List<string> detailVers, string homepageVer, string refLocalVer)
        {
            if (detailVers == null || detailVers.Count == 0) return "";
            if (!string.IsNullOrEmpty(refLocalVer))
            {
                foreach (string cand in detailVers)
                {
                    if (!VersionEngine.IsIncompatibleFormat(refLocalVer, cand))
                        return cand;
                }
            }
            if (string.IsNullOrEmpty(homepageVer))
            {
                foreach (string cand in detailVers)
                {
                    var pv = VersionEngine.Parse(cand);
                    if (pv != null && !pv.IsDate) return cand;
                }
                return detailVers[0];
            }
            return "";
        }

        private static InstallCopyView BuildCopyView(string gameName, string path, string manualKey, string rawFolder, string ver, RegistryEntryInfo reg)
        {
            InstallCopyView v = new InstallCopyView();
            v.GameName = gameName;
            v.CopyPath = path;
            v.ManualKey = manualKey;
            v.RawFolder = rawFolder;
            v.Version = ver;
            v.VersionDisplay = "v: " + (string.IsNullOrEmpty(ver) ? "-" : ver);
            v.Reg = reg;
            v.RegDisplay = reg != null && !string.IsNullOrEmpty(reg.DisplayVersion) ? ("Reg: " + reg.DisplayVersion) : "Reg: -";
            v.RegFg = v.IsRegMismatch ? "#FAB387" : "#9399B2";
            v.RegBtnVis = v.IsRegMismatch ? Visibility.Visible : Visibility.Collapsed;
            return v;
        }

        private static string PsUtf8Lit(string s)
        {
            string b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(s ?? ""));
            return "([Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('" + b64 + "')))";
        }

        public static void UpdateRegistryBatch(List<InstallCopyView> copies)
        {
            if (copies == null || copies.Count == 0) return;
            Regex rxVer = new Regex(@"(versione|version)\s+[0-9]+(?:\.[0-9A-Za-z]+)*(?:\s+(?:H\d+|HF\d+|Hotfix\s*\d+|rev\s*\d+))?", RegexOptions.IgnoreCase);
            List<string> uacCmds = new List<string>();

            foreach (InstallCopyView c in copies)
            {
                if (c.Reg == null || string.IsNullOrEmpty(c.Version)) continue;
                string newName = rxVer.IsMatch(c.Reg.DisplayName)
                    ? rxVer.Replace(c.Reg.DisplayName, m => m.Groups[1].Value + " " + c.Version)
                    : c.Reg.DisplayName;

                bool updatedDirectly = false;
                Exception hkcuErr = null;
                try
                {
                    RegistryHive hive = c.Reg.IsHkcu ? RegistryHive.CurrentUser : RegistryHive.LocalMachine;
                    using (RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                    using (RegistryKey k = root.OpenSubKey(c.Reg.SubKey, true))
                    {
                        if (k != null)
                        {
                            k.SetValue("DisplayVersion", c.Version, RegistryValueKind.String);
                            if (newName != c.Reg.DisplayName)
                                k.SetValue("DisplayName", newName, RegistryValueKind.String);
                            updatedDirectly = true;
                        }
                    }
                }
                catch (Exception ex)
                {
                    if (c.Reg.IsHkcu) hkcuErr = ex;
                }

                if (!updatedDirectly)
                {
                    if (c.Reg.IsHkcu)
                        throw hkcuErr ?? new Exception("Registry update failed (HKCU): " + c.Reg.SubKey);

                    string psPath = PsUtf8Lit(c.Reg.PsPath());
                    string psVer = PsUtf8Lit(c.Version);
                    string cmd = "Set-ItemProperty -LiteralPath " + psPath + " -Name 'DisplayVersion' -Value " + psVer + ";";
                    if (newName != c.Reg.DisplayName)
                        cmd += " Set-ItemProperty -LiteralPath " + psPath + " -Name 'DisplayName' -Value " + PsUtf8Lit(newName) + ";";
                    uacCmds.Add(cmd);
                }
            }

            if (uacCmds.Count > 0)
            {
                string script = "$ErrorActionPreference = 'Stop'; " + string.Join(" ", uacCmds);
                string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
                ProcessStartInfo psi = new ProcessStartInfo("powershell.exe",
                    "-NoProfile -ExecutionPolicy Bypass -EncodedCommand " + encoded);
                psi.Verb = "runas";
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                psi.UseShellExecute = true;
                Process p = Process.Start(psi);
                if (p != null)
                {
                    p.WaitForExit();
                    if (p.ExitCode != 0) throw new Exception("Registry update failed.");
                }
            }
        }
    }
}
