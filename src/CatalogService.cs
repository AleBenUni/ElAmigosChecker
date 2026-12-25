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
    public static class CatalogService
    {
        private const int CacheSchemaVersion = 2;
        private static readonly Regex RxH3 = new Regex(@"<h3>((?:(?!</?h3\b).)*?)<a\s+href=""([^""]+)"">DOWNLOAD</a>\s*</h3>", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);
        private static readonly Regex RxTags = new Regex(@"\[(?:Update|Build)\s+[vV]?([0-9]+(?:[\.\-][0-9A-Za-z]+)*(?:\s+(?:H\d+|HF\d+|Hotfix\s*\d+|rev\s*\d+))?)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxHtml = new Regex(@"<[^>]+>", RegexOptions.Compiled);
        private static readonly Regex RxElamigos = new Regex(@"\s+ElAmigos.*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxBrackets = new Regex(@"\s*[\[\(].*$", RegexOptions.Compiled);
        private static readonly Regex RxSuffixWords = new Regex(@"\s+Hypervisor\s*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxSlugMulti = new Regex(@"_MULTi\d+.*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxSlugEl = new Regex(@"__?ElAmigos.*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static bool IsSafeHttpUrl(string url)
        {
            Uri u;
            return !string.IsNullOrWhiteSpace(url)
                && Uri.TryCreate(url.Trim(), UriKind.Absolute, out u)
                && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps);
        }

        public static List<CatalogEntry> ParseHtml(string html, string siteUrl)
        {
            string baseUrl = siteUrl.TrimEnd('/');
            List<CatalogEntry> list = new List<CatalogEntry>(4096);
            MatchCollection matches = RxH3.Matches(html);
            foreach (Match m in matches)
            {
                string rawTitle = WebUtility.HtmlDecode(RxHtml.Replace(m.Groups[1].Value, "")).Trim();
                string relHref = m.Groups[2].Value.Trim();
                string fullUrl = (relHref.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || relHref.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    ? relHref
                    : (baseUrl + "/" + relHref.TrimStart('/'));
                if (!IsSafeHttpUrl(fullUrl)) fullUrl = "";

                MatchCollection tms = RxTags.Matches(rawTitle);
                string latestVer = "";
                if (tms.Count == 1)
                {
                    latestVer = CutComma(tms[0].Groups[1].Value);
                }
                else if (tms.Count > 1)
                {
                    List<string> vers = new List<string>(tms.Count);
                    foreach (Match tm in tms) vers.Add(CutComma(tm.Groups[1].Value));
                    latestVer = VersionEngine.MaxVersion(vers, true);
                }

                string cleanWithEd = RxElamigos.Replace(rawTitle, "");
                cleanWithEd = RxBrackets.Replace(cleanWithEd, "");
                cleanWithEd = RxSuffixWords.Replace(cleanWithEd, "").Trim();

                bool isHyp = rawTitle.IndexOf("Hypervisor", StringComparison.OrdinalIgnoreCase) >= 0;

                string stem = ExtractHrefStem(relHref);
                string slug = RxSlugMulti.Replace(stem, "");
                slug = RxSlugEl.Replace(slug, "").Replace('_', ' ');
                slug = VersionEngine.StripEditionName(slug);
                string slugKey = VersionEngine.NormalizeKey(slug);

                string[] variants = cleanWithEd.IndexOf('/') >= 0 ? cleanWithEd.Split('/') : new string[] { cleanWithEd };
                foreach (string v in variants)
                {
                    string rawV = v.Trim();
                    if (rawV.Length == 0) continue;
                    string t = VersionEngine.StripEditionName(rawV);
                    if (t.Length == 0) t = rawV;
                    CatalogEntry ce = new CatalogEntry();
                    ce.Title = rawV;
                    ce.RawTitle = rawTitle;
                    ce.ExactKey = VersionEngine.NormalizeKey(rawV);
                    ce.Key = VersionEngine.NormalizeKey(t);
                    ce.SlugKey = slugKey;
                    ce.Version = latestVer;
                    ce.IsHypervisor = isHyp;
                    ce.Url = fullUrl;
                    list.Add(ce);
                }
            }
            return list;
        }

        private static string ExtractHrefStem(string href)
        {
            if (string.IsNullOrWhiteSpace(href)) return "";
            string pathPart = href;
            Uri u;
            if (Uri.TryCreate(href, UriKind.Absolute, out u))
                pathPart = u.AbsolutePath;
            else
            {
                int q = pathPart.IndexOfAny(new char[] { '?', '#' });
                if (q >= 0) pathPart = pathPart.Substring(0, q);
            }
            pathPart = WebUtility.UrlDecode(pathPart) ?? pathPart;
            int slash = pathPart.LastIndexOf('/');
            string file = slash >= 0 ? pathPart.Substring(slash + 1) : pathPart;
            int dot = file.LastIndexOf('.');
            return dot > 0 ? file.Substring(0, dot) : file;
        }

        private static string CutComma(string s)
        {
            int idx = s.IndexOf(',');
            return (idx >= 0 ? s.Substring(0, idx) : s).Trim();
        }

        public static CatalogFetchResult LoadCacheOnly(string appDir)
        {
            string savedAt, etag, lastMod;
            bool needsSchemaRefresh;
            List<CatalogEntry> cached = ReadCacheFile(appDir, out savedAt, out etag, out lastMod, out needsSchemaRefresh);
            CatalogFetchResult res = new CatalogFetchResult();
            if (cached != null)
            {
                res.Items = cached;
                res.Source = CatalogSource.Cache;
                res.Warning = "";
            }
            else
            {
                res.Items = new List<CatalogEntry>();
                res.Source = CatalogSource.Offline;
                res.Warning = "";
            }
            return res;
        }

        public static CatalogFetchResult FetchWithEtag(string appDir, string siteUrl, bool forceFull)
        {
            string savedAt, etag, lastMod;
            bool needsSchemaRefresh;
            List<CatalogEntry> existing = ReadCacheFile(appDir, out savedAt, out etag, out lastMod, out needsSchemaRefresh);

            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(siteUrl);
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)";
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                req.Timeout = 15000;
                req.ReadWriteTimeout = 15000;

                if (!forceFull && !needsSchemaRefresh && existing != null && existing.Count > 0)
                {
                    if (!string.IsNullOrEmpty(etag))
                        req.Headers[HttpRequestHeader.IfNoneMatch] = etag;
                    DateTime lmDt;
                    if (!string.IsNullOrEmpty(lastMod) && DateTime.TryParse(lastMod, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out lmDt))
                        req.IfModifiedSince = lmDt;
                }

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    if (resp.StatusCode == HttpStatusCode.NotModified && existing != null)
                    {
                        return new CatalogFetchResult { Items = existing, Source = CatalogSource.NotModified304, Warning = "" };
                    }
                    string newEtag = resp.Headers["ETag"] ?? "";
                    string newLm = resp.Headers["Last-Modified"] ?? "";
                    string html;
                    using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    {
                        html = sr.ReadToEnd();
                    }
                    List<CatalogEntry> parsed = ParseHtml(html, siteUrl);
                    if (parsed.Count == 0)
                    {
                        CatalogFetchResult fb = Fallback(existing, savedAt);
                        fb.Warning = string.IsNullOrEmpty(fb.Warning)
                            ? "Empty catalog response (kept cache)"
                            : (fb.Warning + " (empty response)");
                        return fb;
                    }
                    WriteCacheFile(appDir, parsed, newEtag, newLm);
                    return new CatalogFetchResult { Items = parsed, Source = CatalogSource.Online, Warning = "" };
                }
            }
            catch (WebException wex)
            {
                HttpWebResponse httpResp = wex.Response as HttpWebResponse;
                if (httpResp != null && httpResp.StatusCode == HttpStatusCode.NotModified && existing != null)
                {
                    return new CatalogFetchResult { Items = existing, Source = CatalogSource.NotModified304, Warning = "" };
                }
                return Fallback(existing, savedAt);
            }
            catch
            {
                return Fallback(existing, savedAt);
            }
        }

        private static CatalogFetchResult Fallback(List<CatalogEntry> existing, string savedAt)
        {
            if (existing != null && existing.Count > 0)
            {
                return new CatalogFetchResult {
                    Items = existing,
                    Source = CatalogSource.Cache,
                    Warning = string.IsNullOrEmpty(savedAt) ? "Offline (cache)" : ("Offline (cache " + savedAt + ")")
                };
            }
            return new CatalogFetchResult { Items = new List<CatalogEntry>(), Source = CatalogSource.Offline, Warning = "Offline" };
        }

        private static List<CatalogEntry> ReadCacheFile(string appDir, out string savedAt, out string etag, out string lastMod, out bool needsSchemaRefresh)
        {
            savedAt = ""; etag = ""; lastMod = ""; needsSchemaRefresh = true;
            string p = Path.Combine(appDir, "site_cache.json");
            if (!File.Exists(p)) return null;
            try
            {
                string raw = File.ReadAllText(p, Encoding.UTF8);
                JavaScriptSerializer jss = new JavaScriptSerializer();
                jss.MaxJsonLength = int.MaxValue;
                var root = jss.DeserializeObject(raw) as Dictionary<string, object>;
                if (root == null) return null;

                if (root.ContainsKey("schema_version") && root["schema_version"] != null)
                {
                    int sv;
                    if (int.TryParse(root["schema_version"].ToString(), out sv) && sv >= CacheSchemaVersion)
                        needsSchemaRefresh = false;
                }

                if (root.ContainsKey("saved_at") && root["saved_at"] != null) savedAt = root["saved_at"].ToString();
                else if (root.ContainsKey("SavedAt") && root["SavedAt"] != null) savedAt = root["SavedAt"].ToString();

                if (root.ContainsKey("etag") && root["etag"] != null) etag = root["etag"].ToString();
                if (root.ContainsKey("last_modified") && root["last_modified"] != null) lastMod = root["last_modified"].ToString();

                object itemsObj = root.ContainsKey("items") ? root["items"] : (root.ContainsKey("Items") ? root["Items"] : null);
                IEnumerable arr = itemsObj as IEnumerable;
                if (arr == null) return null;

                List<CatalogEntry> list = new List<CatalogEntry>(4096);
                foreach (object o in arr)
                {
                    var d = o as Dictionary<string, object>;
                    if (d == null) continue;
                    CatalogEntry ce = new CatalogEntry();
                    ce.Title = GetStr(d, "title", "Title");
                    ce.RawTitle = GetStr(d, "raw_title", "RawTitle");
                    ce.Key = GetStr(d, "key", "Key");
                    ce.ExactKey = GetStr(d, "exact_key", "ExactKey");
                    if (string.IsNullOrEmpty(ce.ExactKey)) ce.ExactKey = VersionEngine.NormalizeKey(ce.Title);
                    ce.SlugKey = GetStr(d, "slug_key", "SlugKey");
                    ce.Version = GetStr(d, "version", "Version");
                    ce.Url = GetStr(d, "url", "Url");
                    object hyp = d.ContainsKey("is_hypervisor") ? d["is_hypervisor"] : (d.ContainsKey("IsHypervisor") ? d["IsHypervisor"] : null);
                    ce.IsHypervisor = hyp is bool && (bool)hyp;
                    if (!string.IsNullOrEmpty(ce.Title)) list.Add(ce);
                }
                return list;
            }
            catch
            {
                return null;
            }
        }

        private static string GetStr(Dictionary<string, object> d, string k1, string k2)
        {
            if (d.ContainsKey(k1) && d[k1] != null) return d[k1].ToString();
            if (d.ContainsKey(k2) && d[k2] != null) return d[k2].ToString();
            return "";
        }

        private static void WriteCacheFile(string appDir, List<CatalogEntry> items, string etag, string lastMod)
        {
            try
            {
                var root = new Dictionary<string, object>();
                root["schema_version"] = CacheSchemaVersion;
                root["saved_at"] = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
                root["etag"] = etag ?? "";
                root["last_modified"] = lastMod ?? "";
                var arr = new List<Dictionary<string, object>>(items.Count);
                foreach (var it in items)
                {
                    var d = new Dictionary<string, object>();
                    d["title"] = it.Title;
                    d["raw_title"] = it.RawTitle;
                    d["key"] = it.Key;
                    d["exact_key"] = it.ExactKey ?? "";
                    d["slug_key"] = it.SlugKey;
                    d["version"] = it.Version;
                    d["is_hypervisor"] = it.IsHypervisor;
                    d["url"] = it.Url;
                    arr.Add(d);
                }
                root["items"] = arr;
                JavaScriptSerializer jss = new JavaScriptSerializer();
                jss.MaxJsonLength = int.MaxValue;
                File.WriteAllText(Path.Combine(appDir, "site_cache.json"), jss.Serialize(root), new UTF8Encoding(false));
            }
            catch { }
        }

        public static string FetchReleaseDetails(string url)
        {
            if (!IsSafeHttpUrl(url)) throw new ArgumentException("Invalid URL.");
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)";
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            req.Timeout = 12000;
            string html;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                html = sr.ReadToEnd();
            }
            Match bm = Regex.Match(html, @"(?is)<body[^>]*>(.*?)</body>");
            string body = bm.Success ? bm.Groups[1].Value : html;
            body = Regex.Replace(body, @"(?i)<br\s*/?>|</(p|h1|h2|h3|h4|div|li)>", "\n");
            body = WebUtility.HtmlDecode(RxHtml.Replace(body, ""));
            string[] lines = body.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> kept = new List<string>();
            foreach (string l in lines)
            {
                string t = l.Trim();
                if (t.Length == 0 || t.StartsWith("<<< Go back", StringComparison.OrdinalIgnoreCase)) continue;
                kept.Add(t);
                if (kept.Count >= 34) break;
            }
            return string.Join("\r\n", kept);
        }
    }
}
