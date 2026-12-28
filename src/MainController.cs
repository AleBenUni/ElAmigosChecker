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
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace ElAmigosChecker
{
    public class MainController
    {
        private readonly string _appDir;
        private readonly Window _win;
        private AppConfig _cfg;
        private string _lang;
        private Dictionary<string, string> _T;
        private List<GameRow> _allRows = new List<GameRow>();
        private List<CatalogEntry> _catalog = new List<CatalogEntry>();
        private string _activeFilter = "All";
        private string _sortMember = "";
        private ListSortDirection _sortDir = ListSortDirection.Ascending;
        private bool _isScanning = false;
        private bool _rescanPending = false;
        private bool _rescanPendingOnline = false;
        private bool _rescanPendingForceFull = false;
        private int _cfgVersion = 0;
        private DateTime _scanStart;
        private DispatcherTimer _secTimer;
        private bool _isFirstRun;
        private string _configLoadWarning = "";
        private ScanOutput _lastScan;
        private string _lastCheckTime = "";
        private AppUpdateInfo _pendingAppUpdate;
        private bool _isUpdatingApp = false;

        private Button btnWinMin, btnWinMax, btnWinClose;
        private Border bdRoot;
        private Image imgTitleIcon;
        private ImageSource _appIcon;
        private TextBlock txtTitleBar, txtPcBadge, txtSummary, txtSelectedInfo, lblCopiesHeader;
        private ProgressBar pbLoading;
        private TextBox txtSearch;
        private Button btnClearSearch, pillAll, pillDownload, pillReadyI, pillVerify, pillOk;
        private Button btnAppUpdate, btnPaths, btnAddApp, btnHidden, btnUpdateAllReg, btnRefresh, btnExport, btnLang;
        private Button btnDetails, btnOpenSite, btnOpenG, btnOpenI, btnMatchSite, btnSetVerG, btnUpdateReg, btnRemoveApp;
        private DataGrid dgGames;
        private Border bdCopies;
        private StackPanel spCopiesList;
        private MenuItem miDetails, miOpenSite, miOpenG, miOpenI, miMatch, miSetVerG, miUpdateReg, miRemove;

        public MainController(string appDir)
        {
            _appDir = appDir;
            _cfg = AppConfig.Load(_appDir, out _isFirstRun, out _configLoadWarning);
            _lang = I18n.ResolveLang(_cfg.language);
            _T = I18n.Get(_lang);

            _win = (Window)XamlReader.Parse(WpfUi.MainWindowXaml());

            BindControls();
            WireEvents();
            ApplyLanguage(_lang);
        }

        public Window Window { get { return _win; } }

        private T Find<T>(string name) where T : class
        {
            return _win.FindName(name) as T;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private void ApplyWindowIconAndDarkChrome(Window w, bool isMain)
        {
            if (_appIcon != null) w.Icon = _appIcon;
            if (!isMain)
            {
                w.SourceInitialized += delegate {
                    try
                    {
                        IntPtr hwnd = new WindowInteropHelper(w).Handle;
                        int useDark = 1;
                        if (DwmSetWindowAttribute(hwnd, 20, ref useDark, sizeof(int)) != 0)
                            DwmSetWindowAttribute(hwnd, 19, ref useDark, sizeof(int));
                    }
                    catch { }
                };
            }
        }

        private void LoadEmbeddedIcon()
        {
            try
            {
                string exe = Assembly.GetExecutingAssembly().Location;
                using (System.Drawing.Icon ico = System.Drawing.Icon.ExtractAssociatedIcon(exe))
                {
                    if (ico != null)
                    {
                        _appIcon = Imaging.CreateBitmapSourceFromHIcon(
                            ico.Handle,
                            Int32Rect.Empty,
                            BitmapSizeOptions.FromEmptyOptions());
                        if (_appIcon.CanFreeze) _appIcon.Freeze();
                        _win.Icon = _appIcon;
                        if (imgTitleIcon != null) imgTitleIcon.Source = _appIcon;
                    }
                }
            }
            catch { }
        }

        private void BindControls()
        {
            btnWinMin = Find<Button>("btnWinMin");
            btnWinMax = Find<Button>("btnWinMax");
            btnWinClose = Find<Button>("btnWinClose");
            bdRoot = Find<Border>("bdRoot");
            imgTitleIcon = Find<Image>("imgTitleIcon");
            LoadEmbeddedIcon();

            txtTitleBar = Find<TextBlock>("txtTitleBar");
            string appTitle = "ElAmigosChecker v" + AppUpdater.FormatVersion(AppUpdater.CurrentVersion());
            _win.Title = appTitle;
            if (txtTitleBar != null) txtTitleBar.Text = appTitle;

            txtPcBadge = Find<TextBlock>("txtPcBadge");
            txtSummary = Find<TextBlock>("txtSummary");
            txtSelectedInfo = Find<TextBlock>("txtSelectedInfo");
            lblCopiesHeader = Find<TextBlock>("lblCopiesHeader");
            pbLoading = Find<ProgressBar>("pbLoading");
            txtSearch = Find<TextBox>("txtSearch");
            btnClearSearch = Find<Button>("btnClearSearch");
            pillAll = Find<Button>("pillAll");
            pillDownload = Find<Button>("pillDownload");
            pillReadyI = Find<Button>("pillReadyI");
            pillVerify = Find<Button>("pillVerify");
            pillOk = Find<Button>("pillOk");
            btnAppUpdate = Find<Button>("btnAppUpdate");
            btnPaths = Find<Button>("btnPaths");
            btnAddApp = Find<Button>("btnAddApp");
            btnHidden = Find<Button>("btnHidden");
            btnUpdateAllReg = Find<Button>("btnUpdateAllReg");
            btnRefresh = Find<Button>("btnRefresh");
            btnExport = Find<Button>("btnExport");
            btnLang = Find<Button>("btnLang");
            btnDetails = Find<Button>("btnDetails");
            btnOpenSite = Find<Button>("btnOpenSite");
            btnOpenG = Find<Button>("btnOpenG");
            btnOpenI = Find<Button>("btnOpenI");
            btnMatchSite = Find<Button>("btnMatchSite");
            btnSetVerG = Find<Button>("btnSetVerG");
            btnUpdateReg = Find<Button>("btnUpdateReg");
            btnRemoveApp = Find<Button>("btnRemoveApp");
            dgGames = Find<DataGrid>("dgGames");
            bdCopies = Find<Border>("bdCopies");
            spCopiesList = Find<StackPanel>("spCopiesList");

            miDetails = Find<MenuItem>("miDetails");
            miOpenSite = Find<MenuItem>("miOpenSite");
            miOpenG = Find<MenuItem>("miOpenG");
            miOpenI = Find<MenuItem>("miOpenI");
            miMatch = Find<MenuItem>("miMatch");
            miSetVerG = Find<MenuItem>("miSetVerG");
            miUpdateReg = Find<MenuItem>("miUpdateReg");
            miRemove = Find<MenuItem>("miRemove");

            txtPcBadge.Text = AppConfig.PcName();

            _secTimer = new DispatcherTimer();
            _secTimer.Interval = TimeSpan.FromMilliseconds(250);
            _secTimer.Tick += delegate {
                if (_isScanning)
                {
                    int sec = (int)(DateTime.Now - _scanStart).TotalSeconds;
                    txtSummary.Text = _T["Scanning"] + " (" + sec + "s)";
                }
            };
        }

        private bool TrySaveConfig(bool bumpDataVersion = true)
        {
            if (bumpDataVersion) _cfgVersion++;
            try
            {
                _cfg.Save(_appDir);
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, _T["MsgError"], MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }

        private void WireEvents()
        {
            btnWinMin.Click += delegate { _win.WindowState = WindowState.Minimized; };
            btnWinMax.Click += delegate {
                _win.WindowState = (_win.WindowState == WindowState.Maximized) ? WindowState.Normal : WindowState.Maximized;
            };
            btnWinClose.Click += delegate { _win.Close(); };
            _win.Closed += delegate { _secTimer.Stop(); };
            _win.StateChanged += delegate {
                bool isMax = (_win.WindowState == WindowState.Maximized);
                Thickness rb = SystemParameters.WindowResizeBorderThickness;
                bdRoot.Padding = isMax ? new Thickness(rb.Left + 3, rb.Top + 3, rb.Right + 3, rb.Bottom + 3) : new Thickness(0);
                btnWinMax.Content = isMax ? "\u2750" : "\u25A1";
                btnWinMax.ToolTip = isMax ? _T["WinRestore"] : _T["WinMaximize"];
            };

            pillAll.Click += delegate { SetActiveFilter("All"); };
            pillDownload.Click += delegate { SetActiveFilter("Download"); };
            pillReadyI.Click += delegate { SetActiveFilter("ReadyI"); };
            pillVerify.Click += delegate { SetActiveFilter("Verify"); };
            pillOk.Click += delegate { SetActiveFilter("Ok"); };

            txtSearch.TextChanged += delegate { ApplyFilter(); };
            btnClearSearch.Click += delegate { txtSearch.Text = ""; txtSearch.Focus(); };
            txtSearch.PreviewKeyDown += delegate(object s, KeyEventArgs e) {
                if (e.Key == Key.Escape) { e.Handled = true; txtSearch.Text = ""; }
            };

            _win.PreviewKeyDown += delegate(object s, KeyEventArgs e) {
                if (e.Key == Key.F5) { e.Handled = true; StartScanAsync(false, true); }
                else if (e.Key == Key.F && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                {
                    e.Handled = true; txtSearch.Focus(); txtSearch.SelectAll();
                }
            };

            dgGames.SelectionChanged += delegate { UpdateSelectionUi(); };
            dgGames.MouseDoubleClick += delegate { ShowDetailsSelected(); };
            dgGames.Sorting += delegate(object s, DataGridSortingEventArgs e) {
                e.Handled = true;
                string member = e.Column.SortMemberPath ?? "";
                if (string.IsNullOrEmpty(member)) return;
                if (_sortMember == member)
                    _sortDir = (_sortDir == ListSortDirection.Ascending) ? ListSortDirection.Descending : ListSortDirection.Ascending;
                else
                {
                    _sortMember = member;
                    _sortDir = ListSortDirection.Ascending;
                }
                ApplyFilter();
            };
            dgGames.PreviewKeyDown += delegate(object s, KeyEventArgs e) {
                if (e.Key == Key.Return && dgGames.SelectedItem != null) { e.Handled = true; ShowDetailsSelected(); }
            };

            btnLang.Click += delegate {
                string next = _lang == "it" ? "en" : "it";
                _cfg.language = next;
                TrySaveConfig(false);
                ApplyLanguage(next);
            };

            btnAppUpdate.Click += delegate { PerformAppUpdate(); };
            btnPaths.Click += delegate {
                if (ShowPathsDialog()) ReloadCacheAndRefreshOnline();
            };
            btnAddApp.Click += delegate {
                if (ShowAddAppDialog()) ReloadCacheAndRefreshOnline();
            };
            btnHidden.Click += delegate {
                if (ShowHiddenDialog()) ReloadCacheAndRefreshOnline();
            };
            btnRefresh.Click += delegate { StartScanAsync(false, true); };
            btnExport.Click += delegate { ExportCsv(); };

            btnDetails.Click += delegate { ShowDetailsSelected(); };
            miDetails.Click += delegate { ShowDetailsSelected(); };
            btnOpenSite.Click += delegate { OpenSiteSelected(); };
            miOpenSite.Click += delegate { OpenSiteSelected(); };
            btnOpenG.Click += delegate { OpenInstallSelected(); };
            miOpenG.Click += delegate { OpenInstallSelected(); };
            btnOpenI.Click += delegate { OpenInstallerSelected(); };
            miOpenI.Click += delegate { OpenInstallerSelected(); };
            btnMatchSite.Click += delegate { if (ShowMatchDialog()) ReloadCacheAndRefreshOnline(); };
            miMatch.Click += delegate { if (ShowMatchDialog()) ReloadCacheAndRefreshOnline(); };
            btnSetVerG.Click += delegate {
                GameRow sel = dgGames.SelectedItem as GameRow;
                if (sel != null && sel.Copies.Count > 0)
                {
                    if (ShowSetVerDialog(sel.BaseName, sel.Copies[0].ManualKey, sel.Copies[0].Version))
                        ReloadCacheAndRefreshOnline();
                }
            };
            miSetVerG.Click += delegate {
                GameRow sel = dgGames.SelectedItem as GameRow;
                if (sel != null && sel.Copies.Count > 0)
                {
                    if (ShowSetVerDialog(sel.BaseName, sel.Copies[0].ManualKey, sel.Copies[0].Version))
                        ReloadCacheAndRefreshOnline();
                }
            };
            btnUpdateReg.Click += delegate { SyncSelectedRegistry(); };
            miUpdateReg.Click += delegate { SyncSelectedRegistry(); };
            btnUpdateAllReg.Click += delegate { SyncAllRegistries(); };
            btnRemoveApp.Click += delegate { RemoveOrHideSelected(); };
            miRemove.Click += delegate { RemoveOrHideSelected(); };

            _win.ContentRendered += delegate {
                if (!string.IsNullOrEmpty(_configLoadWarning))
                {
                    MessageBox.Show(_configLoadWarning, _T["MsgWarning"], MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                if (_isFirstRun)
                {
                    TrySaveConfig();
                    ShowPathsDialog();
                }
                // Instant cache-first load (< 30 ms), followed immediately by background ETag check!
                ReloadCacheAndRefreshOnline();
                CheckAppUpdateAsync();
            };
        }

        private void CheckAppUpdateAsync()
        {
            Task.Run(delegate {
                return AppUpdater.CheckForUpdate();
            }).ContinueWith(delegate(Task<AppUpdateInfo> t) {
                if (t.IsFaulted || t.Result == null) return;
                if (_win.Dispatcher.HasShutdownStarted || _win.Dispatcher.HasShutdownFinished) return;
                _win.Dispatcher.BeginInvoke(new Action(delegate {
                    _pendingAppUpdate = t.Result;
                    btnAppUpdate.Content = string.Format(_T["BtnAppUpdate"], _pendingAppUpdate.Version);
                    btnAppUpdate.ToolTip = _pendingAppUpdate.ReleaseUrl;
                    btnAppUpdate.Visibility = Visibility.Visible;
                }));
            });
        }

        private void PerformAppUpdate()
        {
            if (_pendingAppUpdate == null || _isUpdatingApp) return;
            string curVer = AppUpdater.FormatVersion(AppUpdater.CurrentVersion());
            string msg = string.Format(_T["MsgConfirmAppUpdate"], _pendingAppUpdate.Version, curVer);
            if (MessageBox.Show(msg, "ElAmigos Checker", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            _isUpdatingApp = true;
            btnAppUpdate.IsEnabled = false;
            btnAppUpdate.Content = _T["BtnAppUpdating"];
            AppUpdateInfo info = _pendingAppUpdate;
            string exePath = Assembly.GetExecutingAssembly().Location;

            Task.Run(delegate {
                AppUpdater.DownloadAndApplyUpdate(info, exePath);
            }).ContinueWith(delegate(Task t) {
                if (_win.Dispatcher.HasShutdownStarted || _win.Dispatcher.HasShutdownFinished) return;
                _win.Dispatcher.BeginInvoke(new Action(delegate {
                    if (t.IsFaulted)
                    {
                        _isUpdatingApp = false;
                        btnAppUpdate.IsEnabled = true;
                        btnAppUpdate.Content = string.Format(_T["BtnAppUpdate"], info.Version);
                        string err = t.Exception != null && t.Exception.InnerException != null
                            ? t.Exception.InnerException.Message
                            : (t.Exception != null ? t.Exception.Message : "Unknown error");
                        if (MessageBox.Show(string.Format(_T["MsgAppUpdateFail"], err), _T["MsgError"], MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                            OpenSafeUrl(info.ReleaseUrl);
                        return;
                    }
                    try
                    {
                        Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = true });
                    }
                    catch { }
                    if (Application.Current != null) Application.Current.Shutdown();
                    else _win.Close();
                }));
            });
        }

        private void ReloadCacheAndRefreshOnline()
        {
            if (_isScanning)
            {
                _rescanPending = true;
                _rescanPendingOnline = true;
                return;
            }
            AppConfig snap = _cfg.Clone();
            string snapLang = _lang;
            int snapVer = _cfgVersion;
            Task.Run(delegate {
                return Scanner.RunScan(_appDir, snap, snapLang, true, false);
            }).ContinueWith(delegate(Task<ScanOutput> t) {
                if (_win.Dispatcher.HasShutdownStarted || _win.Dispatcher.HasShutdownFinished) return;
                _win.Dispatcher.BeginInvoke(new Action(delegate {
                    if (!t.IsFaulted && !_isScanning && snapVer == _cfgVersion)
                        ApplyScanOutput(t.Result);
                    StartScanAsync(false, false);
                }));
            });
        }

        public void StartScanAsync(bool cacheOnly, bool forceFull)
        {
            if (_isScanning)
            {
                _rescanPending = true;
                if (!cacheOnly) _rescanPendingOnline = true;
                if (forceFull) _rescanPendingForceFull = true;
                return;
            }
            _isScanning = true;
            _rescanPending = false;
            _rescanPendingOnline = false;
            _rescanPendingForceFull = false;
            btnRefresh.IsEnabled = false;
            pbLoading.Visibility = Visibility.Visible;
            _scanStart = DateTime.Now;
            txtSummary.Text = _T["Scanning"] + " (0s)";
            _secTimer.Start();

            AppConfig snap = _cfg.Clone();
            string snapLang = _lang;
            int snapVer = _cfgVersion;
            Task.Run(delegate {
                return Scanner.RunScan(_appDir, snap, snapLang, cacheOnly, forceFull);
            }).ContinueWith(delegate(Task<ScanOutput> t) {
                if (_win.Dispatcher.HasShutdownStarted || _win.Dispatcher.HasShutdownFinished) return;
                _win.Dispatcher.BeginInvoke(new Action(delegate {
                    _secTimer.Stop();
                    _isScanning = false;
                    pbLoading.Visibility = Visibility.Collapsed;
                    btnRefresh.IsEnabled = true;

                    bool hasPending = _rescanPending;
                    bool pendOnline = _rescanPendingOnline;
                    bool pendForce = _rescanPendingForceFull;
                    _rescanPending = false;
                    _rescanPendingOnline = false;
                    _rescanPendingForceFull = false;

                    if (t.IsFaulted && t.Exception != null)
                    {
                        MessageBox.Show(t.Exception.InnerException != null ? t.Exception.InnerException.Message : t.Exception.Message, _T["MsgError"], MessageBoxButton.OK, MessageBoxImage.Error);
                        if (hasPending) StartScanAsync(!pendOnline, pendForce);
                        return;
                    }

                    bool stale = (hasPending || snapVer != _cfgVersion);
                    if (!stale)
                    {
                        ApplyScanOutput(t.Result);
                    }
                    else
                    {
                        StartScanAsync(!pendOnline, pendForce);
                    }
                }));
            });
        }

        private void ApplyScanOutput(ScanOutput scan)
        {
            string prevKey = (dgGames.SelectedItem as GameRow) != null ? ((GameRow)dgGames.SelectedItem).Key : null;
            _lastScan = scan;
            _lastCheckTime = DateTime.Now.ToString("HH:mm:ss");
            _allRows = scan.Rows;
            foreach (GameRow r in _allRows)
            {
                r.Stato = I18n.StatusLabel(r.Code, _lang);
                if (r.IsNewRelease)
                {
                    r.NewBadgeText = _T["BadgeNew"];
                    string cleanVer = CleanSortVer(r.Online);
                    r.OnlineTooltip = string.IsNullOrEmpty(r.PrevOnlineVer)
                        ? string.Format(_T["OnlineNewTagTip"], cleanVer)
                        : string.Format(_T["OnlineNewTip"], r.PrevOnlineVer, cleanVer);
                }
            }
            if (scan.Catalog != null && scan.Catalog.Count > 0) _catalog = scan.Catalog;

            UpdatePillCounts();
            UpdateSummaryText();

            ApplyFilter();

            if (prevKey != null)
            {
                foreach (object item in dgGames.Items)
                {
                    GameRow gr = item as GameRow;
                    if (gr != null && gr.Key == prevKey) { dgGames.SelectedItem = gr; break; }
                }
            }
        }

        private void UpdateSummaryText()
        {
            if (_lastScan == null || _isScanning) return;
            if (_lastScan.NoPaths)
            {
                txtSummary.Text = _T["NoPaths"];
            }
            else
            {
                List<string> parts = new List<string>();
                parts.Add(_T["LastCheck"] + ": " + _lastCheckTime);
                parts.Add(_catalog.Count + " " + _T["CatalogTitles"]);
                int newCnt = _allRows.Count(r => r.IsNewRelease);
                if (newCnt > 0) parts.Add(newCnt + " " + _T["SummaryNewUpdates"]);
                if (_lastScan.Source == CatalogSource.NotModified304) parts.Add(_T["Cached304"]);
                foreach (string w in _lastScan.Warnings) parts.Add(w);
                txtSummary.Text = string.Join("   •   ", parts);
            }
        }

        public void ApplyLanguage(string lang)
        {
            _lang = lang;
            _T = I18n.Get(lang);

            btnPaths.Content = _T["BtnPaths"];
            if (_pendingAppUpdate != null)
                btnAppUpdate.Content = _isUpdatingApp ? _T["BtnAppUpdating"] : string.Format(_T["BtnAppUpdate"], _pendingAppUpdate.Version);
            btnAddApp.Content = _T["BtnAdd"];
            btnHidden.Content = _T["BtnHidden"];
            btnRefresh.Content = _T["BtnRefresh"];
            btnExport.Content = _T["BtnExport"];
            btnLang.Content = _T["LangToggle"];
            txtSearch.ToolTip = _T["SearchTip"];

            dgGames.Columns[0].Header = _T["ColGame"];
            dgGames.Columns[1].Header = _T["ColInstalled"];
            dgGames.Columns[2].Header = _T["ColRegistry"];
            dgGames.Columns[3].Header = _T["ColInstaller"];
            dgGames.Columns[4].Header = _T["ColOnline"];
            dgGames.Columns[5].Header = _T["ColStatus"];

            btnDetails.Content = _T["BtnDetails"];
            btnOpenSite.Content = _T["BtnOpenSite"];
            btnOpenG.Content = _T["BtnOpenInstall"];
            btnOpenI.Content = _T["BtnOpenInstaller"];
            btnMatchSite.Content = _T["BtnMatch"];
            btnSetVerG.Content = _T["BtnSetVer"];
            btnUpdateReg.Content = _T["BtnUpdateReg"];
            btnRemoveApp.Content = _T["BtnRemove"];
            lblCopiesHeader.Text = _T["CopiesHeader"];

            miDetails.Header = _T["MiDetails"];
            miOpenSite.Header = _T["MiOpenSite"];
            miOpenG.Header = _T["MiOpenInstall"];
            miOpenI.Header = _T["MiOpenInstaller"];
            miMatch.Header = _T["MiMatch"];
            miSetVerG.Header = _T["MiSetVer"];
            miUpdateReg.Header = _T["MiUpdateReg"];
            miRemove.Header = _T["MiRemove"];

            btnWinMin.ToolTip = _T["WinMinimize"];
            btnWinMax.ToolTip = (_win.WindowState == WindowState.Maximized) ? _T["WinRestore"] : _T["WinMaximize"];
            btnWinClose.ToolTip = _T["WinClose"];

            foreach (GameRow r in _allRows)
            {
                r.Stato = I18n.StatusLabel(r.Code, _lang);
                if (r.IsNewRelease)
                {
                    r.NewBadgeText = _T["BadgeNew"];
                    string cleanVer = CleanSortVer(r.Online);
                    r.OnlineTooltip = string.IsNullOrEmpty(r.PrevOnlineVer)
                        ? string.Format(_T["OnlineNewTagTip"], cleanVer)
                        : string.Format(_T["OnlineNewTip"], r.PrevOnlineVer, cleanVer);
                }
            }

            UpdatePillCounts();
            UpdateSummaryText();
            UpdateSelectionUi();
        }

        private void UpdatePillCounts()
        {
            int tot = _allRows.Count;
            int dl = _allRows.Count(r => r.Code == StatusCode.Download || r.Code == StatusCode.DownloadInstallOnly || r.Code == StatusCode.DownloadNotInstalled || r.Code == StatusCode.DownloadTracked);
            int rdy = _allRows.Count(r => r.Code == StatusCode.InstallReady || r.Code == StatusCode.ReadyNotInstalled);
            int ver = _allRows.Count(r => r.Code == StatusCode.FormatMismatch || r.Code == StatusCode.UnknownInstalled || r.Code == StatusCode.NotOnSite || r.Code == StatusCode.NoVersionTag || r.Code == StatusCode.OfflineLocal);
            int ok = _allRows.Count(r => r.Code == StatusCode.UpToDate || r.Code == StatusCode.UpToDateInstallOnly || r.Code == StatusCode.UpToDateOldInst);

            pillAll.Content = _T["PillAll"] + " (" + tot + ")";
            pillDownload.Content = _T["PillDownload"] + " (" + dl + ")";
            pillReadyI.Content = _T["PillReady"] + " (" + rdy + ")";
            pillVerify.Content = _T["PillVerify"] + " (" + ver + ")";
            pillOk.Content = _T["PillOk"] + " (" + ok + ")";

            int regOut = _allRows.SelectMany(r => r.Copies).Count(c => c.IsRegMismatch);
            btnUpdateAllReg.IsEnabled = regOut > 0;
            btnUpdateAllReg.Content = regOut > 0 ? (_T["BtnSyncAllReg"] + " (" + regOut + ")") : _T["BtnSyncAllReg"];
        }

        public void SetActiveFilter(string cat)
        {
            _activeFilter = cat;
            BrushConverter bc = new BrushConverter();
            pillAll.BorderBrush = (Brush)bc.ConvertFromString(cat == "All" ? "#CBA6F7" : "#3E4059");
            pillDownload.BorderBrush = (Brush)bc.ConvertFromString(cat == "Download" ? "#F38BA8" : "#3B2533");
            pillReadyI.BorderBrush = (Brush)bc.ConvertFromString(cat == "ReadyI" ? "#F9E2AF" : "#3D3624");
            pillVerify.BorderBrush = (Brush)bc.ConvertFromString(cat == "Verify" ? "#89DCEB" : "#283A4A");
            pillOk.BorderBrush = (Brush)bc.ConvertFromString(cat == "Ok" ? "#A6E3A1" : "#263B2F");
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            string q = (txtSearch.Text ?? "").Trim().ToLowerInvariant();
            btnClearSearch.Visibility = q.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

            List<GameRow> filtered = new List<GameRow>();
            foreach (GameRow r in _allRows)
            {
                if (q.Length > 0 && r.Gioco.ToLowerInvariant().IndexOf(q, StringComparison.Ordinal) < 0)
                    continue;
                bool keep = true;
                if (_activeFilter == "Download")
                    keep = (r.Code == StatusCode.Download || r.Code == StatusCode.DownloadInstallOnly || r.Code == StatusCode.DownloadNotInstalled || r.Code == StatusCode.DownloadTracked);
                else if (_activeFilter == "ReadyI")
                    keep = (r.Code == StatusCode.InstallReady || r.Code == StatusCode.ReadyNotInstalled);
                else if (_activeFilter == "Verify")
                    keep = (r.Code == StatusCode.FormatMismatch || r.Code == StatusCode.UnknownInstalled || r.Code == StatusCode.NotOnSite || r.Code == StatusCode.NoVersionTag || r.Code == StatusCode.OfflineLocal);
                else if (_activeFilter == "Ok")
                    keep = (r.Code == StatusCode.UpToDate || r.Code == StatusCode.UpToDateInstallOnly || r.Code == StatusCode.UpToDateOldInst);
                if (keep) filtered.Add(r);
            }
            if (!string.IsNullOrEmpty(_sortMember))
            {
                int mult = (_sortDir == ListSortDirection.Ascending) ? 1 : -1;
                filtered.Sort((a, b) => mult * CompareRows(a, b, _sortMember));
            }
            dgGames.ItemsSource = filtered;
            foreach (DataGridColumn col in dgGames.Columns)
            {
                if (!string.IsNullOrEmpty(_sortMember) && col.SortMemberPath == _sortMember)
                    col.SortDirection = _sortDir;
                else
                    col.SortDirection = null;
            }
        }

        private static string CleanSortVer(string v)
        {
            if (string.IsNullOrWhiteSpace(v) || v == "-") return "";
            string s = v.Replace("[Hypervisor]", "").Trim();
            int slash = s.IndexOf('/');
            if (slash >= 0) s = s.Substring(0, slash).Trim();
            return s;
        }

        private static int CompareRows(GameRow a, GameRow b, string member)
        {
            int cmp;
            switch (member)
            {
                case "InstallataG":
                    cmp = VersionEngine.Compare(CleanSortVer(a.InstallataG), CleanSortVer(b.InstallataG));
                    break;
                case "Registro":
                    cmp = VersionEngine.Compare(CleanSortVer(a.Registro), CleanSortVer(b.Registro));
                    break;
                case "InstallerI":
                    cmp = VersionEngine.Compare(CleanSortVer(a.InstallerI), CleanSortVer(b.InstallerI));
                    break;
                case "Online":
                    cmp = VersionEngine.Compare(CleanSortVer(a.Online), CleanSortVer(b.Online));
                    break;
                case "Priority":
                    cmp = a.Priority.CompareTo(b.Priority);
                    break;
                default:
                    cmp = string.Compare(a.BaseName, b.BaseName, StringComparison.OrdinalIgnoreCase);
                    break;
            }
            return cmp != 0 ? cmp : string.Compare(a.BaseName, b.BaseName, StringComparison.OrdinalIgnoreCase);
        }

        private void UpdateSelectionUi()
        {
            GameRow sel = dgGames.SelectedItem as GameRow;
            bool hasUrl = sel != null && !string.IsNullOrEmpty(sel.Url);
            bool hasG = sel != null && sel.Copies.Count > 0;
            bool hasI = sel != null && !string.IsNullOrEmpty(sel.IPath) && (Directory.Exists(sel.IPath) || File.Exists(sel.IPath));
            bool canReg = sel != null && sel.HasRegMismatch;

            btnDetails.IsEnabled = hasUrl; miDetails.IsEnabled = hasUrl;
            btnOpenSite.IsEnabled = hasUrl; miOpenSite.IsEnabled = hasUrl;
            btnOpenG.IsEnabled = hasG; miOpenG.IsEnabled = hasG;
            btnOpenI.IsEnabled = hasI; miOpenI.IsEnabled = hasI;
            btnMatchSite.IsEnabled = sel != null; miMatch.IsEnabled = sel != null;
            btnSetVerG.IsEnabled = hasG; miSetVerG.IsEnabled = hasG;
            btnUpdateReg.IsEnabled = canReg; miUpdateReg.IsEnabled = canReg;
            btnRemoveApp.IsEnabled = sel != null; miRemove.IsEnabled = sel != null;

            if (sel == null)
            {
                txtSelectedInfo.Text = _T["SelectHint"];
                bdCopies.Visibility = Visibility.Collapsed;
                spCopiesList.Children.Clear();
                return;
            }

            List<string> locs = new List<string>();
            if (hasG) locs.Add(sel.Copies[0].CopyPath);
            if (hasI) locs.Add(sel.ICount > 1 ? (sel.IPath + " (+" + (sel.ICount - 1) + ")") : sel.IPath);
            txtSelectedInfo.Text = locs.Count > 0 ? string.Join("   •   ", locs) : sel.BaseName;

            // Populate inline copies drawer ONLY when 2+ copies exist on this PC
            spCopiesList.Children.Clear();
            if (sel.Copies.Count > 1)
            {
                BrushConverter bc = new BrushConverter();
                foreach (InstallCopyView copy in sel.Copies)
                {
                    InstallCopyView cLocal = copy;
                    DockPanel dp = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 2, 0, 2) };

                    StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
                    Button bOpen = new Button { Content = _T["BtnOpenInstall"], Padding = new Thickness(8, 3, 8, 3), FontSize = 11.5 };
                    bOpen.Click += delegate { OpenExplorer(cLocal.CopyPath); };
                    right.Children.Add(bOpen);

                    Button bVer = new Button { Content = _T["BtnSetVer"], Padding = new Thickness(8, 3, 8, 3), FontSize = 11.5 };
                    bVer.Click += delegate {
                        if (ShowSetVerDialog(sel.BaseName, cLocal.ManualKey, cLocal.Version))
                            ReloadCacheAndRefreshOnline();
                    };
                    right.Children.Add(bVer);

                    if (cLocal.IsRegMismatch)
                    {
                        Button bReg = new Button { Content = _T["BtnUpdateReg"], Padding = new Thickness(8, 3, 8, 3), FontSize = 11.5, Margin = new Thickness(0) };
                        bReg.Click += delegate {
                            string cmsg = string.Format(_T["MsgConfirmReg"], sel.BaseName, cLocal.Reg.DisplayVersion, cLocal.Version);
                            if (MessageBox.Show(cmsg, _T["BtnUpdateReg"], MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                                return;
                            try
                            {
                                Scanner.UpdateRegistryBatch(new List<InstallCopyView> { cLocal });
                                MessageBox.Show(_T["MsgRegDone"], "OK", MessageBoxButton.OK, MessageBoxImage.Information);
                                ReloadCacheAndRefreshOnline();
                            }
                            catch (Exception ex) { MessageBox.Show(ex.Message, _T["MsgError"], MessageBoxButton.OK, MessageBoxImage.Error); }
                        };
                        right.Children.Add(bReg);
                    }
                    DockPanel.SetDock(right, Dock.Right);
                    dp.Children.Add(right);

                    Grid left = new Grid { VerticalAlignment = VerticalAlignment.Center };
                    left.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    left.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    left.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    TextBlock tbPath = new TextBlock {
                        Text = cLocal.CopyPath,
                        ToolTip = cLocal.CopyPath,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        FontFamily = new FontFamily("Consolas"),
                        FontSize = 12,
                        Foreground = (Brush)bc.ConvertFromString("#F2F4FF"),
                        Margin = new Thickness(0, 0, 12, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    Grid.SetColumn(tbPath, 0);
                    left.Children.Add(tbPath);

                    TextBlock tbVer = new TextBlock {
                        Text = cLocal.VersionDisplay,
                        FontFamily = new FontFamily("Consolas"),
                        FontSize = 12,
                        Foreground = (Brush)bc.ConvertFromString("#A6E3A1"),
                        Margin = new Thickness(0, 0, 12, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    Grid.SetColumn(tbVer, 1);
                    left.Children.Add(tbVer);

                    TextBlock tbReg = new TextBlock {
                        Text = cLocal.RegDisplay,
                        FontFamily = new FontFamily("Consolas"),
                        FontSize = 12,
                        Foreground = (Brush)bc.ConvertFromString(cLocal.RegFg),
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    Grid.SetColumn(tbReg, 2);
                    left.Children.Add(tbReg);

                    dp.Children.Add(left);
                    spCopiesList.Children.Add(dp);
                }
                bdCopies.Visibility = Visibility.Visible;
            }
            else
            {
                bdCopies.Visibility = Visibility.Collapsed;
            }
        }

        private static void OpenExplorer(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (File.Exists(path))
                Process.Start("explorer.exe", "/select,\"" + path + "\"");
            else if (Directory.Exists(path))
                Process.Start("explorer.exe", "\"" + path + "\"");
        }

        private void OpenSafeUrl(string url)
        {
            if (!CatalogService.IsSafeHttpUrl(url)) return;
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, _T["MsgError"], MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OpenSiteSelected()
        {
            GameRow sel = dgGames.SelectedItem as GameRow;
            if (sel != null) OpenSafeUrl(sel.Url);
        }

        private void OpenInstallSelected()
        {
            GameRow sel = dgGames.SelectedItem as GameRow;
            if (sel != null && sel.Copies.Count > 0) OpenExplorer(sel.Copies[0].CopyPath);
        }

        private void OpenInstallerSelected()
        {
            GameRow sel = dgGames.SelectedItem as GameRow;
            if (sel != null && !string.IsNullOrEmpty(sel.IPath)) OpenExplorer(sel.IPath);
        }

        private void ShowDetailsSelected()
        {
            GameRow sel = dgGames.SelectedItem as GameRow;
            if (sel == null || string.IsNullOrEmpty(sel.Url)) return;

            string xaml = @"
<Window xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
        xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
        Title=""Details"" Height=""460"" Width=""660""
        WindowStartupLocation=""CenterOwner"" Background=""#161622"" Foreground=""#CDD6F4"" FontFamily=""Segoe UI"">
    <Window.Resources>" + WpfUi.SharedStyles + @"</Window.Resources>
    <Grid Margin=""16"">
        <Grid.RowDefinitions>
            <RowDefinition Height=""*""/>
            <RowDefinition Height=""Auto""/>
        </Grid.RowDefinitions>
        <TextBox Name=""tbDetails"" Grid.Row=""0"" IsReadOnly=""True"" TextWrapping=""Wrap"" VerticalScrollBarVisibility=""Auto""
                 Background=""#1C1C2B"" Foreground=""#CDD6F4"" BorderBrush=""#2E3047"" Padding=""12"" FontFamily=""Consolas"" FontSize=""12.5""/>
        <StackPanel Grid.Row=""1"" Orientation=""Horizontal"" HorizontalAlignment=""Right"" Margin=""0,12,0,0"">
            <Button Name=""btnDetOpenWeb"" Background=""#89B4FA"" Foreground=""#11111B"" BorderBrush=""#89B4FA""/>
            <Button Name=""btnCloseDet"" Width=""90"" Margin=""0""/>
        </StackPanel>
    </Grid>
</Window>";
            Window dlg = (Window)XamlReader.Parse(xaml);
            dlg.Owner = _win;
            ApplyWindowIconAndDarkChrome(dlg, false);
            dlg.Title = _T["BtnDetails"] + " - " + sel.BaseName;
            TextBox tb = (TextBox)dlg.FindName("tbDetails");
            Button bWeb = (Button)dlg.FindName("btnDetOpenWeb");
            Button bClose = (Button)dlg.FindName("btnCloseDet");
            tb.Text = _T["LoadingDetails"];
            bWeb.Content = _T["DlgOpenWeb"];
            bClose.Content = _T["DlgClose"];
            string url = sel.Url;
            bWeb.Click += delegate { OpenSafeUrl(url); };
            bClose.Click += delegate { dlg.Close(); };

            Task.Run(delegate {
                return CatalogService.FetchReleaseDetails(url);
            }).ContinueWith(delegate(Task<string> t) {
                dlg.Dispatcher.BeginInvoke(new Action(delegate {
                    if (!dlg.IsVisible) return;
                    tb.Text = t.IsFaulted ? (t.Exception.InnerException != null ? t.Exception.InnerException.Message : t.Exception.Message) : t.Result;
                }));
            });

            dlg.ShowDialog();
        }

        private bool ShowPathsDialog()
        {
            List<string> instList = new List<string>(_cfg.installPaths);
            List<string> setupList = new List<string>(_cfg.installerPaths);

            string xaml = @"
<Window xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
        xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
        Title=""Paths"" Height=""520"" Width=""640""
        WindowStartupLocation=""CenterOwner"" Background=""#161622"" Foreground=""#CDD6F4"" FontFamily=""Segoe UI"">
    <Window.Resources>" + WpfUi.SharedStyles + @"</Window.Resources>
    <Grid Margin=""18"">
        <Grid.RowDefinitions>
            <RowDefinition Height=""Auto""/>
            <RowDefinition Height=""Auto""/>
            <RowDefinition Height=""*""/>
            <RowDefinition Height=""Auto""/>
            <RowDefinition Height=""Auto""/>
            <RowDefinition Height=""*""/>
            <RowDefinition Height=""Auto""/>
            <RowDefinition Height=""Auto""/>
        </Grid.RowDefinitions>
        <TextBlock Name=""lblDesc"" Grid.Row=""0"" TextWrapping=""Wrap"" Foreground=""#9399B2"" FontSize=""12.5"" Margin=""0,0,0,12""/>
        <TextBlock Name=""lblInst"" Grid.Row=""1"" FontWeight=""SemiBold"" Margin=""0,0,0,6""/>
        <ListBox Name=""lbInst"" Grid.Row=""2"" Background=""#1C1C2B"" Foreground=""#CDD6F4"" BorderBrush=""#2E3047"" Padding=""4"" FontSize=""12.5""/>
        <StackPanel Grid.Row=""3"" Orientation=""Horizontal"" Margin=""0,6,0,14"">
            <Button Name=""btnAddInst"" Background=""#2A243D"" Foreground=""#CBA6F7"" BorderBrush=""#493B6B""/>
            <Button Name=""btnDelInst""/>
        </StackPanel>
        <TextBlock Name=""lblSetup"" Grid.Row=""4"" FontWeight=""SemiBold"" Margin=""0,0,0,6""/>
        <ListBox Name=""lbSetup"" Grid.Row=""5"" Background=""#1C1C2B"" Foreground=""#CDD6F4"" BorderBrush=""#2E3047"" Padding=""4"" FontSize=""12.5""/>
        <StackPanel Grid.Row=""6"" Orientation=""Horizontal"" Margin=""0,6,0,14"">
            <Button Name=""btnAddSetup"" Background=""#2A243D"" Foreground=""#CBA6F7"" BorderBrush=""#493B6B""/>
            <Button Name=""btnDelSetup""/>
        </StackPanel>
        <StackPanel Grid.Row=""7"" Orientation=""Horizontal"" HorizontalAlignment=""Right"">
            <Button Name=""btnSave"" Background=""#A6E3A1"" Foreground=""#11111B"" BorderBrush=""#A6E3A1""/>
            <Button Name=""btnCancel"" Margin=""0""/>
        </StackPanel>
    </Grid>
</Window>";
            Window dlg = (Window)XamlReader.Parse(xaml);
            dlg.Owner = _win;
            ApplyWindowIconAndDarkChrome(dlg, false);
            dlg.Title = _T["DlgPathsTitle"];
            ((TextBlock)dlg.FindName("lblDesc")).Text = _T["DlgPathsDesc"];
            ((TextBlock)dlg.FindName("lblInst")).Text = _T["DlgPathsInstallLbl"];
            ((TextBlock)dlg.FindName("lblSetup")).Text = _T["DlgPathsInstallerLbl"];
            ((Button)dlg.FindName("btnAddInst")).Content = _T["DlgAddFolder"];
            ((Button)dlg.FindName("btnDelInst")).Content = _T["DlgRemoveSel"];
            ((Button)dlg.FindName("btnAddSetup")).Content = _T["DlgAddFolder"];
            ((Button)dlg.FindName("btnDelSetup")).Content = _T["DlgRemoveSel"];
            ((Button)dlg.FindName("btnSave")).Content = _T["DlgSaveClose"];
            ((Button)dlg.FindName("btnCancel")).Content = _T["DlgCancel"];

            ListBox lbInst = (ListBox)dlg.FindName("lbInst");
            ListBox lbSetup = (ListBox)dlg.FindName("lbSetup");

            Action refresh = delegate {
                lbInst.ItemsSource = instList.Select(p => p + "   " + (Directory.Exists(p) ? _T["PathOnline"] : _T["PathOtherPc"])).ToList();
                lbSetup.ItemsSource = setupList.Select(p => p + "   " + (Directory.Exists(p) ? _T["PathOnline"] : _T["PathOtherPc"])).ToList();
            };
            refresh();

            ((Button)dlg.FindName("btnAddInst")).Click += delegate {
                string picked = BrowseFolder();
                if (!string.IsNullOrEmpty(picked) && !instList.Contains(picked, StringComparer.OrdinalIgnoreCase)) { instList.Add(picked); refresh(); }
            };
            ((Button)dlg.FindName("btnDelInst")).Click += delegate {
                if (lbInst.SelectedIndex >= 0 && lbInst.SelectedIndex < instList.Count) { instList.RemoveAt(lbInst.SelectedIndex); refresh(); }
            };
            ((Button)dlg.FindName("btnAddSetup")).Click += delegate {
                string picked = BrowseFolder();
                if (!string.IsNullOrEmpty(picked) && !setupList.Contains(picked, StringComparer.OrdinalIgnoreCase)) { setupList.Add(picked); refresh(); }
            };
            ((Button)dlg.FindName("btnDelSetup")).Click += delegate {
                if (lbSetup.SelectedIndex >= 0 && lbSetup.SelectedIndex < setupList.Count) { setupList.RemoveAt(lbSetup.SelectedIndex); refresh(); }
            };
            ((Button)dlg.FindName("btnCancel")).Click += delegate { dlg.DialogResult = false; dlg.Close(); };
            ((Button)dlg.FindName("btnSave")).Click += delegate {
                _cfg.installPaths = instList;
                _cfg.installerPaths = setupList;
                TrySaveConfig();
                dlg.DialogResult = true;
                dlg.Close();
            };

            return dlg.ShowDialog() == true;
        }

        private bool ShowAddAppDialog()
        {
            string xaml = @"
<Window xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
        xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
        Title=""Add"" Height=""310"" Width=""530""
        WindowStartupLocation=""CenterOwner"" ResizeMode=""NoResize""
        Background=""#161622"" Foreground=""#CDD6F4"" FontFamily=""Segoe UI"">
    <Window.Resources>" + WpfUi.SharedStyles + @"</Window.Resources>
    <Grid Margin=""18"">
        <Grid.RowDefinitions>
            <RowDefinition Height=""Auto""/>
            <RowDefinition Height=""Auto""/>
            <RowDefinition Height=""Auto""/>
            <RowDefinition Height=""Auto""/>
            <RowDefinition Height=""*""/>
            <RowDefinition Height=""Auto""/>
        </Grid.RowDefinitions>
        <Grid.ColumnDefinitions>
            <ColumnDefinition Width=""155""/>
            <ColumnDefinition Width=""*""/>
            <ColumnDefinition Width=""Auto""/>
        </Grid.ColumnDefinitions>
        <TextBlock Name=""l1"" Grid.Row=""0"" Grid.Column=""0"" VerticalAlignment=""Center"" Margin=""0,0,0,10""/>
        <TextBox Name=""tbName"" Grid.Row=""0"" Grid.Column=""1"" Grid.ColumnSpan=""2"" Margin=""0,0,0,10""/>
        <TextBlock Name=""l2"" Grid.Row=""1"" Grid.Column=""0"" VerticalAlignment=""Center"" Margin=""0,0,0,10""/>
        <TextBox Name=""tbSite"" Grid.Row=""1"" Grid.Column=""1"" Grid.ColumnSpan=""2"" Margin=""0,0,0,10""/>
        <TextBlock Name=""l3"" Grid.Row=""2"" Grid.Column=""0"" VerticalAlignment=""Center"" Margin=""0,0,0,10""/>
        <TextBox Name=""tbG"" Grid.Row=""2"" Grid.Column=""1"" Margin=""0,0,8,10""/>
        <Button Name=""btnBrowseG"" Grid.Row=""2"" Grid.Column=""2"" Margin=""0,0,0,10""/>
        <TextBlock Name=""l4"" Grid.Row=""3"" Grid.Column=""0"" VerticalAlignment=""Center"" Margin=""0,0,0,10""/>
        <TextBox Name=""tbI"" Grid.Row=""3"" Grid.Column=""1"" Margin=""0,0,8,10""/>
        <Button Name=""btnBrowseI"" Grid.Row=""3"" Grid.Column=""2"" Margin=""0,0,0,10""/>
        <StackPanel Grid.Row=""5"" Grid.ColumnSpan=""3"" Orientation=""Horizontal"" HorizontalAlignment=""Right"">
            <Button Name=""btnOk"" Width=""95"" Background=""#A6E3A1"" Foreground=""#11111B"" BorderBrush=""#A6E3A1""/>
            <Button Name=""btnCancel"" Width=""95"" Margin=""0""/>
        </StackPanel>
    </Grid>
</Window>";
            Window dlg = (Window)XamlReader.Parse(xaml);
            dlg.Owner = _win;
            ApplyWindowIconAndDarkChrome(dlg, false);
            dlg.Title = _T["DlgAddTitle"];
            ((TextBlock)dlg.FindName("l1")).Text = _T["DlgAppName"];
            ((TextBlock)dlg.FindName("l2")).Text = _T["DlgSiteName"];
            ((TextBlock)dlg.FindName("l3")).Text = _T["DlgInstallDir"];
            ((TextBlock)dlg.FindName("l4")).Text = _T["DlgInstallerDir"];
            ((Button)dlg.FindName("btnBrowseG")).Content = _T["DlgBrowse"];
            ((Button)dlg.FindName("btnBrowseI")).Content = _T["DlgBrowse"];
            ((Button)dlg.FindName("btnOk")).Content = _T["DlgSave"];
            ((Button)dlg.FindName("btnCancel")).Content = _T["DlgCancel"];

            TextBox tbName = (TextBox)dlg.FindName("tbName");
            TextBox tbSite = (TextBox)dlg.FindName("tbSite");
            TextBox tbG = (TextBox)dlg.FindName("tbG");
            TextBox tbI = (TextBox)dlg.FindName("tbI");

            ((Button)dlg.FindName("btnBrowseG")).Click += delegate { string p = BrowseFolder(); if (!string.IsNullOrEmpty(p)) tbG.Text = p; };
            ((Button)dlg.FindName("btnBrowseI")).Click += delegate { string p = BrowseFolder(); if (!string.IsNullOrEmpty(p)) tbI.Text = p; };
            ((Button)dlg.FindName("btnCancel")).Click += delegate { dlg.DialogResult = false; dlg.Close(); };
            ((Button)dlg.FindName("btnOk")).Click += delegate {
                if (string.IsNullOrWhiteSpace(tbName.Text)) return;
                string n = tbName.Text.Trim();
                _cfg.customApps.RemoveAll(c => string.Equals(c.name, n, StringComparison.OrdinalIgnoreCase));
                _cfg.customApps.Add(new CustomApp { name = n, siteQuery = tbSite.Text.Trim(), gPath = tbG.Text.Trim(), iPath = tbI.Text.Trim() });
                TrySaveConfig();
                dlg.DialogResult = true;
                dlg.Close();
            };
            return dlg.ShowDialog() == true;
        }

        private bool ShowSetVerDialog(string gameName, string manualKey, string currentVal)
        {
            string xaml = @"
<Window xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
        xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
        Title=""Version"" Height=""185"" Width=""400""
        WindowStartupLocation=""CenterOwner"" ResizeMode=""NoResize""
        Background=""#161622"" Foreground=""#CDD6F4"" FontFamily=""Segoe UI"">
    <Window.Resources>" + WpfUi.SharedStyles + @"</Window.Resources>
    <Grid Margin=""16"">
        <Grid.RowDefinitions>
            <RowDefinition Height=""Auto""/>
            <RowDefinition Height=""Auto""/>
            <RowDefinition Height=""Auto""/>
        </Grid.RowDefinitions>
        <TextBlock Name=""lblVer"" Grid.Row=""0"" Margin=""0,0,0,8"" Foreground=""#BAC2DE""/>
        <TextBox Name=""tbVer"" Grid.Row=""1"" Margin=""0,0,0,14""/>
        <StackPanel Grid.Row=""2"" Orientation=""Horizontal"" HorizontalAlignment=""Right"">
            <Button Name=""btnSaveVer"" Width=""90"" Background=""#A6E3A1"" Foreground=""#11111B"" BorderBrush=""#A6E3A1""/>
            <Button Name=""btnCancelVer"" Width=""90"" Margin=""0""/>
        </StackPanel>
    </Grid>
</Window>";
            Window dlg = (Window)XamlReader.Parse(xaml);
            dlg.Owner = _win;
            ApplyWindowIconAndDarkChrome(dlg, false);
            dlg.Title = _T["DlgSetVerTitle"] + " - " + gameName;
            ((TextBlock)dlg.FindName("lblVer")).Text = _T["DlgSetVerPrompt"];
            ((Button)dlg.FindName("btnSaveVer")).Content = _T["DlgSave"];
            ((Button)dlg.FindName("btnCancelVer")).Content = _T["DlgCancel"];
            TextBox tb = (TextBox)dlg.FindName("tbVer");
            tb.Text = currentVal ?? "";

            ((Button)dlg.FindName("btnCancelVer")).Click += delegate { dlg.DialogResult = false; dlg.Close(); };
            ((Button)dlg.FindName("btnSaveVer")).Click += delegate {
                string pc = AppConfig.PcName();
                Dictionary<string, string> map;
                if (!_cfg.manualVersionsByPc.TryGetValue(pc, out map))
                {
                    map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    _cfg.manualVersionsByPc[pc] = map;
                }
                string v = tb.Text.Trim();
                if (v.Length == 0) map.Remove(manualKey);
                else map[manualKey] = v;
                TrySaveConfig();
                dlg.DialogResult = true;
                dlg.Close();
            };
            return dlg.ShowDialog() == true;
        }

        private bool ShowMatchDialog()
        {
            GameRow sel = dgGames.SelectedItem as GameRow;
            if (sel == null || _catalog.Count == 0) return false;

            var byTitle = new Dictionary<string, CatalogEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (CatalogEntry ce in _catalog)
            {
                CatalogEntry cur;
                if (!byTitle.TryGetValue(ce.Title, out cur) || VersionEngine.Compare(ce.Version, cur.Version) > 0)
                    byTitle[ce.Title] = ce;
            }
            var unique = byTitle.Values.OrderBy(e => e.Title, StringComparer.OrdinalIgnoreCase)
                .Select(e => {
                    string tag = (!string.IsNullOrEmpty(e.Version) && e.IsHypervisor) ? (" [" + e.Version + " Hypervisor]")
                        : (!string.IsNullOrEmpty(e.Version) ? (" [" + e.Version + "]") : (e.IsHypervisor ? " [Hypervisor]" : ""));
                    return new KeyValuePair<string, string>(e.Title, e.Title + tag);
                }).ToList();

            string xaml = @"
<Window xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
        xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
        Title=""Match"" Height=""470"" Width=""580""
        WindowStartupLocation=""CenterOwner"" Background=""#161622"" Foreground=""#CDD6F4"" FontFamily=""Segoe UI"">
    <Window.Resources>" + WpfUi.SharedStyles + @"</Window.Resources>
    <Grid Margin=""16"">
        <Grid.RowDefinitions>
            <RowDefinition Height=""Auto""/>
            <RowDefinition Height=""*""/>
            <RowDefinition Height=""Auto""/>
        </Grid.RowDefinitions>
        <DockPanel Grid.Row=""0"" Margin=""0,0,0,10"">
            <TextBlock Name=""lblSearch"" VerticalAlignment=""Center"" Margin=""0,0,10,0"" Foreground=""#BAC2DE""/>
            <TextBox Name=""tbFilter""/>
        </DockPanel>
        <ListBox Name=""lbMatches"" Grid.Row=""1"" DisplayMemberPath=""Value""
                 Background=""#1C1C2B"" Foreground=""#CDD6F4"" BorderBrush=""#2E3047"" FontSize=""13"" Padding=""4""/>
        <StackPanel Grid.Row=""2"" Orientation=""Horizontal"" HorizontalAlignment=""Right"" Margin=""0,12,0,0"">
            <Button Name=""btnConfirm"" Background=""#A6E3A1"" Foreground=""#11111B"" BorderBrush=""#A6E3A1""/>
            <Button Name=""btnCancel"" Margin=""0""/>
        </StackPanel>
    </Grid>
</Window>";
            Window dlg = (Window)XamlReader.Parse(xaml);
            dlg.Owner = _win;
            ApplyWindowIconAndDarkChrome(dlg, false);
            dlg.Title = _T["DlgMatchTitle"] + " - " + sel.BaseName;
            ((TextBlock)dlg.FindName("lblSearch")).Text = _T["DlgMatchSearch"];
            ((Button)dlg.FindName("btnConfirm")).Content = _T["DlgMatchConfirm"];
            ((Button)dlg.FindName("btnCancel")).Content = _T["DlgCancel"];

            TextBox tbFilter = (TextBox)dlg.FindName("tbFilter");
            ListBox lb = (ListBox)dlg.FindName("lbMatches");

            Action update = delegate {
                string q = tbFilter.Text.Trim().ToLowerInvariant();
                if (string.IsNullOrEmpty(q))
                {
                    lb.ItemsSource = unique.Take(80).ToList();
                }
                else
                {
                    lb.ItemsSource = unique
                        .Where(kv => kv.Key.ToLowerInvariant().Contains(q))
                        .OrderBy(kv => {
                            string k = kv.Key.ToLowerInvariant();
                            if (k.StartsWith(q, StringComparison.Ordinal)) return 0;
                            if (k.IndexOf(" " + q, StringComparison.Ordinal) >= 0) return 1;
                            return 2;
                        })
                        .ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                        .Take(80)
                        .ToList();
                }
            };
            tbFilter.TextChanged += delegate { update(); };
            string[] nameWords = sel.BaseName.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string initQuery = nameWords.Length > 0 ? nameWords[0] : "";
            if (nameWords.Length > 1 && (string.Equals(initQuery, "the", StringComparison.OrdinalIgnoreCase)
                || string.Equals(initQuery, "a", StringComparison.OrdinalIgnoreCase)
                || string.Equals(initQuery, "an", StringComparison.OrdinalIgnoreCase)))
                initQuery = nameWords[1];
            tbFilter.Text = initQuery;
            update();

            ((Button)dlg.FindName("btnCancel")).Click += delegate { dlg.DialogResult = false; dlg.Close(); };
            ((Button)dlg.FindName("btnConfirm")).Click += delegate {
                if (lb.SelectedItem == null) return;
                string pickedTitle = ((KeyValuePair<string, string>)lb.SelectedItem).Key;
                if (sel.IsCustom)
                {
                    foreach (CustomApp ca in _cfg.customApps)
                        if (string.Equals((ca.name ?? "").Trim(), sel.BaseName, StringComparison.OrdinalIgnoreCase))
                            ca.siteQuery = pickedTitle;
                }
                else
                {
                    foreach (InstallCopyView c in sel.Copies)
                        if (!string.IsNullOrEmpty(c.RawFolder))
                            _cfg.aliases[VersionEngine.CleanLocalTitle(c.RawFolder)] = pickedTitle;
                    if (!string.IsNullOrEmpty(sel.RawFolderI))
                    {
                        string rawI = (!string.IsNullOrEmpty(sel.IPath) && File.Exists(sel.IPath))
                            ? VersionEngine.StripArchiveExt(sel.RawFolderI)
                            : sel.RawFolderI;
                        _cfg.aliases[VersionEngine.CleanLocalTitle(rawI)] = pickedTitle;
                    }
                }
                TrySaveConfig();
                dlg.DialogResult = true;
                dlg.Close();
            };
            return dlg.ShowDialog() == true;
        }

        private bool ShowHiddenDialog()
        {
            string xaml = @"
<Window xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
        xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
        Title=""Hidden"" Height=""390"" Width=""430""
        WindowStartupLocation=""CenterOwner"" Background=""#161622"" Foreground=""#CDD6F4"" FontFamily=""Segoe UI"">
    <Window.Resources>" + WpfUi.SharedStyles + @"</Window.Resources>
    <Grid Margin=""16"">
        <Grid.RowDefinitions>
            <RowDefinition Height=""Auto""/>
            <RowDefinition Height=""*""/>
            <RowDefinition Height=""Auto""/>
        </Grid.RowDefinitions>
        <TextBlock Name=""lblPrompt"" Grid.Row=""0"" Margin=""0,0,0,10"" Foreground=""#BAC2DE""/>
        <ListBox Name=""lbHidden"" Grid.Row=""1"" Background=""#1C1C2B"" Foreground=""#CDD6F4"" BorderBrush=""#2E3047"" FontSize=""13"" Padding=""4""/>
        <StackPanel Grid.Row=""2"" Orientation=""Horizontal"" HorizontalAlignment=""Right"" Margin=""0,12,0,0"">
            <Button Name=""btnRestore"" Background=""#A6E3A1"" Foreground=""#11111B"" BorderBrush=""#A6E3A1""/>
            <Button Name=""btnClose"" Margin=""0""/>
        </StackPanel>
    </Grid>
</Window>";
            Window dlg = (Window)XamlReader.Parse(xaml);
            dlg.Owner = _win;
            ApplyWindowIconAndDarkChrome(dlg, false);
            dlg.Title = _T["DlgHiddenTitle"];
            ((TextBlock)dlg.FindName("lblPrompt")).Text = _T["DlgHiddenPrompt"];
            ((Button)dlg.FindName("btnRestore")).Content = _T["DlgRestore"];
            ((Button)dlg.FindName("btnClose")).Content = _T["DlgClose"];

            ListBox lb = (ListBox)dlg.FindName("lbHidden");
            HashSet<string> sysDefaults = new HashSet<string>(AppConfig.DefaultIgnoreFolders(), StringComparer.OrdinalIgnoreCase);
            lb.ItemsSource = _cfg.ignoreFolders
                .Where(f => !sysDefaults.Contains(f))
                .OrderBy(f => f).ToList();

            ((Button)dlg.FindName("btnClose")).Click += delegate { dlg.Close(); };
            ((Button)dlg.FindName("btnRestore")).Click += delegate {
                string picked = lb.SelectedItem as string;
                if (string.IsNullOrEmpty(picked)) return;
                _cfg.ignoreFolders.RemoveAll(f => string.Equals(f, picked, StringComparison.OrdinalIgnoreCase));
                TrySaveConfig();
                dlg.DialogResult = true;
                dlg.Close();
            };
            return dlg.ShowDialog() == true;
        }

        private void RemoveOrHideSelected()
        {
            GameRow sel = dgGames.SelectedItem as GameRow;
            if (sel == null) return;
            string msg = string.Format(sel.IsCustom ? _T["MsgConfirmRemove"] : _T["MsgConfirmHide"], sel.BaseName);
            if (MessageBox.Show(msg, _T["BtnRemove"], MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            if (sel.IsCustom)
            {
                _cfg.customApps.RemoveAll(c => string.Equals((c.name ?? "").Trim(), sel.BaseName, StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                foreach (InstallCopyView c in sel.Copies)
                    if (!string.IsNullOrEmpty(c.RawFolder) && !_cfg.ignoreFolders.Contains(c.RawFolder, StringComparer.OrdinalIgnoreCase))
                        _cfg.ignoreFolders.Add(c.RawFolder);
                if (!string.IsNullOrEmpty(sel.RawFolderI) && !_cfg.ignoreFolders.Contains(sel.RawFolderI, StringComparer.OrdinalIgnoreCase))
                    _cfg.ignoreFolders.Add(sel.RawFolderI);
            }
            TrySaveConfig();
            ReloadCacheAndRefreshOnline();
        }

        private void SyncSelectedRegistry()
        {
            GameRow sel = dgGames.SelectedItem as GameRow;
            if (sel == null || !sel.HasRegMismatch) return;
            List<InstallCopyView> mis = sel.Copies.Where(c => c.IsRegMismatch).ToList();
            if (mis.Count == 0) return;
            string msg = string.Format(_T["MsgConfirmReg"], sel.BaseName, mis[0].Reg.DisplayVersion, mis[0].Version);
            if (MessageBox.Show(msg, _T["BtnUpdateReg"], MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;
            try
            {
                Scanner.UpdateRegistryBatch(mis);
                MessageBox.Show(_T["MsgRegDone"], "OK", MessageBoxButton.OK, MessageBoxImage.Information);
                ReloadCacheAndRefreshOnline();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, _T["MsgError"], MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void SyncAllRegistries()
        {
            List<InstallCopyView> outList = _allRows.SelectMany(r => r.Copies).Where(c => c.IsRegMismatch).ToList();
            if (outList.Count == 0) return;
            string details = string.Join("\n", outList.Select(c => "- " + c.GameName + ": " + c.Reg.DisplayVersion + " -> " + c.Version));
            string msg = string.Format(_T["MsgConfirmRegAll"], outList.Count, details);
            if (MessageBox.Show(msg, _T["BtnSyncAllReg"], MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;
            try
            {
                Scanner.UpdateRegistryBatch(outList);
                MessageBox.Show(_T["MsgRegDone"], "OK", MessageBoxButton.OK, MessageBoxImage.Information);
                ReloadCacheAndRefreshOnline();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, _T["MsgError"], MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ExportCsv()
        {
            string outCsv = Path.Combine(_appDir, "report_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv");
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(_T["CsvHeader"]);
            foreach (GameRow r in _allRows)
            {
                string instPaths = string.Join(" | ", r.Copies.Select(c => c.CopyPath));
                sb.AppendLine(string.Join(",", new string[] {
                    CsvEsc(r.BaseName), CsvEsc(r.InstallataG), CsvEsc(r.Registro), CsvEsc(r.InstallerI),
                    CsvEsc(r.Online), CsvEsc(r.Stato), CsvEsc(instPaths), CsvEsc(r.IPath), CsvEsc(r.Url)
                }));
            }
            try
            {
                File.WriteAllText(outCsv, sb.ToString(), new UTF8Encoding(false));
                MessageBox.Show(string.Format(_T["MsgExportDone"], outCsv), "OK", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, _T["MsgError"], MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static string CsvEsc(string s)
        {
            if (s == null) return "";
            if (s.IndexOfAny(new char[] { ',', '"', '\r', '\n' }) >= 0)
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        private static string BrowseFolder()
        {
            using (var fbd = new System.Windows.Forms.FolderBrowserDialog())
            {
                if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    return fbd.SelectedPath;
            }
            return null;
        }
    }
}
