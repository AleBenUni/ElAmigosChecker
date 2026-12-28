using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ElAmigosChecker
{
    public class AppUpdateInfo
    {
        public string TagName;
        public string Version;
        public string DownloadUrl;
        public string ReleaseUrl;
        public string Notes;
    }

    public static class AppUpdater
    {
        public const string LatestReleaseApiUrl = "https://api.github.com/repos/AleBenUni/ElAmigosChecker/releases/latest";
        private static readonly Regex RxSha256 = new Regex(
            @"SHA-?256\s*(?:\(\s*`?ElAmigosChecker\.exe`?\s*\))?\s*\*{0,2}\s*[:=]\s*\*{0,2}\s*`?([0-9a-fA-F]{64})`?(?![0-9a-fA-F])",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static string ExtractExpectedSha256(string notes)
        {
            if (string.IsNullOrWhiteSpace(notes)) return "";
            Match m = RxSha256.Match(notes);
            return m.Success ? m.Groups[1].Value.ToLowerInvariant() : "";
        }

        public static string ComputeFileSha256(string filePath)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream fs = File.OpenRead(filePath))
            {
                byte[] hash = sha.ComputeHash(fs);
                return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            }
        }

        public static void VerifyFileSha256(string filePath, string expectedSha256)
        {
            if (string.IsNullOrWhiteSpace(expectedSha256)) return;
            string expected = expectedSha256.Trim().ToLowerInvariant();
            string actual = ComputeFileSha256(filePath);
            if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("SHA-256 mismatch for downloaded update (expected " + expected + ", got " + actual + ").");
        }

        public static Version CurrentVersion()
        {
            try
            {
                Version v = Assembly.GetExecutingAssembly().GetName().Version;
                if (v != null) return v;
            }
            catch { }
            return new Version(1, 0, 0, 0);
        }

        public static string FormatVersion(Version v)
        {
            if (v == null) return "1.0.0";
            int b = v.Build >= 0 ? v.Build : 0;
            return v.Major + "." + v.Minor + "." + b;
        }

        public static bool IsNewerVersion(string remoteTag, Version current)
        {
            if (string.IsNullOrWhiteSpace(remoteTag)) return false;
            string clean = remoteTag.Trim();
            if (clean.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                clean = clean.Substring(1);
            int dash = clean.IndexOf('-');
            if (dash >= 0) clean = clean.Substring(0, dash);

            Version rv;
            if (!Version.TryParse(clean, out rv)) return false;
            Version cv = current ?? new Version(0, 0, 0, 0);

            int rMaj = rv.Major, cMaj = cv.Major;
            int rMin = Math.Max(0, rv.Minor), cMin = Math.Max(0, cv.Minor);
            int rBld = Math.Max(0, rv.Build), cBld = Math.Max(0, cv.Build);
            int rRev = Math.Max(0, rv.Revision), cRev = Math.Max(0, cv.Revision);

            if (rMaj != cMaj) return rMaj > cMaj;
            if (rMin != cMin) return rMin > cMin;
            if (rBld != cBld) return rBld > cBld;
            return rRev > cRev;
        }

        public static bool IsAllowedDownloadUrl(string url)
        {
            Uri u;
            if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out u))
                return false;
            if (!string.Equals(u.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                return false;
            string host = (u.Host ?? "").ToLowerInvariant();
            return host == "github.com"
                || host == "objects.githubusercontent.com"
                || host.EndsWith(".githubusercontent.com");
        }

        public static AppUpdateInfo ParseLatestReleaseJson(string json, Version current)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                JavaScriptSerializer jss = new JavaScriptSerializer();
                jss.MaxJsonLength = int.MaxValue;
                var root = jss.DeserializeObject(json) as Dictionary<string, object>;
                if (root == null) return null;

                if (root.ContainsKey("draft") && root["draft"] is bool && (bool)root["draft"]) return null;
                if (root.ContainsKey("prerelease") && root["prerelease"] is bool && (bool)root["prerelease"]) return null;

                string tag = root.ContainsKey("tag_name") && root["tag_name"] != null ? root["tag_name"].ToString().Trim() : "";
                if (!IsNewerVersion(tag, current)) return null;

                string relUrl = root.ContainsKey("html_url") && root["html_url"] != null ? root["html_url"].ToString().Trim() : "";
                string body = root.ContainsKey("body") && root["body"] != null ? root["body"].ToString().Trim() : "";

                string dlUrl = "";
                if (root.ContainsKey("assets") && root["assets"] is IEnumerable)
                {
                    foreach (object item in (IEnumerable)root["assets"])
                    {
                        var asset = item as Dictionary<string, object>;
                        if (asset == null) continue;
                        string name = asset.ContainsKey("name") && asset["name"] != null ? asset["name"].ToString().Trim() : "";
                        string bdu = asset.ContainsKey("browser_download_url") && asset["browser_download_url"] != null ? asset["browser_download_url"].ToString().Trim() : "";
                        if (string.Equals(name, "ElAmigosChecker.exe", StringComparison.OrdinalIgnoreCase) && IsAllowedDownloadUrl(bdu))
                        {
                            dlUrl = bdu;
                            break;
                        }
                    }
                }
                if (string.IsNullOrEmpty(dlUrl)) return null;

                return new AppUpdateInfo {
                    TagName = tag,
                    Version = tag.TrimStart('v', 'V'),
                    DownloadUrl = dlUrl,
                    ReleaseUrl = CatalogService.IsSafeHttpUrl(relUrl) ? relUrl : "https://github.com/AleBenUni/ElAmigosChecker/releases/latest",
                    Notes = body
                };
            }
            catch
            {
                return null;
            }
        }

        public static AppUpdateInfo CheckForUpdate()
        {
            try
            {
                Version cur = CurrentVersion();
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(LatestReleaseApiUrl);
                req.UserAgent = "ElAmigosChecker/" + FormatVersion(cur);
                req.Accept = "application/vnd.github+json";
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                req.Timeout = 8000;
                req.ReadWriteTimeout = 8000;

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string json = sr.ReadToEnd();
                    return ParseLatestReleaseJson(json, cur);
                }
            }
            catch
            {
                return null;
            }
        }

        public static void DownloadAndApplyUpdate(AppUpdateInfo info, string currentExePath)
        {
            if (info == null || !IsAllowedDownloadUrl(info.DownloadUrl))
                throw new InvalidOperationException("Invalid update download URL.");
            if (string.IsNullOrWhiteSpace(currentExePath) || !File.Exists(currentExePath))
                throw new FileNotFoundException("Current executable not found.", currentExePath);

            string tmpPath = currentExePath + ".update.tmp";
            string oldPath = currentExePath + ".old";

            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(info.DownloadUrl);
                req.UserAgent = "ElAmigosChecker/" + FormatVersion(CurrentVersion());
                req.AllowAutoRedirect = true;
                req.Timeout = 30000;
                req.ReadWriteTimeout = 30000;

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    if (!IsAllowedDownloadUrl(resp.ResponseUri.AbsoluteUri))
                        throw new InvalidOperationException("Unexpected redirect host during update download.");
                    using (Stream rs = resp.GetResponseStream())
                    using (FileStream fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        rs.CopyTo(fs);
                    }
                }

                FileInfo fi = new FileInfo(tmpPath);
                if (!fi.Exists || fi.Length < 50000)
                    throw new InvalidDataException("Downloaded update file is incomplete or invalid.");

                byte[] magic = new byte[2];
                using (FileStream fs = File.OpenRead(tmpPath))
                {
                    if (fs.Read(magic, 0, 2) != 2 || magic[0] != 0x4D || magic[1] != 0x5A)
                        throw new InvalidDataException("Downloaded file is not a valid Windows executable.");
                }

                string expectedSha = ExtractExpectedSha256(info.Notes);
                if (!string.IsNullOrEmpty(expectedSha))
                    VerifyFileSha256(tmpPath, expectedSha);

                try { if (File.Exists(oldPath)) File.Delete(oldPath); } catch { }

                File.Move(currentExePath, oldPath);
                try
                {
                    File.Move(tmpPath, currentExePath);
                }
                catch
                {
                    try { if (!File.Exists(currentExePath) && File.Exists(oldPath)) File.Move(oldPath, currentExePath); } catch { }
                    throw;
                }
            }
            finally
            {
                try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
            }
        }

        public static void CleanupOldExecutable(string currentExePath)
        {
            if (string.IsNullOrWhiteSpace(currentExePath)) return;
            try
            {
                string oldPath = currentExePath + ".old";
                if (File.Exists(oldPath)) File.Delete(oldPath);
            }
            catch { }
            try
            {
                string tmpPath = currentExePath + ".update.tmp";
                if (File.Exists(tmpPath)) File.Delete(tmpPath);
            }
            catch { }
        }
    }
}
