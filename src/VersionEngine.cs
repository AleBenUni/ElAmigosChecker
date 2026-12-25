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
    public static class VersionEngine
    {
        private static readonly Regex RxDate = new Regex(@"^(\d{2})\.(\d{2})\.(\d{2}|\d{4})(?:\s+(?:H|HF|Hotfix|rev)\s*(\d+))?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxTrailDate = new Regex(@"\s+\d{2}\.\d{2}\.(?:\d{2}|\d{4})(?:\s+(?:H\d+|HF\d+|Hotfix\s*\d+|rev\s*\d+))?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxTrailVer = new Regex(@"\s+(?:[vV]\d+\.\d+(?:\.[0-9A-Za-z]+)*|\d+\.\d+\.\d+(?:\.[0-9A-Za-z]+)*)(?:\s+(?:H\d+|HF\d+|Hotfix\s*\d+|rev\s*\d+))?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxLocalTags = new Regex(@"\s*(?:\[[^\]]*\]|\((?!\d{4}\))[^)]*\))\s*", RegexOptions.Compiled);
        private static readonly Regex RxLocalNoise = new Regex(@"(?:[\s\-_]+(?:MULTi\d+|ElAmigos).*|\s+(?:update\s+[\w\.\-vV]+.*|build\s+\d+.*))$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxNonAlnum = new Regex(@"[^a-z0-9]+", RegexOptions.Compiled);
        private static readonly Regex RxEdition = new Regex(@"\s+(?:Complete the Set|Ultimate|Deluxe|Premium|Complete|Definitive|Gold|GOTY|Special|Champions|Collector's|Director's|Game of the Year|Legacy|Standard|Master|Anniversary|Enhanced)(?:\s+[A-Za-z0-9'\-]+){0,3}\s+Edition.*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxEditionTail = new Regex(@"\s+Edition.*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxExt = new Regex(@"(?:\.part\d+\.(?:rar|zip|7z)|\.7z\.\d+|\.(?:exe|iso|zip|rar|7z|msi))$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxTrailingGroup = new Regex(@"(?:[\.\-\s]+(?:ElAmigos|MULTi\d+))+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxUpdRange = new Regex(@"update\s+[vV]?[0-9]+(?:\.[0-9A-Za-z]+)*(?:\s+(?:H\d+|HF\d+|Hotfix\s*\d+|rev\s*\d+))?\s*-\s*[vV]?([0-9]+(?:\.[0-9A-Za-z]+)*(?:\s+(?:H\d+|HF\d+|Hotfix\s*\d+|rev\s*\d+))?)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxUpdSingle = new Regex(@"(?:update|build)\s+[vV]?([0-9]+(?:\.[0-9A-Za-z]+)*(?:\s+(?:H\d+|HF\d+|Hotfix\s*\d+|rev\s*\d+))?)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxEndVer = new Regex(@"(?:^|[\s\._\-])[vV]?([0-9]+(?:\.[0-9A-Za-z]+)+(?:\s+(?:H\d+|HF\d+|Hotfix\s*\d+|rev\s*\d+))?)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxSubToken = new Regex(@"\d+|[A-Za-z]+", RegexOptions.Compiled);
        private static readonly Regex RxNormHotfix = new Regex(@"\b(?:hotfix|hf)\s*(\d+)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxNormH = new Regex(@"\bh\s+(\d+)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxNormRev = new Regex(@"\brev\s*(\d+)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public struct Token
        {
            public bool IsNum;
            public long Num;
            public string Str;
        }

        public class ParsedVer
        {
            public bool IsDate;
            public int DateVal;
            public int DateHotfix;
            public List<Token> Parts;
            public string Raw;
        }

        public static string StripTrailingFolderVersion(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            string s = RxTrailDate.Replace(name, "");
            s = RxTrailVer.Replace(s, "");
            return s.Trim();
        }

        public static string StripArchiveExt(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            return RxExt.Replace(name.Trim(), "");
        }

        public static string CleanLocalTitle(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            string s = RxLocalTags.Replace(name, " ");
            s = RxLocalNoise.Replace(s, "");
            s = StripTrailingFolderVersion(s);
            return s.Trim();
        }

        public static string StripEditionName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            string s = RxEdition.Replace(name, "");
            s = RxEditionTail.Replace(s, "");
            return s.Trim();
        }

        public static string NormalizeKey(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            string s = StripTrailingFolderVersion(name).ToLowerInvariant();
            return RxNonAlnum.Replace(s, "");
        }

        public static ParsedVer Parse(string ver)
        {
            if (string.IsNullOrWhiteSpace(ver)) return null;
            string v = ver.Trim();
            if (v.Length >= 2 && (v[0] == 'v' || v[0] == 'V') && char.IsDigit(v[1]))
                v = v.Substring(1);
            if (v.Length == 0) return null;

            Match m = RxDate.Match(v);
            if (m.Success)
            {
                int day = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                int mon = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                int yr = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                if (yr < 100) yr += 2000;
                if (day >= 1 && day <= 31 && mon >= 1 && mon <= 12 && yr >= 2015 && yr <= 2035)
                {
                    ParsedVer pv = new ParsedVer();
                    pv.IsDate = true;
                    pv.DateVal = yr * 10000 + mon * 100 + day;
                    pv.DateHotfix = m.Groups[4].Success ? int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture) : 0;
                    pv.Raw = v;
                    return pv;
                }
            }

            string norm = RxNormHotfix.Replace(v, "H$1");
            norm = RxNormH.Replace(norm, "H$1");
            norm = RxNormRev.Replace(norm, "REV$1");

            string[] rawParts = norm.Split(new char[] { '.', '-', '_', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            List<Token> parts = new List<Token>(rawParts.Length + 2);
            foreach (string rp in rawParts)
            {
                MatchCollection subs = RxSubToken.Matches(rp);
                if (subs.Count == 0)
                {
                    parts.Add(new Token { IsNum = false, Num = 0, Str = rp.ToUpperInvariant() });
                    continue;
                }
                foreach (Match sm in subs)
                {
                    string sub = sm.Value;
                    long num;
                    if (long.TryParse(sub, NumberStyles.None, CultureInfo.InvariantCulture, out num))
                        parts.Add(new Token { IsNum = true, Num = num, Str = sub });
                    else
                        parts.Add(new Token { IsNum = false, Num = 0, Str = sub.ToUpperInvariant() });
                }
            }

            ParsedVer res = new ParsedVer();
            res.IsDate = false;
            res.Parts = parts;
            res.Raw = v;
            return res;
        }

        private static bool IsBuildId(ParsedVer p)
        {
            return p.Parts != null && p.Parts.Count >= 1 && p.Parts[0].IsNum && p.Parts[0].Num >= 10000
                && (p.Parts.Count == 1 || !p.Parts[1].IsNum);
        }

        public static bool IsIncompatibleFormat(string a, string b)
        {
            ParsedVer pa = Parse(a);
            ParsedVer pb = Parse(b);
            if (pa == null || pb == null) return false;
            if (pa.IsDate != pb.IsDate) return true;
            if (pa.IsDate && pb.IsDate) return false;

            bool aBuild = IsBuildId(pa);
            bool bBuild = IsBuildId(pb);
            if (aBuild != bBuild) return true;

            if (pa.Parts.Count >= 1 && pb.Parts.Count >= 1 && pa.Parts[0].IsNum && pb.Parts[0].IsNum)
            {
                long n1 = pa.Parts[0].Num;
                long n2 = pb.Parts[0].Num;
                if ((n1 >= 100 && n2 < 20) || (n2 >= 100 && n1 < 20)) return true;
            }
            return false;
        }

        public static int Compare(string a, string b)
        {
            ParsedVer pa = Parse(a);
            ParsedVer pb = Parse(b);
            if (pa == null && pb == null) return 0;
            if (pa == null) return -1;
            if (pb == null) return 1;

            if (pa.IsDate && pb.IsDate)
            {
                int dc = pa.DateVal.CompareTo(pb.DateVal);
                return dc != 0 ? dc : pa.DateHotfix.CompareTo(pb.DateHotfix);
            }
            if (pa.IsDate != pb.IsDate) return pa.IsDate ? 1 : -1;

            int max = Math.Max(pa.Parts.Count, pb.Parts.Count);
            Token zero = new Token { IsNum = true, Num = 0, Str = "0" };

            for (int i = 0; i < max; i++)
            {
                Token ta = i < pa.Parts.Count ? pa.Parts[i] : zero;
                Token tb = i < pb.Parts.Count ? pb.Parts[i] : zero;
                int ra = ta.IsNum ? (ta.Num == 0 ? 0 : 2) : 1;
                int rb = tb.IsNum ? (tb.Num == 0 ? 0 : 2) : 1;
                int cmp;
                if (ra != rb) cmp = ra.CompareTo(rb);
                else if (ta.IsNum) cmp = ta.Num.CompareTo(tb.Num);
                else cmp = string.Compare(ta.Str, tb.Str, StringComparison.OrdinalIgnoreCase);
                if (cmp != 0) return cmp;
            }
            return 0;
        }

        public static string MaxVersion(IEnumerable<string> versions, bool preferLastOnFormatChange)
        {
            string best = "";
            foreach (string raw in versions)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string v = raw.Trim();
                if (best.Length == 0)
                {
                    best = v;
                    continue;
                }
                if (IsIncompatibleFormat(v, best))
                {
                    if (preferLastOnFormatChange) best = v;
                }
                else if (Compare(v, best) > 0)
                {
                    best = v;
                }
            }
            return best;
        }

        public static string ExtractVersionFromName(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string clean = RxExt.Replace(text.Trim(), "");
            clean = RxTrailingGroup.Replace(clean, "").Trim();
            Match m = RxUpdRange.Match(clean);
            if (m.Success) return m.Groups[1].Value.Trim();
            m = RxUpdSingle.Match(clean);
            if (m.Success) return m.Groups[1].Value.Trim();
            m = RxEndVer.Match(clean);
            if (m.Success) return m.Groups[1].Value.Trim();
            return "";
        }
    }
}
