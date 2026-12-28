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
    public static class I18n
    {
        public static string ResolveLang(string configured)
        {
            if (string.Equals(configured, "it", StringComparison.OrdinalIgnoreCase)) return "it";
            if (string.Equals(configured, "en", StringComparison.OrdinalIgnoreCase)) return "en";
            try
            {
                if (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("it", StringComparison.OrdinalIgnoreCase))
                    return "it";
            }
            catch { }
            return "en";
        }

        public static Dictionary<string, string> Get(string lang)
        {
            if (lang == "it")
            {
                return new Dictionary<string, string> {
                    { "LangToggle", "IT / en" },
                    { "Scanning", "Scansione in corso su percorsi locali, Registro ed elamigos.site..." },
                    { "NoPaths", "Nessun percorso configurato: clicca 'Percorsi' per aggiungere le tue cartelle." },
                    { "BtnPaths", "Percorsi" },
                    { "BtnAdd", "+ Aggiungi" },
                    { "BtnHidden", "Nascoste" },
                    { "BtnSyncAllReg", "Allinea Registri" },
                    { "BtnRefresh", "Ricontrolla (F5)" },
                    { "BtnExport", "Esporta CSV" },
                    { "PillAll", "Tutti" },
                    { "PillDownload", "Da scaricare" },
                    { "PillReady", "Pronti" },
                    { "PillVerify", "Da verificare" },
                    { "PillOk", "Aggiornate" },
                    { "SearchTip", "Filtra per nome gioco (Ctrl+F, Esc per pulire)" },
                    { "ColGame", "Gioco" },
                    { "ColInstalled", "Installata" },
                    { "ColRegistry", "Registro" },
                    { "ColInstaller", "Installer" },
                    { "ColOnline", "Online (ElAmigos)" },
                    { "ColStatus", "Stato" },
                    { "BtnDetails", "Dettagli" },
                    { "BtnOpenSite", "Pagina sito" },
                    { "BtnOpenInstall", "Apri install." },
                    { "BtnOpenInstaller", "Apri installer" },
                    { "BtnMatch", "Abbina al sito" },
                    { "BtnSetVer", "Versione loc." },
                    { "BtnUpdateReg", "Aggiorna Reg." },
                    { "BtnRemove", "Nascondi" },
                    { "SelectHint", "Seleziona una riga o usa il tasto destro" },
                    { "MiDetails", "Dettagli release (Doppio click)" },
                    { "MiOpenSite", "Apri pagina su ElAmigos" },
                    { "MiOpenInstall", "Apri cartella installazione" },
                    { "MiOpenInstaller", "Apri cartella installer" },
                    { "MiMatch", "Abbina manualmente al sito..." },
                    { "MiSetVer", "Imposta versione locale..." },
                    { "MiUpdateReg", "Allinea chiave di Registro" },
                    { "MiRemove", "Rimuovi / Nascondi dalla lista" },
                    { "LastCheck", "Ultimo controllo" },
                    { "CatalogTitles", "titoli su ElAmigos" },
                    { "Cached304", "cache 304" },
                    { "WarnNoInstall", "Nessun percorso installazioni attivo su questo PC" },
                    { "WarnNoInstaller", "Nessun percorso installer attivo su questo PC" },
                    { "DlgPathsTitle", "Gestione Percorsi (Multi-PC)" },
                    { "DlgPathsDesc", "Aggiungi una o più cartelle di app installate e di installer. I percorsi di altri PC vengono saltati automaticamente." },
                    { "DlgPathsInstallLbl", "Cartelle app installate:" },
                    { "DlgPathsInstallerLbl", "Cartelle installer / update:" },
                    { "DlgAddFolder", "+ Aggiungi cartella..." },
                    { "DlgRemoveSel", "Rimuovi selezionata" },
                    { "DlgSaveClose", "Salva e chiudi" },
                    { "DlgCancel", "Annulla" },
                    { "DlgClose", "Chiudi" },
                    { "DlgSave", "Salva" },
                    { "DlgOpenWeb", "Apri nel browser" },
                    { "DlgAddTitle", "Aggiungi App manualmente" },
                    { "DlgAppName", "Nome App:" },
                    { "DlgSiteName", "Nome su ElAmigos:" },
                    { "DlgInstallDir", "Cartella install. (opz.):" },
                    { "DlgInstallerDir", "Cartella installer (opz.):" },
                    { "DlgBrowse", "Sfoglia..." },
                    { "DlgSetVerTitle", "Versione locale" },
                    { "DlgSetVerPrompt", "Versione installata su questo PC (vuoto per rimuovere):" },
                    { "DlgHiddenTitle", "Cartelle nascoste" },
                    { "DlgHiddenPrompt", "Seleziona una cartella da ripristinare:" },
                    { "DlgRestore", "Ripristina" },
                    { "DlgMatchTitle", "Abbina su ElAmigos" },
                    { "DlgMatchSearch", "Cerca nel catalogo:" },
                    { "DlgMatchConfirm", "Abbina e salva" },
                    { "LoadingDetails", "Caricamento dettagli in corso..." },
                    { "CopiesHeader", "Copie installate su questo PC:" },
                    { "PathOnline", "[Attivo]" },
                    { "PathOtherPc", "[Altro PC / Offline]" },
                    { "MsgConfirmHide", "Nascondere '{0}' dalla lista? Potrai ripristinarla da 'Nascoste'." },
                    { "MsgConfirmRemove", "Rimuovere '{0}' dalle app personalizzate?" },
                    { "MsgConfirmReg", "Aggiornare la chiave di registro di '{0}' da '{1}' a '{2}'?" },
                    { "MsgConfirmRegAll", "Allineare {0} chiavi di registro con la versione locale?\n\n{1}" },
                    { "MsgRegDone", "Registro aggiornato." },
                    { "MsgExportDone", "Report esportato in:\n{0}" },
                    { "MsgError", "Errore" },
                    { "MsgWarning", "Avviso" },
                    { "WinMinimize", "Riduci a icona" },
                    { "WinMaximize", "Ingrandisci" },
                    { "WinRestore", "Ripristina" },
                    { "WinClose", "Chiudi" },
                    { "CsvHeader", "Gioco,Installata,Registro,Installer,Online,Stato,PercorsiInstallazione,PercorsoInstaller,Url" },
                    { "BadgeNew", "NUOVO" },
                    { "OnlineNewTip", "Aggiornato di recente: {0} -> {1}" },
                    { "OnlineNewTagTip", "Nuovo tag versione rilevato: {0}" },
                    { "SummaryNewUpdates", "nuovi update" },
                    { "BtnAppUpdate", "Aggiorna a v{0}" },
                    { "BtnAppUpdating", "Aggiornamento..." },
                    { "MsgConfirmAppUpdate", "È disponibile ElAmigosChecker v{0} (versione attuale: v{1}).\n\nScaricare e aggiornare automaticamente l'applicazione adesso?" },
                    { "MsgAppUpdateFail", "Aggiornamento automatico non riuscito:\n{0}\n\nAprire la pagina GitHub Releases nel browser?" }
                };
            }

            return new Dictionary<string, string> {
                { "LangToggle", "it / EN" },
                { "Scanning", "Scanning local paths, Registry, and elamigos.site..." },
                { "NoPaths", "No folders configured yet: click 'Paths' to add your install/installer folders." },
                { "BtnPaths", "Paths" },
                { "BtnAdd", "+ Add" },
                { "BtnHidden", "Hidden" },
                { "BtnSyncAllReg", "Sync Registry" },
                { "BtnRefresh", "Refresh (F5)" },
                { "BtnExport", "Export CSV" },
                { "PillAll", "All" },
                { "PillDownload", "Download" },
                { "PillReady", "Ready" },
                { "PillVerify", "Verify" },
                { "PillOk", "Up to date" },
                { "SearchTip", "Filter by game name (Ctrl+F, Esc to clear)" },
                { "ColGame", "Game" },
                { "ColInstalled", "Installed" },
                { "ColRegistry", "Registry" },
                { "ColInstaller", "Installer" },
                { "ColOnline", "Online (ElAmigos)" },
                { "ColStatus", "Status" },
                { "BtnDetails", "Details" },
                { "BtnOpenSite", "Web page" },
                { "BtnOpenInstall", "Open install" },
                { "BtnOpenInstaller", "Open installer" },
                { "BtnMatch", "Match site" },
                { "BtnSetVer", "Set version" },
                { "BtnUpdateReg", "Update Reg." },
                { "BtnRemove", "Hide" },
                { "SelectHint", "Select a row or right-click for actions" },
                { "MiDetails", "Release details (Double-click)" },
                { "MiOpenSite", "Open page on ElAmigos" },
                { "MiOpenInstall", "Open installation folder" },
                { "MiOpenInstaller", "Open installer folder" },
                { "MiMatch", "Match manually on site..." },
                { "MiSetVer", "Set local installed version..." },
                { "MiUpdateReg", "Sync Windows Registry key" },
                { "MiRemove", "Remove / Hide from list" },
                { "LastCheck", "Last check" },
                { "CatalogTitles", "titles on ElAmigos" },
                { "Cached304", "304 cached" },
                { "WarnNoInstall", "No configured install folder is available on this PC" },
                { "WarnNoInstaller", "No configured installer folder is available on this PC" },
                { "DlgPathsTitle", "Manage Folders (Multi-PC)" },
                { "DlgPathsDesc", "Add one or more folders for installed apps and installers. Paths from other PCs are skipped automatically." },
                { "DlgPathsInstallLbl", "Installed app folders:" },
                { "DlgPathsInstallerLbl", "Installer / update folders:" },
                { "DlgAddFolder", "+ Add folder..." },
                { "DlgRemoveSel", "Remove selected" },
                { "DlgSaveClose", "Save & Close" },
                { "DlgCancel", "Cancel" },
                { "DlgClose", "Close" },
                { "DlgSave", "Save" },
                { "DlgOpenWeb", "Open in browser" },
                { "DlgAddTitle", "Add App Manually" },
                { "DlgAppName", "App Name:" },
                { "DlgSiteName", "Name on ElAmigos:" },
                { "DlgInstallDir", "Install folder (opt.):" },
                { "DlgInstallerDir", "Installer folder (opt.):" },
                { "DlgBrowse", "Browse..." },
                { "DlgSetVerTitle", "Local version" },
                { "DlgSetVerPrompt", "Installed version on this PC (blank to clear):" },
                { "DlgHiddenTitle", "Hidden folders" },
                { "DlgHiddenPrompt", "Select a folder to restore:" },
                { "DlgRestore", "Restore" },
                { "DlgMatchTitle", "Match on ElAmigos" },
                { "DlgMatchSearch", "Search catalog:" },
                { "DlgMatchConfirm", "Match & Save" },
                { "LoadingDetails", "Loading release details..." },
                { "CopiesHeader", "Installed copies on this PC:" },
                { "PathOnline", "[Available]" },
                { "PathOtherPc", "[Other PC / Offline]" },
                { "MsgConfirmHide", "Hide '{0}' from the list? You can restore it anytime from 'Hidden'." },
                { "MsgConfirmRemove", "Remove '{0}' from custom apps?" },
                { "MsgConfirmReg", "Update Registry key for '{0}' from '{1}' to '{2}'?" },
                { "MsgConfirmRegAll", "Sync {0} Registry keys to match local versions?\n\n{1}" },
                { "MsgRegDone", "Registry updated." },
                { "MsgExportDone", "Report exported to:\n{0}" },
                { "MsgError", "Error" },
                { "MsgWarning", "Warning" },
                { "WinMinimize", "Minimize" },
                { "WinMaximize", "Maximize" },
                { "WinRestore", "Restore" },
                { "WinClose", "Close" },
                { "CsvHeader", "Game,Installed,Registry,Installer,Online,Status,InstallPaths,InstallerPath,Url" },
                { "BadgeNew", "NEW" },
                { "OnlineNewTip", "Recently updated: {0} -> {1}" },
                { "OnlineNewTagTip", "New version tag detected: {0}" },
                { "SummaryNewUpdates", "new updates" },
                { "BtnAppUpdate", "Update to v{0}" },
                { "BtnAppUpdating", "Updating..." },
                { "MsgConfirmAppUpdate", "ElAmigosChecker v{0} is available (current: v{1}).\n\nDownload and update the app automatically now?" },
                { "MsgAppUpdateFail", "Automatic update failed:\n{0}\n\nOpen the GitHub Releases page in your browser?" }
            };
        }

        public static string StatusLabel(StatusCode code, string lang)
        {
            bool it = (lang == "it");
            switch (code)
            {
                case StatusCode.Download: return it ? "Da scaricare" : "Update available";
                case StatusCode.DownloadInstallOnly: return it ? "Da scaricare (solo install.)" : "Update available (no installer)";
                case StatusCode.DownloadNotInstalled: return it ? "Da scaricare (non installata)" : "Update available (not installed)";
                case StatusCode.DownloadTracked: return it ? "Da scaricare (solo tracciata)" : "Update available (tracked)";
                case StatusCode.InstallReady: return it ? "Installa da installer" : "Ready to install";
                case StatusCode.ReadyNotInstalled: return it ? "Pronta (non installata)" : "Ready (not installed)";
                case StatusCode.FormatMismatch: return it ? "Formato diverso (verifica)" : "Format mismatch (verify)";
                case StatusCode.UnknownInstalled: return it ? "Versione locale sconosciuta" : "Unknown local version";
                case StatusCode.UpToDate: return it ? "Aggiornata" : "Up to date";
                case StatusCode.UpToDateInstallOnly: return it ? "Aggiornata (solo install.)" : "Up to date (no installer)";
                case StatusCode.UpToDateOldInst: return it ? "Aggiornata (installer vecchio)" : "Up to date (old installer)";
                case StatusCode.NoVersionTag: return it ? "Senza tag versione" : "No version tag";
                case StatusCode.OfflineLocal: return it ? "Offline (solo locale)" : "Offline (local only)";
                default: return it ? "Non su ElAmigos" : "Not on ElAmigos";
            }
        }
    }
}
