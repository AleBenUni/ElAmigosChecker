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
        private static readonly Regex RxDetailH2 = new Regex(@"<h2[^>]*>(.*?)</h2>", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);
        private static readonly Regex RxDetailH3 = new Regex(@"<h3[^>]*>(.*?)</h3>", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);
        private static readonly Regex RxDetailUpdateH2 = new Regex(@"\bupdate\s+[vV]?[0-9]", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxDetailUpdateRange = new Regex(@"\bupdate\s+[vV]?[0-9]+(?:\.[0-9A-Za-z]+)*(?:\s+(?:H\d+|HF\d+|Hotfix\s*\d+|rev\s*\d+))?\s*-\s*[vV]?([0-9]+(?:\.[0-9A-Za-z]+)*(?:\s+(?:H\d+|HF\d+|Hotfix\s*\d+|rev\s*\d+))?)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxDetailUpdateSingle = new Regex(@"\bupdate\s+[vV]?([0-9]+(?:\.[0-9A-Za-z]+)*(?:\s+(?:H\d+|HF\d+|Hotfix\s*\d+|rev\s*\d+))?)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxDetailUpdatedH3 = new Regex(@"\bupdated\s+(?:to\s+(?:version|build|v(?=\d))?\s*|till\s+|until\s+)[vV]?([0-9]+(?:\.[0-9A-Za-z]+)*(?:\s+(?:H\d+|HF\d+|Hotfix\s*\d+|rev\s*\d+))?)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxDetailParen = new Regex(@"\(\s*(?:(?:version|build)\s+)?[vV]?([0-9]+(?:\.[0-9A-Za-z]+)*(?:\s+(?:H\d+|HF\d+|Hotfix\s*\d+|rev\s*\d+))?)\s*\)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxMonthYearOnly = new Regex(@"^(?:0?[1-9]|1[0-2])\.(?:19|20)\d{2}$", RegexOptions.Compiled);
        private static readonly Regex RxFullDate = new Regex(@"^\d{2}\.\d{2}\.\d{4}(?:\s+(?:H\d+|HF\d+|Hotfix\s*\d+|rev\s*\d+))?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxDottedVer = new Regex(@"^\d+(?:\.[0-9A-Za-z]+)+(?:\s+(?:H\d+|HF\d+|Hotfix\s*\d+|rev\s*\d+))?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxBuildIdNum = new Regex(@"^\d{5,}(?:\s+(?:H\d+|HF\d+|Hotfix\s*\d+|rev\s*\d+))?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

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
            Dictionary<string, DetailCacheEntry> detailCache;
            Dictionary<string, RecentUpdateEntry> recentUpdates;
            List<CatalogEntry> cached = ReadCacheFile(appDir, out savedAt, out etag, out lastMod, out needsSchemaRefresh, out detailCache, out recentUpdates);
            CatalogFetchResult res = new CatalogFetchResult();
            res.DetailCache = detailCache ?? new Dictionary<string, DetailCacheEntry>(StringComparer.OrdinalIgnoreCase);
            res.RecentUpdates = recentUpdates ?? new Dictionary<string, RecentUpdateEntry>(StringComparer.OrdinalIgnoreCase);
            res.SavedAt = savedAt ?? "";
            res.Etag = etag ?? "";
            res.LastModified = lastMod ?? "";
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
            Dictionary<string, DetailCacheEntry> detailCache;
            Dictionary<string, RecentUpdateEntry> recentUpdates;
            List<CatalogEntry> existing = ReadCacheFile(appDir, out savedAt, out etag, out lastMod, out needsSchemaRefresh, out detailCache, out recentUpdates);
            if (detailCache == null) detailCache = new Dictionary<string, DetailCacheEntry>(StringComparer.OrdinalIgnoreCase);
            if (recentUpdates == null) recentUpdates = new Dictionary<string, RecentUpdateEntry>(StringComparer.OrdinalIgnoreCase);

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
                        return new CatalogFetchResult {
                            Items = existing, Source = CatalogSource.NotModified304, Warning = "",
                            DetailCache = detailCache, RecentUpdates = recentUpdates,
                            SavedAt = savedAt, Etag = etag, LastModified = lastMod
                        };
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
                        CatalogFetchResult fb = Fallback(existing, savedAt, etag, lastMod, detailCache, recentUpdates);
                        fb.Warning = string.IsNullOrEmpty(fb.Warning)
                            ? "Empty catalog response (kept cache)"
                            : (fb.Warning + " (empty response)");
                        return fb;
                    }
                    Dictionary<string, DetailCacheEntry> prunedDetails = PruneDetailCache(detailCache, parsed);
                    Dictionary<string, RecentUpdateEntry> nextRecent = ComputeRecentUpdates(existing, parsed, recentUpdates, DateTime.UtcNow);
                    string newSavedAt = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
                    WriteCacheFile(appDir, parsed, newEtag, newLm, newSavedAt, prunedDetails, nextRecent);
                    return new CatalogFetchResult {
                        Items = parsed, Source = CatalogSource.Online, Warning = "",
                        DetailCache = prunedDetails, RecentUpdates = nextRecent,
                        SavedAt = newSavedAt, Etag = newEtag, LastModified = newLm
                    };
                }
            }
            catch (WebException wex)
            {
                HttpWebResponse httpResp = wex.Response as HttpWebResponse;
                if (httpResp != null && httpResp.StatusCode == HttpStatusCode.NotModified && existing != null)
                {
                    return new CatalogFetchResult {
                        Items = existing, Source = CatalogSource.NotModified304, Warning = "",
                        DetailCache = detailCache, RecentUpdates = recentUpdates,
                        SavedAt = savedAt, Etag = etag, LastModified = lastMod
                    };
                }
                return Fallback(existing, savedAt, etag, lastMod, detailCache, recentUpdates);
            }
            catch
            {
                return Fallback(existing, savedAt, etag, lastMod, detailCache, recentUpdates);
            }
        }

        private static CatalogFetchResult Fallback(List<CatalogEntry> existing, string savedAt, string etag, string lastMod, Dictionary<string, DetailCacheEntry> detailCache, Dictionary<string, RecentUpdateEntry> recentUpdates)
        {
            if (existing != null && existing.Count > 0)
            {
                return new CatalogFetchResult {
                    Items = existing,
                    Source = CatalogSource.Cache,
                    Warning = string.IsNullOrEmpty(savedAt) ? "Offline (cache)" : ("Offline (cache " + savedAt + ")"),
                    DetailCache = detailCache ?? new Dictionary<string, DetailCacheEntry>(StringComparer.OrdinalIgnoreCase),
                    RecentUpdates = recentUpdates ?? new Dictionary<string, RecentUpdateEntry>(StringComparer.OrdinalIgnoreCase),
                    SavedAt = savedAt ?? "",
                    Etag = etag ?? "",
                    LastModified = lastMod ?? ""
                };
            }
            return new CatalogFetchResult {
                Items = new List<CatalogEntry>(),
                Source = CatalogSource.Offline,
                Warning = "Offline",
                DetailCache = detailCache ?? new Dictionary<string, DetailCacheEntry>(StringComparer.OrdinalIgnoreCase),
                RecentUpdates = recentUpdates ?? new Dictionary<string, RecentUpdateEntry>(StringComparer.OrdinalIgnoreCase),
                SavedAt = "",
                Etag = "",
                LastModified = ""
            };
        }

        public static Dictionary<string, RecentUpdateEntry> ComputeRecentUpdates(
            List<CatalogEntry> previousItems,
            List<CatalogEntry> newItems,
            Dictionary<string, RecentUpdateEntry> existingRecent,
            DateTime nowUtc)
        {
            var next = new Dictionary<string, RecentUpdateEntry>(StringComparer.OrdinalIgnoreCase);
            if (newItems == null || newItems.Count == 0) return next;

            var newVerByUrl = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (CatalogEntry ce in newItems)
            {
                if (string.IsNullOrEmpty(ce.Url)) continue;
                string cur;
                if (!newVerByUrl.TryGetValue(ce.Url, out cur)
                    || (!string.IsNullOrEmpty(ce.Version) && (string.IsNullOrEmpty(cur) || VersionEngine.Compare(ce.Version, cur) > 0)))
                {
                    newVerByUrl[ce.Url] = ce.Version ?? "";
                }
            }

            // Retain unexpired existing badges while version still matches
            if (existingRecent != null)
            {
                foreach (var kv in existingRecent)
                {
                    if (kv.Value == null) continue;
                    DateTime dt;
                    if (!DateTime.TryParse(kv.Value.DetectedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out dt))
                        continue;
                    if ((nowUtc - dt) > TimeSpan.FromHours(48)) continue;
                    string curNew;
                    if (newVerByUrl.TryGetValue(kv.Key, out curNew)
                        && !string.IsNullOrEmpty(curNew)
                        && string.Equals(curNew, kv.Value.NewVersion ?? "", StringComparison.OrdinalIgnoreCase))
                    {
                        next[kv.Key] = kv.Value;
                    }
                }
            }

            if (previousItems == null || previousItems.Count == 0) return next;

            var oldVerByUrl = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (CatalogEntry ce in previousItems)
            {
                if (string.IsNullOrEmpty(ce.Url)) continue;
                string cur;
                if (!oldVerByUrl.TryGetValue(ce.Url, out cur)
                    || (!string.IsNullOrEmpty(ce.Version) && (string.IsNullOrEmpty(cur) || VersionEngine.Compare(ce.Version, cur) > 0)))
                {
                    oldVerByUrl[ce.Url] = ce.Version ?? "";
                }
            }

            foreach (var kv in newVerByUrl)
            {
                string url = kv.Key;
                string newVer = kv.Value;
                if (string.IsNullOrEmpty(newVer)) continue;
                string oldVer;
                if (!oldVerByUrl.TryGetValue(url, out oldVer)) continue;
                if (string.Equals(newVer, oldVer, StringComparison.OrdinalIgnoreCase)) continue;

                bool isBump = string.IsNullOrEmpty(oldVer)
                    || VersionEngine.IsIncompatibleFormat(newVer, oldVer)
                    || VersionEngine.Compare(newVer, oldVer) > 0;
                if (isBump)
                {
                    next[url] = new RecentUpdateEntry {
                        PrevVersion = oldVer ?? "",
                        NewVersion = newVer,
                        DetectedAtUtc = nowUtc.ToString("o", CultureInfo.InvariantCulture)
                    };
                }
            }
            return next;
        }

        private static Dictionary<string, DetailCacheEntry> PruneDetailCache(Dictionary<string, DetailCacheEntry> oldCache, List<CatalogEntry> items)
        {
            var next = new Dictionary<string, DetailCacheEntry>(StringComparer.OrdinalIgnoreCase);
            if (oldCache == null || oldCache.Count == 0 || items == null) return next;
            var rawByUrl = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (CatalogEntry ce in items)
                if (!string.IsNullOrEmpty(ce.Url)) rawByUrl[ce.Url] = ce.RawTitle ?? "";
            foreach (var kv in oldCache)
            {
                string curRaw;
                if (rawByUrl.TryGetValue(kv.Key, out curRaw) && kv.Value != null && string.Equals(kv.Value.RawTitle ?? "", curRaw, StringComparison.Ordinal))
                    next[kv.Key] = kv.Value;
            }
            return next;
        }

        public static void SaveCacheSnapshot(string appDir, CatalogFetchResult catRes)
        {
            if (catRes == null || catRes.Items == null || catRes.Items.Count == 0) return;
            string savedAt = string.IsNullOrEmpty(catRes.SavedAt) ? DateTime.Now.ToString("dd/MM/yyyy HH:mm") : catRes.SavedAt;
            WriteCacheFile(appDir, catRes.Items, catRes.Etag, catRes.LastModified, savedAt, catRes.DetailCache, catRes.RecentUpdates);
        }

        private static List<CatalogEntry> ReadCacheFile(
            string appDir,
            out string savedAt,
            out string etag,
            out string lastMod,
            out bool needsSchemaRefresh,
            out Dictionary<string, DetailCacheEntry> detailCache,
            out Dictionary<string, RecentUpdateEntry> recentUpdates)
        {
            savedAt = ""; etag = ""; lastMod = ""; needsSchemaRefresh = true;
            detailCache = new Dictionary<string, DetailCacheEntry>(StringComparer.OrdinalIgnoreCase);
            recentUpdates = new Dictionary<string, RecentUpdateEntry>(StringComparer.OrdinalIgnoreCase);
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

                if (root.ContainsKey("detail_cache"))
                {
                    var dcMap = root["detail_cache"] as Dictionary<string, object>;
                    if (dcMap != null)
                    {
                        foreach (var kv in dcMap)
                        {
                            var d = kv.Value as Dictionary<string, object>;
                            if (d == null) continue;
                            DetailCacheEntry dce = new DetailCacheEntry();
                            dce.RawTitle = GetStr(d, "raw_title", "RawTitle");
                            dce.Versions = new List<string>();
                            if (d.ContainsKey("versions"))
                            {
                                IEnumerable vArr = d["versions"] as IEnumerable;
                                if (vArr != null)
                                    foreach (object vo in vArr)
                                        if (vo != null && !string.IsNullOrWhiteSpace(vo.ToString()))
                                            dce.Versions.Add(vo.ToString().Trim());
                            }
                            detailCache[kv.Key] = dce;
                        }
                    }
                }

                if (root.ContainsKey("recent_updates"))
                {
                    var ruMap = root["recent_updates"] as Dictionary<string, object>;
                    if (ruMap != null)
                    {
                        DateTime nowUtc = DateTime.UtcNow;
                        foreach (var kv in ruMap)
                        {
                            var d = kv.Value as Dictionary<string, object>;
                            if (d == null) continue;
                            string det = GetStr(d, "detected_at", "DetectedAtUtc");
                            DateTime dt;
                            if (!DateTime.TryParse(det, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out dt))
                                continue;
                            if ((nowUtc - dt) > TimeSpan.FromHours(48)) continue;
                            recentUpdates[kv.Key] = new RecentUpdateEntry {
                                PrevVersion = GetStr(d, "prev", "PrevVersion"),
                                NewVersion = GetStr(d, "ver", "NewVersion"),
                                DetectedAtUtc = det
                            };
                        }
                    }
                }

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

        private static void WriteCacheFile(
            string appDir,
            List<CatalogEntry> items,
            string etag,
            string lastMod,
            string savedAt,
            Dictionary<string, DetailCacheEntry> detailCache,
            Dictionary<string, RecentUpdateEntry> recentUpdates)
        {
            string target = Path.Combine(appDir, "site_cache.json");
            string tmp = target + ".tmp";
            try
            {
                var root = new Dictionary<string, object>();
                root["schema_version"] = CacheSchemaVersion;
                root["saved_at"] = string.IsNullOrEmpty(savedAt) ? DateTime.Now.ToString("dd/MM/yyyy HH:mm") : savedAt;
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
                var dcOut = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                if (detailCache != null)
                {
                    foreach (var kv in detailCache)
                    {
                        if (kv.Value == null) continue;
                        var dd = new Dictionary<string, object>();
                        dd["raw_title"] = kv.Value.RawTitle ?? "";
                        dd["versions"] = kv.Value.Versions ?? new List<string>();
                        dcOut[kv.Key] = dd;
                    }
                }
                root["detail_cache"] = dcOut;
                var ruOut = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                if (recentUpdates != null)
                {
                    foreach (var kv in recentUpdates)
                    {
                        if (kv.Value == null) continue;
                        var rd = new Dictionary<string, object>();
                        rd["prev"] = kv.Value.PrevVersion ?? "";
                        rd["ver"] = kv.Value.NewVersion ?? "";
                        rd["detected_at"] = kv.Value.DetectedAtUtc ?? "";
                        ruOut[kv.Key] = rd;
                    }
                }
                root["recent_updates"] = ruOut;
                JavaScriptSerializer jss = new JavaScriptSerializer();
                jss.MaxJsonLength = int.MaxValue;
                File.WriteAllText(tmp, jss.Serialize(root), new UTF8Encoding(false));
                File.Copy(tmp, target, true);
            }
            catch { }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }

        private static bool IsValidDetailCandidate(string raw, bool allowBareBuildId)
        {
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string s = raw.Trim();
            if (RxMonthYearOnly.IsMatch(s)) return false;
            if (RxFullDate.IsMatch(s))
            {
                var pv = VersionEngine.Parse(s);
                return pv != null && pv.IsDate;
            }
            if (RxDottedVer.IsMatch(s)) return true;
            if (allowBareBuildId && RxBuildIdNum.IsMatch(s)) return true;
            return false;
        }

        private static void AddUniqueCandidate(List<string> list, string raw, bool allowBareBuildId)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;
            string s = raw.Trim().TrimEnd('.', ',', ';');
            if (s.Length >= 2 && (s[0] == 'v' || s[0] == 'V') && char.IsDigit(s[1]))
                s = s.Substring(1);
            if (!IsValidDetailCandidate(s, allowBareBuildId)) return;
            foreach (string ex in list)
                if (string.Equals(ex, s, StringComparison.OrdinalIgnoreCase)) return;
            list.Add(s);
        }

        public static List<string> ParseDetailVersions(string html)
        {
            List<string> res = new List<string>();
            if (string.IsNullOrWhiteSpace(html)) return res;

            Match bm = Regex.Match(html, @"(?is)<body[^>]*>(.*?)</body>");
            string body = bm.Success ? bm.Groups[1].Value : html;

            // 1. Check for separate update <h2> blocks. If present, NEVER read the base ISO <h3>.
            List<string> updateH2s = new List<string>();
            foreach (Match m in RxDetailH2.Matches(body))
            {
                string txt = WebUtility.HtmlDecode(RxHtml.Replace(m.Groups[1].Value, "")).Trim();
                if (RxDetailUpdateH2.IsMatch(txt))
                    updateH2s.Add(txt);
            }

            if (updateH2s.Count > 0)
            {
                string latest = updateH2s[updateH2s.Count - 1];
                Match mr = RxDetailUpdateRange.Match(latest);
                if (mr.Success)
                {
                    AddUniqueCandidate(res, mr.Groups[1].Value, true);
                }
                else
                {
                    Match ms = RxDetailUpdateSingle.Match(latest);
                    if (ms.Success) AddUniqueCandidate(res, ms.Groups[1].Value, true);
                }
                foreach (Match mp in RxDetailParen.Matches(latest))
                {
                    bool hasBuildKw = mp.Value.IndexOf("build", StringComparison.OrdinalIgnoreCase) >= 0;
                    AddUniqueCandidate(res, mp.Groups[1].Value, hasBuildKw);
                }
                return res;
            }

            // 2. Otherwise inspect ONLY the first descriptive <h3> containing "Updated ..." (ignore <p> tags completely).
            foreach (Match m in RxDetailH3.Matches(body))
            {
                string txt = WebUtility.HtmlDecode(RxHtml.Replace(m.Groups[1].Value, "")).Trim();
                if (txt.StartsWith("Upload size", StringComparison.OrdinalIgnoreCase)) break;
                Match mu = RxDetailUpdatedH3.Match(txt);
                if (!mu.Success) continue;

                bool hasBuildKw = mu.Value.IndexOf("build", StringComparison.OrdinalIgnoreCase) >= 0;
                AddUniqueCandidate(res, mu.Groups[1].Value, hasBuildKw);

                string tail = txt.Substring(mu.Index + mu.Length);
                int semi = tail.IndexOf(';');
                if (semi >= 0) tail = tail.Substring(0, semi);
                foreach (Match mp in RxDetailParen.Matches(tail))
                {
                    bool pBuildKw = mp.Value.IndexOf("build", StringComparison.OrdinalIgnoreCase) >= 0;
                    AddUniqueCandidate(res, mp.Groups[1].Value, pBuildKw);
                }
                break;
            }

            return res;
        }

        public static List<string> FetchDetailVersions(string url)
        {
            if (!IsSafeHttpUrl(url)) return new List<string>();
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)";
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            req.Timeout = 10000;
            req.ReadWriteTimeout = 10000;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                string html = sr.ReadToEnd();
                return ParseDetailVersions(html);
            }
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
