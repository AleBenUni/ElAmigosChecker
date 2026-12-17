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
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)12288 | SecurityProtocolType.Tls11; }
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
