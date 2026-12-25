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

            string appDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? Environment.CurrentDirectory;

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
