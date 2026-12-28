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
    public static class Program
    {
        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int dwProcessId);

        [STAThread]
        public static int Main(string[] args)
        {
            // Enable TLS 1.2 + TLS 1.3 on .NET Framework 4.8
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)12288; }
            catch { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; }

            string exeLoc = Assembly.GetExecutingAssembly().Location;
            AppUpdater.CleanupOldExecutable(exeLoc);
            string appDir = Path.GetDirectoryName(exeLoc) ?? Environment.CurrentDirectory;

            if (args != null && args.Any(a => string.Equals(a, "--self-test", StringComparison.OrdinalIgnoreCase)))
            {
                AttachConsole(-1);
                return RunSelfTest(appDir);
            }

            if (args != null && args.Any(a => string.Equals(a, "--headless-test", StringComparison.OrdinalIgnoreCase)))
            {
                AttachConsole(-1);
                Stopwatch sw = Stopwatch.StartNew();
                bool first;
                AppConfig cfg = AppConfig.Load(appDir, out first);
                string lang = I18n.ResolveLang(cfg.language);
                ScanOutput scan = Scanner.RunScan(appDir, cfg, lang, false, false);
                sw.Stop();
                Console.WriteLine("Scan finished in {0} ms (source={1}, catalog={2}, rows={3})",
                    sw.ElapsedMilliseconds, scan.Source, scan.Catalog.Count, scan.Rows.Count);
                foreach (GameRow r in scan.Rows)
                {
                    Console.WriteLine("{0,-28} {1,-12} {2,-11} {3,-12} {4,-20} {5}",
                        r.Gioco, r.InstallataG, r.Registro, r.InstallerI, r.Online, r.Stato);
                }
                return 0;
            }

            Application app = new Application();
            MainController ctrl = new MainController(appDir);
            app.Run(ctrl.Window);
            return 0;
        }

        private static void Assert(bool cond, string msg)
        {
            if (!cond) throw new Exception("FAIL: " + msg);
            Console.WriteLine("[PASS] " + msg);
        }

        private static int RunSelfTest(string appDir)
        {
            try
            {
                Assert(VersionEngine.Compare("01.12.2026", "25.09.2026") > 0, "Date: 01.12.2026 > 25.09.2026");
                Assert(VersionEngine.Compare("02.05.23", "02.05.2023") == 0, "Date: 02.05.23 == 02.05.2023");
                Assert(VersionEngine.Compare("1.9", "1.10") < 0, "Semver: 1.9 < 1.10");
                Assert(VersionEngine.Compare("1.6.2.F1", "1.7.0.F1") < 0, "Alphanumeric: 1.6.2.F1 < 1.7.0.F1");
                Assert(VersionEngine.Compare("1820707", "1911878") < 0, "Build ID: 1820707 < 1911878");
                Assert(VersionEngine.Compare("1.15.3", "1.15.3 H1") < 0, "Hotfix: 1.15.3 < 1.15.3 H1");
                Assert(VersionEngine.ExtractVersionFromName("PC Building Simulator update 1.15.3 H1.exe") == "1.15.3 H1", "Extract hotfix H1");
                Assert(VersionEngine.IsIncompatibleFormat("1.7.1.0", "16.03.2021"), "Format mismatch: date vs semver");
                Assert(VersionEngine.IsIncompatibleFormat("1820707", "1.5.0"), "Format mismatch: build ID vs semver");
                Assert(VersionEngine.StripTrailingFolderVersion("Game 2.0") == "Game 2.0", "Preserves Game 2.0");
                Assert(VersionEngine.MaxVersion(new string[] { "1.5.0", "05.08.2026" }, true) == "05.08.2026", "Mixed format prefers newest update");

                // 1. Dates with hotfix
                Assert(VersionEngine.Compare("01.12.2026", "01.12.2026 H1") < 0, "Date hotfix: 01.12.2026 < 01.12.2026 H1");
                Assert(!VersionEngine.IsIncompatibleFormat("25.09.2026", "01.12.2026 H1"), "Date hotfix compatible with pure date");
                Assert(VersionEngine.Compare("25.01.2025 H1", "02.12.2026 H1") < 0, "Date hotfix chronological order");

                // 2. Double-digit hotfix, variants, attached suffixes
                Assert(VersionEngine.Compare("1.15.3 H2", "1.15.3 H10") < 0, "Hotfix numeric: H2 < H10");
                Assert(VersionEngine.Compare("1.6.2.F2", "1.6.2.F10") < 0, "Alphanumeric numeric: F2 < F10");
                Assert(VersionEngine.Compare("1.15.3 H1", "1.15.3 Hotfix 1") == 0, "Hotfix alias: H1 == Hotfix 1");
                Assert(VersionEngine.Compare("1.5a", "1.10") < 0, "Suffix transitivity: 1.5a < 1.10");
                Assert(VersionEngine.Compare("1.5", "1.5a") < 0, "Suffix order: 1.5 < 1.5a");
                Assert(VersionEngine.Compare("1.5a", "1.5.1") < 0, "Patch > suffix: 1.5a < 1.5.1");
                Assert(VersionEngine.Compare("1.15.3 H1", "1.15.3.1") < 0, "Patch > hotfix: 1.15.3 H1 < 1.15.3.1");

                // Strict weak ordering in List.Sort with mixed dates & semver
                List<string> mixedSort = new List<string> { "01.12.2026", "1.5.0", "25.09.2026", "1.10", "05.08.2026", "1.5a", "1.5.1", "01.12.2026 H1", "1820707", "1.5" };
                mixedSort.Sort((x, y) => VersionEngine.Compare(x, y));
                for (int si = 1; si < mixedSort.Count; si++)
                    Assert(VersionEngine.Compare(mixedSort[si - 1], mixedSort[si]) <= 0, "Strict sort order at idx " + si);

                // CleanLocalTitle preserves (YYYY) years and strips MULTi / -ElAmigos
                Assert(VersionEngine.CleanLocalTitle("Lords of the Fallen (2014)") == "Lords of the Fallen (2014)", "CleanLocalTitle preserves (2014)");
                Assert(VersionEngine.CleanLocalTitle("Lords of the Fallen (2023)") == "Lords of the Fallen (2023)", "CleanLocalTitle preserves (2023)");
                Assert(VersionEngine.CleanLocalTitle("Cyberpunk 2077 MULTi18 - ElAmigos") == "Cyberpunk 2077", "CleanLocalTitle strips MULTi18 - ElAmigos");
                Assert(VersionEngine.CleanLocalTitle("Game-ElAmigos") == "Game", "CleanLocalTitle strips -ElAmigos");
                Assert(Scanner.IsAllowedInstallerFile("Game update 1.5.0.7z.001", ".001"), "IsAllowedInstallerFile allows .7z.001");

                // 3. Steam Build ID with hotfix
                Assert(!VersionEngine.IsIncompatibleFormat("1820707", "1820707 H1"), "Build ID hotfix compatible");
                Assert(VersionEngine.Compare("1820707", "1820707 H1") < 0, "Build ID hotfix: 1820707 < 1820707 H1");

                // 4. Complex installer name extraction
                Assert(VersionEngine.ExtractVersionFromName("Game update 1.15.3 H1 - 1.15.4.exe") == "1.15.4", "Extract range from hotfix");
                Assert(VersionEngine.ExtractVersionFromName("Game update v2.12 - v2.13.exe") == "2.13", "Extract range with v-prefix");
                Assert(VersionEngine.ExtractVersionFromName("Game update v1.2.0-ElAmigos.exe") == "1.2.0", "Extract single with v-prefix");
                Assert(VersionEngine.ExtractVersionFromName("Game update 1.5.0.part1.rar") == "1.5.0", "Extract multi-volume part1.rar");
                Assert(VersionEngine.ExtractVersionFromName("Game.v1.5.0.ElAmigos.iso") == "1.5.0", "Extract end version with group tag");

                // 5. Folder version stripping & Remastered/Anniversary non-collision
                Assert(VersionEngine.StripTrailingFolderVersion("Cyberpunk 2077 v2.1.3") == "Cyberpunk 2077", "Strip trailing v-prefixed version");
                Assert(VersionEngine.StripTrailingFolderVersion("PC Building Simulator 1.15.3 H1") == "PC Building Simulator", "Strip trailing hotfix version");

                // 6. CatalogService.ParseHtml & non-collision & safe URLs
                string sampleHtml =
                    "<h3>Latest Releases</h3>\r\n<p>Welcome banner</p>\r\n" +
                    "<h3>Horizon Zero Dawn Complete Edition [Update v1.11.2] ElAmigos <a href=\"Horizon_Zero_Dawn_ElAmigos.html\">DOWNLOAD</a></h3>" +
                    "<h3>Horizon Zero Dawn Remastered [Update 1.5.0] ElAmigos <a href=\"Horizon_Zero_Dawn_Remastered_ElAmigos.html\">DOWNLOAD</a></h3>" +
                    "<h3>Tomb Raider [Update 1.0] [Update 1.2] ElAmigos <a href=\"Tomb_Raider.html?id=1\">DOWNLOAD</a></h3>" +
                    "<h3>Tomb Raider Anniversary [Update 2.0] ElAmigos <a href=\"Tomb_Raider_Anniversary.html\">DOWNLOAD</a></h3>" +
                    "<h3>Demo One / Demo Two [Update 1.15.3 Hotfix 1] [Hypervisor] ElAmigos <a href=\"Demo%27s_Game_MULTi12-ElAmigos.html?v=2\">DOWNLOAD</a></h3>" +
                    "<h3>Date Game [Update 01.12.2026 MULTi12] ElAmigos <a href=\"Date_Game.html\">DOWNLOAD</a></h3>";
                List<CatalogEntry> parsedCat = CatalogService.ParseHtml(sampleHtml, "https://elamigos.site/");
                var exactMap = new Dictionary<string, CatalogEntry>(StringComparer.OrdinalIgnoreCase);
                var siteMap = new Dictionary<string, CatalogEntry>(StringComparer.OrdinalIgnoreCase);
                var slugMap = new Dictionary<string, CatalogEntry>(StringComparer.OrdinalIgnoreCase);
                foreach (var ce in parsedCat)
                {
                    if (!string.IsNullOrEmpty(ce.ExactKey)) exactMap[ce.ExactKey] = ce;
                    if (!string.IsNullOrEmpty(ce.Key)) siteMap[ce.Key] = ce;
                    if (!string.IsNullOrEmpty(ce.SlugKey)) slugMap[ce.SlugKey] = ce;
                }
                CatalogEntry hzdComp = parsedCat.FirstOrDefault(e => e.Title == "Horizon Zero Dawn Complete Edition");
                Assert(hzdComp != null && hzdComp.Version == "1.11.2", "Non-DOWNLOAD <h3> before game does not corrupt title");
                CatalogEntry hzdRem = Scanner.ResolveSiteEntry(VersionEngine.NormalizeKey("Horizon Zero Dawn Remastered"), "Horizon Zero Dawn Remastered", "", exactMap, siteMap, slugMap, parsedCat);
                Assert(hzdRem != null && hzdRem.Version == "1.5.0", "Remastered does not collide with Complete Edition");
                CatalogEntry trAnn = Scanner.ResolveSiteEntry(VersionEngine.NormalizeKey("Tomb Raider Anniversary"), "Tomb Raider Anniversary", "", exactMap, siteMap, slugMap, parsedCat);
                Assert(trAnn != null && trAnn.Version == "2.0", "Anniversary does not collide with base game");
                CatalogEntry trBase = Scanner.ResolveSiteEntry(VersionEngine.NormalizeKey("Tomb Raider"), "Tomb Raider", "", exactMap, siteMap, slugMap, parsedCat);
                Assert(trBase != null && trBase.Version == "1.2", "Multiple [Update] tags pick latest + query string href safe");
                CatalogEntry demo2 = parsedCat.FirstOrDefault(e => e.Title == "Demo Two");
                Assert(demo2 != null && demo2.Version == "1.15.3 Hotfix 1" && demo2.IsHypervisor && demo2.SlugKey == "demosgame", "Dual title, Hotfix 1, Hypervisor, UrlDecode slug");
                CatalogEntry dateGame = parsedCat.FirstOrDefault(e => e.Title == "Date Game");
                Assert(dateGame != null && dateGame.Version == "01.12.2026", "RxTags does not swallow MULTi12");
                Assert(CatalogService.IsSafeHttpUrl("https://elamigos.site/a.html") && !CatalogService.IsSafeHttpUrl("file:///C:/Windows/calc.exe") && !CatalogService.IsSafeHttpUrl("http.exe"), "Safe HTTP/HTTPS URL validation");

                // 7 & 8. Temp-dir tests for Scanner.GetInstalledVersion & AppConfig Save/Load round-trip
                string tmpDir = Path.Combine(Path.GetTempPath(), "ElAmigosChecker_SelfTest_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(tmpDir);
                try
                {
                    string g1 = Path.Combine(tmpDir, "Game1");
                    Directory.CreateDirectory(g1);
                    File.WriteAllText(Path.Combine(g1, "checksums.xxh128"), "abc");
                    File.WriteAllText(Path.Combine(g1, "1.5.0.xxh128"), "def");
                    var regMap = new Dictionary<string, RegistryEntryInfo>(StringComparer.OrdinalIgnoreCase);
                    regMap[g1.TrimEnd('\\').ToLowerInvariant()] = new RegistryEntryInfo { DisplayVersion = "1.0.0" };
                    Assert(Scanner.GetInstalledVersion(g1, regMap, "") == "1.5.0", "Ignores checksums.xxh128 and reads 1.5.0.xxh128");
                    Assert(Scanner.GetInstalledVersion(g1, regMap, "1.9.0") == "1.9.0", "Manual version overrides xxh128 and Registry");

                    string g2 = Path.Combine(tmpDir, "Game2");
                    Directory.CreateDirectory(g2);
                    File.WriteAllText(Path.Combine(g2, "verify.xxh128"), "xyz");
                    regMap[g2.TrimEnd('\\').ToLowerInvariant()] = new RegistryEntryInfo { DisplayVersion = "2.0.0" };
                    Assert(Scanner.GetInstalledVersion(g2, regMap, "") == "2.0.0", "Ignores verify.xxh128 and falls back to Registry");

                    // Config round-trip with control chars & special chars
                    AppConfig cfgOut = new AppConfig();
                    cfgOut.language = "it";
                    cfgOut.installPaths.Add(@"C:\Games\Test");
                    cfgOut.aliases["Tab\t\"Quote\"\\Slash"] = "Val\u00E0";
                    cfgOut.manualVersionsByPc["PC-A"] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "k1", "1.2.3" } };
                    cfgOut.Save(tmpDir);
                    bool firstRun;
                    string loadWarn;
                    AppConfig cfgIn = AppConfig.Load(tmpDir, out firstRun, out loadWarn);
                    Assert(!firstRun && string.IsNullOrEmpty(loadWarn), "AppConfig Save/Load round-trip without warnings");
                    Assert(cfgIn.aliases.ContainsKey("Tab\t\"Quote\"\\Slash") && cfgIn.aliases["Tab\t\"Quote\"\\Slash"] == "Val\u00E0", "AppConfig preserves tab, quotes, backslash, Unicode");
                    Assert(cfgIn.GetManualVersion("PC-A", "k1", "") == "1.2.3", "AppConfig preserves multi-PC manual versions");

                    // Legacy migration test
                    string legacyDir = Path.Combine(tmpDir, "Legacy");
                    Directory.CreateDirectory(legacyDir);
                    File.WriteAllText(Path.Combine(legacyDir, "apps.json"), "{\"gDrive\":\"G:\\\\\",\"iDrive\":\"I:\\\\\",\"manualVersions\":{\"game1\":\"3.0\"}}");
                    AppConfig legCfg = AppConfig.Load(legacyDir, out firstRun, out loadWarn);
                    Assert(legCfg.installPaths.Contains("G:\\") && legCfg.installerPaths.Contains("I:\\") && legCfg.GetManualVersion(AppConfig.PcName(), "game1", "") == "3.0", "AppConfig legacy migration");

                    // Refuse overwrite when LoadedWithIoError == true
                    bool refused = false;
                    AppConfig ioErrCfg = new AppConfig { LoadedWithIoError = true };
                    try { ioErrCfg.Save(tmpDir); }
                    catch (IOException) { refused = true; }
                    Assert(refused, "AppConfig refuses to overwrite existing apps.json when LoadedWithIoError");
                }
                finally
                {
                    try { Directory.Delete(tmpDir, true); } catch { }
                }

                // 9. I18n parity
                var itDict = I18n.Get("it");
                var enDict = I18n.Get("en");
                Assert(itDict.Keys.OrderBy(k => k).SequenceEqual(enDict.Keys.OrderBy(k => k)), "I18n IT/EN key parity");
                foreach (StatusCode sc in Enum.GetValues(typeof(StatusCode)))
                {
                    Assert(!string.IsNullOrWhiteSpace(I18n.StatusLabel(sc, "it")) && !string.IsNullOrWhiteSpace(I18n.StatusLabel(sc, "en")), "I18n StatusLabel non-empty for " + sc);
                }

                // 10. Sequel & Roman<->Arabic matching (single digits, base vs sequel, I/V/X leading guards)
                string sequelHtml =
                    "<h3>Winter Resort Simulator Season 2 [Update 1.2.4] ElAmigos <a href=\"Winter_Resort_Simulator_Season_2.html\">DOWNLOAD</a></h3>" +
                    "<h3>Cities Skylines Deluxe Edition [Update 1.21.2.F5] ElAmigos <a href=\"Cities_Skylines.html\">DOWNLOAD</a></h3>" +
                    "<h3>Cities Skylines II Ultimate Edition [Update 1.7.0.F1] ElAmigos <a href=\"Cities_Skylines_II.html\">DOWNLOAD</a></h3>" +
                    "<h3>Jurassic World Evolution 3 Deluxe Edition [Update 1.6.3] ElAmigos <a href=\"JWE3.html\">DOWNLOAD</a></h3>" +
                    "<h3>Grand Theft Auto ElAmigos <a href=\"GTA1.html\">DOWNLOAD</a></h3>" +
                    "<h3>Grand Theft Auto V [Update 1.72] ElAmigos <a href=\"GTAV.html\">DOWNLOAD</a></h3>" +
                    "<h3>Dark Souls III Deluxe Edition [Update 1.15.2] ElAmigos <a href=\"DS3.html\">DOWNLOAD</a></h3>" +
                    "<h3>Mafia II [Update 5] ElAmigos <a href=\"Mafia2.html\">DOWNLOAD</a></h3>" +
                    "<h3>I Am Alive ElAmigos <a href=\"I_Am_Alive.html\">DOWNLOAD</a></h3>" +
                    "<h3>V Rising [Update 1.1] ElAmigos <a href=\"V_Rising.html\">DOWNLOAD</a></h3>" +
                    "<h3>X Rebirth [Update 4.3] ElAmigos <a href=\"X_Rebirth.html\">DOWNLOAD</a></h3>" +
                    "<h3>Europa Universalis V Premium Edition [Update 1.0] ElAmigos <a href=\"EU5.html\">DOWNLOAD</a></h3>";
                List<CatalogEntry> seqCat = CatalogService.ParseHtml(sequelHtml, "https://elamigos.site/");
                var sExact = new Dictionary<string, CatalogEntry>(StringComparer.OrdinalIgnoreCase);
                var sSite = new Dictionary<string, CatalogEntry>(StringComparer.OrdinalIgnoreCase);
                var sSlug = new Dictionary<string, CatalogEntry>(StringComparer.OrdinalIgnoreCase);
                foreach (var ce in seqCat)
                {
                    if (!string.IsNullOrEmpty(ce.ExactKey)) sExact[ce.ExactKey] = ce;
                    if (!string.IsNullOrEmpty(ce.Key)) sSite[ce.Key] = ce;
                    if (!string.IsNullOrEmpty(ce.SlugKey)) sSlug[ce.SlugKey] = ce;
                }
                Assert(Scanner.ResolveSiteEntry(VersionEngine.NormalizeKey("Winter Resort Simulator 3"), "Winter Resort Simulator 3", "", sExact, sSite, sSlug, seqCat) == null, "Sequel 3 does not match Season 2");
                Assert(Scanner.ResolveSiteEntry(VersionEngine.NormalizeKey("Jurassic World Evolution"), "Jurassic World Evolution", "", sExact, sSite, sSlug, seqCat) == null, "Base game without number does not match sequel 3");
                Assert(Scanner.ResolveSiteEntry(VersionEngine.NormalizeKey("Europa Universalis"), "Europa Universalis", "", sExact, sSite, sSlug, seqCat) == null, "Base game does not match Roman V sequel");
                CatalogEntry cs2 = Scanner.ResolveSiteEntry(VersionEngine.NormalizeKey("Cities Skylines 2"), "Cities Skylines 2", "", sExact, sSite, sSlug, seqCat);
                Assert(cs2 != null && cs2.Title == "Cities Skylines II Ultimate Edition", "Arabic 2 matches Roman II (not base game)");
                CatalogEntry gta5 = Scanner.ResolveSiteEntry(VersionEngine.NormalizeKey("Grand Theft Auto 5"), "Grand Theft Auto 5", "", sExact, sSite, sSlug, seqCat);
                Assert(gta5 != null && gta5.Title == "Grand Theft Auto V", "Arabic 5 matches Roman V (not base GTA)");
                Assert(Scanner.ResolveSiteEntry(VersionEngine.NormalizeKey("Grand Theft Auto 6"), "Grand Theft Auto 6", "", sExact, sSite, sSlug, seqCat) == null, "Non-existent GTA 6 does not match base GTA");
                CatalogEntry ds3 = Scanner.ResolveSiteEntry(VersionEngine.NormalizeKey("Dark Souls 3"), "Dark Souls 3", "", sExact, sSite, sSlug, seqCat);
                Assert(ds3 != null && ds3.Title == "Dark Souls III Deluxe Edition", "Arabic 3 matches Roman III");
                CatalogEntry mafia2 = Scanner.ResolveSiteEntry(VersionEngine.NormalizeKey("Mafia 2"), "Mafia 2", "", sExact, sSite, sSlug, seqCat);
                Assert(mafia2 != null && mafia2.Title == "Mafia II", "Mafia 2 matches Mafia II");
                Assert(Scanner.ResolveSiteEntry(VersionEngine.NormalizeKey("5 Rising"), "5 Rising", "", sExact, sSite, sSlug, seqCat) == null, "Leading V in V Rising is not treated as 5");
                Assert(Scanner.ResolveSiteEntry(VersionEngine.NormalizeKey("10 Rebirth"), "10 Rebirth", "", sExact, sSite, sSlug, seqCat) == null, "Leading X in X Rebirth is not treated as 10");
                Assert(Scanner.ResolveSiteEntry(VersionEngine.NormalizeKey("1 Am Alive"), "1 Am Alive", "", sExact, sSite, sSlug, seqCat) == null, "Leading I in I Am Alive is not treated as 1");

                // 11. Detail page HTML version extraction (all 3 real-world traps) & PickDetailVersion
                string fs19Detail = "<body><h2>Farming Simulator 19 Platinum Edition (2018), 8.03GB</h2><h3>ElAmigos release, game is already cracked. Updated till 16.03.2021 (v1.7.1.0).</h3></body>";
                List<string> fs19Vers = CatalogService.ParseDetailVersions(fs19Detail);
                Assert(fs19Vers.Contains("16.03.2021") && fs19Vers.Contains("1.7.1.0"), "Detail parser extracts date + v-semver (FS19)");
                Assert(Scanner.PickDetailVersion(fs19Vers, "16.03.2021", "1.7.1.0") == "1.7.1.0", "PickDetailVersion resolves format mismatch to compatible semver");

                string f1Detail = "<body><h2>F1 Manager 2024 Deluxe Edition *Hypervisor* (2024), 15.01GB</h2><h3>ElAmigos release. Updated to version 1.11 (25.02.2025); 4 DLC are included.</h3></body>";
                List<string> f1Vers = CatalogService.ParseDetailVersions(f1Detail);
                Assert(f1Vers.Contains("1.11") && f1Vers.Contains("25.02.2025"), "Detail parser extracts semver + date (F1 Manager 2024)");
                Assert(Scanner.PickDetailVersion(f1Vers, "", "") == "1.11", "PickDetailVersion prefers semver when homepage has no version tag");

                // Trap 1: separate update <h2> must override base ISO <h3>
                string swsDetail = "<body><h2>Star Wars Squadrons (2020), 26.78GB</h2><h3>ElAmigos release. Updated to version 1.0.10.39591 (10.2021).</h3><h2>Star Wars Squadrons update 17.12.2026 &amp; crack (by Codex/Rune), 159MB</h2></body>";
                List<string> swsVers = CatalogService.ParseDetailVersions(swsDetail);
                Assert(swsVers.Count == 1 && swsVers[0] == "17.12.2026", "Separate update <h2> ignores stale base ISO <h3>");

                string aotDetail = "<body><h2>Attack on Titan 3 Deluxe Edition (2026), 61.25GB</h2><h3>ElAmigos release. Updated to version 01.02.00 (07.12.2026); 7 DLC.</h3><h2>Attack on Titan 3 update 01.02.00 - 01.04.00 (22.12.2026) &amp; crack, 432MB</h2></body>";
                List<string> aotVers = CatalogService.ParseDetailVersions(aotDetail);
                Assert(aotVers.Contains("01.04.00") && aotVers.Contains("22.12.2026") && !aotVers.Contains("01.02.00"), "Separate update <h2> range extracts target ver + date");

                // Trap 2: ignore <p> PC port version
                string luigiDetail = "<body><h2>Luigis Mansion 3 *PC Recompiled* (2019), 6.16GB</h2><h3>ElAmigos release. Updated to version 1.4.0.</h3><p>Release is using PC port v0.4.2 by Zexyen.</p></body>";
                List<string> luigiVers = CatalogService.ParseDetailVersions(luigiDetail);
                Assert(luigiVers.Count == 1 && luigiVers[0] == "1.4.0", "Detail parser ignores <p> port version");

                // Trap 3: reject MM.yyyy partial date & no-version page
                string partialDateDetail = "<body><h2>Game (2020), 10GB</h2><h3>ElAmigos release. Updated to version 1.0.10 (10.2021).</h3></body>";
                List<string> pdVers = CatalogService.ParseDetailVersions(partialDateDetail);
                Assert(pdVers.Count == 1 && pdVers[0] == "1.0.10", "Detail parser rejects partial MM.yyyy date");
                string monopolyDetail = "<body><h2>Monopoly Plus (2017), 0.59GB</h2><h3>ElAmigos release, game is already cracked after installation (crack by Steampunks).</h3></body>";
                Assert(CatalogService.ParseDetailVersions(monopolyDetail).Count == 0, "Detail parser returns empty for Monopoly Plus");

                // Detail cache persistence round-trip in site_cache.json
                string dcTmp = Path.Combine(Path.GetTempPath(), "ElAmigosChecker_DetailCache_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dcTmp);
                try
                {
                    var snap = new CatalogFetchResult {
                        Items = seqCat,
                        Source = CatalogSource.Online,
                        SavedAt = "25/12/2026 12:00",
                        Etag = "\"e1\"",
                        LastModified = "",
                        DetailCache = new Dictionary<string, DetailCacheEntry>(StringComparer.OrdinalIgnoreCase) {
                            { "https://elamigos.site/fs19.html", new DetailCacheEntry { RawTitle = "Farming Simulator 19 ElAmigos [Build 16.03.2021]", Versions = new List<string> { "16.03.2021", "1.7.1.0" } } }
                        }
                    };
                    CatalogService.SaveCacheSnapshot(dcTmp, snap);
                    CatalogFetchResult loaded = CatalogService.LoadCacheOnly(dcTmp);
                    Assert(loaded.DetailCache != null && loaded.DetailCache.ContainsKey("https://elamigos.site/fs19.html") && loaded.DetailCache["https://elamigos.site/fs19.html"].Versions.Contains("1.7.1.0"), "Detail cache persists in site_cache.json");
                }
                finally
                {
                    try { Directory.Delete(dcTmp, true); } catch { }
                }

                // 12. AppUpdater version comparison, URL allowlist, and GitHub JSON parsing
                Assert(AppUpdater.IsNewerVersion("v1.2.0", new Version(1, 1, 2, 0)), "AppUpdater: v1.2.0 > 1.1.2.0");
                Assert(!AppUpdater.IsNewerVersion("v1.1.2", new Version(1, 1, 2, 0)), "AppUpdater: v1.1.2 == 1.1.2.0");
                Assert(!AppUpdater.IsNewerVersion("v1.1.1", new Version(1, 1, 2, 0)), "AppUpdater: v1.1.1 < 1.1.2.0");
                Assert(AppUpdater.IsAllowedDownloadUrl("https://github.com/AleBenUni/ElAmigosChecker/releases/download/v1.2.0/ElAmigosChecker.exe"), "AppUpdater allows github.com HTTPS");
                Assert(AppUpdater.IsAllowedDownloadUrl("https://objects.githubusercontent.com/abc/ElAmigosChecker.exe"), "AppUpdater allows githubusercontent.com HTTPS");
                Assert(!AppUpdater.IsAllowedDownloadUrl("http://github.com/AleBenUni/ElAmigosChecker/releases/download/v1.2.0/ElAmigosChecker.exe"), "AppUpdater rejects HTTP");
                Assert(!AppUpdater.IsAllowedDownloadUrl("https://evil.example/ElAmigosChecker.exe"), "AppUpdater rejects untrusted host");
                string relJson = "{\"tag_name\":\"v1.2.0\",\"html_url\":\"https://github.com/AleBenUni/ElAmigosChecker/releases/tag/v1.2.0\",\"draft\":false,\"prerelease\":false,\"body\":\"Notes\",\"assets\":[{\"name\":\"ElAmigosChecker.exe\",\"browser_download_url\":\"https://github.com/AleBenUni/ElAmigosChecker/releases/download/v1.2.0/ElAmigosChecker.exe\"}]}";
                AppUpdateInfo upd = AppUpdater.ParseLatestReleaseJson(relJson, new Version(1, 1, 2, 0));
                Assert(upd != null && upd.Version == "1.2.0" && upd.DownloadUrl.EndsWith("ElAmigosChecker.exe"), "AppUpdater parses valid newer GitHub release");
                Assert(AppUpdater.ParseLatestReleaseJson(relJson, new Version(1, 2, 0, 0)) == null, "AppUpdater returns null when already up to date");
                string draftJson = relJson.Replace("\"draft\":false", "\"draft\":true");
                Assert(AppUpdater.ParseLatestReleaseJson(draftJson, new Version(1, 0, 0, 0)) == null, "AppUpdater skips draft release");

                // 12b. AppUpdater SHA-256 extraction & verification
                string sampleSha = "a1b2c3d4e5f60718293a4b5c6d7e8f901234567890abcdef1234567890abcdef";
                string notesWithSha = "- Fix vari\n\n---\n**SHA-256 (`ElAmigosChecker.exe`):** `" + sampleSha.ToUpperInvariant() + "`";
                Assert(AppUpdater.ExtractExpectedSha256(notesWithSha) == sampleSha, "AppUpdater extracts lowercase SHA-256 from release notes");
                Assert(AppUpdater.ExtractExpectedSha256("SHA256: " + sampleSha) == sampleSha, "AppUpdater extracts SHA-256 from plain format");
                Assert(AppUpdater.ExtractExpectedSha256("Release notes without checksum") == "", "AppUpdater returns empty when notes have no SHA-256");

                string shaTmpFile = Path.Combine(Path.GetTempPath(), "ElAmigosChecker_ShaTest_" + Guid.NewGuid().ToString("N") + ".bin");
                try
                {
                    File.WriteAllText(shaTmpFile, "ElAmigosChecker-SHA256-Test", new UTF8Encoding(false));
                    string realHash = AppUpdater.ComputeFileSha256(shaTmpFile);
                    AppUpdater.VerifyFileSha256(shaTmpFile, realHash);
                    Assert(realHash.Length == 64, "AppUpdater VerifyFileSha256 passes on matching hash");

                    bool shaMismatchThrown = false;
                    string wrongHash = new string(realHash[0] == '0' ? '1' : '0', 64);
                    try { AppUpdater.VerifyFileSha256(shaTmpFile, wrongHash); }
                    catch (InvalidDataException) { shaMismatchThrown = true; }
                    Assert(shaMismatchThrown, "AppUpdater VerifyFileSha256 throws InvalidDataException on mismatch");
                }
                finally { try { if (File.Exists(shaTmpFile)) File.Delete(shaTmpFile); } catch { } }

                // 13. Auto-inherit new DefaultIgnoreFolders on existing apps.json
                string igTmp = Path.Combine(Path.GetTempPath(), "ElAmigosChecker_IgTest_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(igTmp);
                try
                {
                    File.WriteAllText(Path.Combine(igTmp, "apps.json"), "{\"ignoreFolders\":[\"MyHiddenGame\"]}");
                    bool igFirst; string igWarn;
                    AppConfig igCfg = AppConfig.Load(igTmp, out igFirst, out igWarn);
                    Assert(igCfg.ignoreFolders.Contains("MyHiddenGame") && igCfg.ignoreFolders.Contains("GameSave") && igCfg.ignoreFolders.Contains("XboxGames"), "Existing apps.json auto-inherits system DefaultIgnoreFolders");
                }
                finally { try { Directory.Delete(igTmp, true); } catch { } }

                // 14. PE executable fallback version validation (anti-false-positive filters)
                Assert(Scanner.NormalizeAndValidateExeVersion("3.0.16.0", "3.0.16") == "3.0.16", "Exe fallback accepts valid 3.0.16.0");
                Assert(Scanner.NormalizeAndValidateExeVersion("2.31.0.0", "2.51") == "2.31", "Exe fallback accepts valid 2.31.0.0");
                Assert(Scanner.NormalizeAndValidateExeVersion("0.0.0.0", "1.5.0") == "", "Exe fallback rejects 0.0.0.0");
                Assert(Scanner.NormalizeAndValidateExeVersion("1.0.0.0", "1.5.0") == "", "Exe fallback rejects untouched 1.0.0.0");
                Assert(Scanner.NormalizeAndValidateExeVersion("0, 1, 0, 1", "1.5.6") == "", "Exe fallback rejects 0.x stub against 1.x online");
                Assert(Scanner.NormalizeAndValidateExeVersion("UE5-CL-0", "1.2.4") == "", "Exe fallback rejects UE5-CL-0");
                Assert(Scanner.NormalizeAndValidateExeVersion("2022.3.62.7762112", "1.3.0") == "", "Exe fallback rejects Unity engine year version");
                Assert(Scanner.NormalizeAndValidateExeVersion("6000.3.17.13566802", "1.3.0") == "", "Exe fallback rejects Unity 6000 version");
                Assert(Scanner.NormalizeAndValidateExeVersion("1,0,95,9964", "1.05") == "", "Exe fallback rejects 4-part internal PE build vs 2-part patch");
                Assert(Scanner.NormalizeAndValidateExeVersion("14.44.35211.0", "1.5.0") == "", "Exe fallback rejects stray runtime major version");
                Assert(Scanner.NormalizeAndValidateExeVersion("1.5.0.0", "15.08.2026") == "", "Exe fallback rejects semver against date online");
                Assert(Scanner.NormalizeAndValidateExeVersion("1.5.0.0", "1911878") == "", "Exe fallback rejects semver against Build ID online");

                // 15. Recent updates tracking & 48h expiry
                DateTime nowUtc = DateTime.UtcNow;
                List<CatalogEntry> prevCat = new List<CatalogEntry> {
                    new CatalogEntry { Url = "https://elamigos.site/cp.html", Version = "2.31" },
                    new CatalogEntry { Url = "https://elamigos.site/ac.html", Version = "1.16.3" }
                };
                List<CatalogEntry> nextCat = new List<CatalogEntry> {
                    new CatalogEntry { Url = "https://elamigos.site/cp.html", Version = "2.51" },
                    new CatalogEntry { Url = "https://elamigos.site/ac.html", Version = "1.16.3" }
                };
                var oldRec = new Dictionary<string, RecentUpdateEntry>(StringComparer.OrdinalIgnoreCase) {
                    { "https://elamigos.site/ac.html", new RecentUpdateEntry { PrevVersion = "1.15", NewVersion = "1.16.3", DetectedAtUtc = nowUtc.AddHours(-60).ToString("o") } }
                };
                var recMap = CatalogService.ComputeRecentUpdates(prevCat, nextCat, oldRec, nowUtc);
                Assert(recMap.ContainsKey("https://elamigos.site/cp.html") && recMap["https://elamigos.site/cp.html"].PrevVersion == "2.31" && recMap["https://elamigos.site/cp.html"].NewVersion == "2.51", "RecentUpdates detects newer catalog version");
                Assert(!recMap.ContainsKey("https://elamigos.site/ac.html"), "RecentUpdates expires entries older than 48h and ignores unchanged");

                // Instantiate real WPF MainController, switch languages, test pills, and render visual tree!
                MainController ctrl = new MainController(appDir);
                ctrl.ApplyLanguage("en");
                ctrl.ApplyLanguage("it");
                ctrl.SetActiveFilter("Download");
                ctrl.SetActiveFilter("All");
                ctrl.Window.Show();
                ctrl.Window.Dispatcher.Invoke(new Action(delegate { }), DispatcherPriority.Loaded);
                ctrl.Window.Close();
                Console.WriteLine("[PASS] WPF MainController visual tree rendered cleanly (IT + EN + filters)");
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine("[ERROR] " + ex.ToString());
                return 1;
            }
        }
    }
}
