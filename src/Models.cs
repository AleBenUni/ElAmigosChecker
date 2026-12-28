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
    public enum StatusCode
    {
        Download,
        DownloadInstallOnly,
        DownloadNotInstalled,
        DownloadTracked,
        InstallReady,
        ReadyNotInstalled,
        FormatMismatch,
        UnknownInstalled,
        UpToDate,
        UpToDateInstallOnly,
        UpToDateOldInst,
        NoVersionTag,
        NotOnSite,
        OfflineLocal
    }

    public enum CatalogSource
    {
        Online,
        NotModified304,
        Cache,
        Offline
    }

    public class CustomApp
    {
        public string name;
        public string siteQuery;
        public string gPath;
        public string iPath;

        public CustomApp()
        {
            name = "";
            siteQuery = "";
            gPath = "";
            iPath = "";
        }
    }


    public class CatalogEntry
    {
        public string Title;
        public string RawTitle;
        public string Key;
        public string ExactKey;
        public string SlugKey;
        public string Version;
        public bool IsHypervisor;
        public string Url;
    }

    public class DetailCacheEntry
    {
        public string RawTitle;
        public List<string> Versions;
    }

    public class RecentUpdateEntry
    {
        public string PrevVersion;
        public string NewVersion;
        public string DetectedAtUtc;
    }

    public class CatalogFetchResult
    {
        public List<CatalogEntry> Items;
        public CatalogSource Source;
        public string Warning;
        public Dictionary<string, DetailCacheEntry> DetailCache;
        public Dictionary<string, RecentUpdateEntry> RecentUpdates;
        public string SavedAt;
        public string Etag;
        public string LastModified;
    }


    public class RegistryEntryInfo
    {
        public bool IsHkcu;
        public bool IsWow6432;
        public string SubKey;
        public string DisplayName;
        public string DisplayVersion;

        public string PsPath()
        {
            return (IsHkcu ? "HKCU:\\" : "HKLM:\\") + SubKey;
        }
    }

    public class InstallCopyView
    {
        public string GameName { get; set; }
        public string CopyPath { get; set; }
        public string ManualKey { get; set; }
        public string RawFolder { get; set; }
        public string Version { get; set; }
        public string VersionDisplay { get; set; }
        public string RegDisplay { get; set; }
        public string RegFg { get; set; }
        public Visibility RegBtnVis { get; set; }
        public RegistryEntryInfo Reg { get; set; }

        public bool IsRegMismatch
        {
            get { return Reg != null && !string.IsNullOrEmpty(Version) && !string.IsNullOrEmpty(Reg.DisplayVersion) && Version != Reg.DisplayVersion; }
        }
    }

    public class GameRow : INotifyPropertyChanged
    {
        public string Key { get; set; }
        public string BaseName { get; set; }
        public string Gioco { get; set; }
        public string InstallataG { get; set; }
        public string Registro { get; set; }
        public string InstallerI { get; set; }
        public string Online { get; set; }
        public StatusCode Code { get; set; }

        private string _stato;
        public string Stato
        {
            get { return _stato; }
            set { _stato = value; OnPropertyChanged("Stato"); }
        }

        public string BadgeBg { get; set; }
        public string BadgeFg { get; set; }
        public string RegFg { get; set; }
        public string OnlineFg { get; set; }
        public bool IsNewRelease { get; set; }
        public string PrevOnlineVer { get; set; }
        public Visibility NewBadgeVis { get; set; }

        private string _newBadgeText;
        public string NewBadgeText
        {
            get { return _newBadgeText; }
            set { _newBadgeText = value; OnPropertyChanged("NewBadgeText"); }
        }

        private string _onlineTooltip;
        public string OnlineTooltip
        {
            get { return _onlineTooltip; }
            set { _onlineTooltip = value; OnPropertyChanged("OnlineTooltip"); }
        }

        public List<InstallCopyView> Copies { get; set; }
        public string IPath { get; set; }
        public int ICount { get; set; }
        public string RawFolderI { get; set; }
        public string Url { get; set; }
        public bool IsCustom { get; set; }
        public int Priority { get; set; }
        public bool HasRegMismatch { get; set; }

        public event PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged(string prop)
        {
            var h = PropertyChanged;
            if (h != null) h(this, new PropertyChangedEventArgs(prop));
        }
    }

    public class ScanOutput
    {
        public List<GameRow> Rows;
        public List<CatalogEntry> Catalog;
        public CatalogSource Source;
        public List<string> Warnings;
        public bool NoPaths;
    }
}
