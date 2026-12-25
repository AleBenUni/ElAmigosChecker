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
        private static readonly Regex RxDate = new Regex(@"^(\d{2})\.(\d{2})\.(\d{2}|\d{4})$", RegexOptions.Compiled);
        private static readonly Regex RxTrailDate = new Regex(@"\s+\d{2}\.\d{2}\.(?:\d{2}|\d{4})(?:\s+(?:H\d+|HF\d+|Hotfix\s*\d+|rev\s*\d+))?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxTrailVer = new Regex(@"\s+(?:[vV]\d+\.\d+(?:\.[0-9A-Za-z]+)*|\d+\.\d+\.\d+(?:\.[0-9A-Za-z]+)*)(?:\s+(?:H\d+|HF\d+|Hotfix\s*\d+|rev\s*\d+))?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxLocalTags = new Regex(@"\s*(?:\[[^\]]*\]|\([^)]*\))\s*", RegexOptions.Compiled);
        private static readonly Regex RxLocalNoise = new Regex(@"\s+(?:MULTi\d+|ElAmigos|update\s+[\w\.\-vV]+.*|build\s+\d+.*)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxNonAlnum = new Regex(@"[^a-z0-9]+", RegexOptions.Compiled);
        private static readonly Regex RxEdition = new Regex(@"\s+(?:Complete the Set|Ultimate|Deluxe|Premium|Complete|Definitive|Gold|GOTY|Special|Champions|Collector's|Director's|Game of the Year|Legacy|Standard|Master|Anniversary|Enhanced)(?:\s+[A-Za-z0-9'\-]+){0,3}\s+Edition.*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxEditionTail = new Regex(@"\s+Edition.*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxExt = new Regex(@"\.(exe|iso|zip|rar|7z|msi)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxUpdRange = new Regex(@"update\s+[\w\.\-]+\s*-\s*([0-9]+(?:\.[0-9A-Za-z]+)*(?:\s+(?:H\d+|HF\d+|Hotfix\s*\d+|rev\s*\d+))?)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxUpdSingle = new Regex(@"(?:update|build)\s+([0-9]+(?:\.[0-9A-Za-z]+)*(?:\s+(?:H\d+|HF\d+|Hotfix\s*\d+|rev\s*\d+))?)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RxEndVer = new Regex(@"([0-9]+(?:\.[0-9A-Za-z]+)+(?:\s+(?:H\d+|HF\d+|Hotfix\s*\d+|rev\s*\d+))?)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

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
            string v = ver.Trim().TrimStart('v', 'V');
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
                    pv.Raw = v;
                    return pv;
                }
            }

            string[] rawParts = v.Split(new char[] { '.', '-', '_', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            List<Token> parts = new List<Token>(rawParts.Length);
            foreach (string rp in rawParts)
            {
                long num;
                Token t = new Token();
                if (long.TryParse(rp, NumberStyles.None, CultureInfo.InvariantCulture, out num))
                {
                    t.IsNum = true;
                    t.Num = num;
                    t.Str = rp;
                }
                else
                {
                    t.IsNum = false;
                    t.Num = 0;
                    t.Str = rp.ToUpperInvariant();
                }
                parts.Add(t);
            }

            ParsedVer res = new ParsedVer();
            res.IsDate = false;
            res.Parts = parts;
            res.Raw = v;
            return res;
        }

        public static bool IsIncompatibleFormat(string a, string b)
        {
            ParsedVer pa = Parse(a);
            ParsedVer pb = Parse(b);
            if (pa == null || pb == null) return false;
            if (pa.IsDate != pb.IsDate) return true;
            if (pa.IsDate && pb.IsDate) return false;

            bool aBuild = (pa.Parts.Count == 1 && pa.Parts[0].IsNum && pa.Parts[0].Num >= 10000);
            bool bBuild = (pb.Parts.Count == 1 && pb.Parts[0].IsNum && pb.Parts[0].Num >= 10000);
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

            if (pa.IsDate && pb.IsDate) return pa.DateVal.CompareTo(pb.DateVal);
            if (pa.IsDate != pb.IsDate) return string.Compare(pa.Raw, pb.Raw, StringComparison.OrdinalIgnoreCase);

            int max = Math.Max(pa.Parts.Count, pb.Parts.Count);
            Token zero = new Token();
            zero.IsNum = true;
            zero.Num = 0;
            zero.Str = "0";

            for (int i = 0; i < max; i++)
            {
                Token ta = i < pa.Parts.Count ? pa.Parts[i] : zero;
                Token tb = i < pb.Parts.Count ? pb.Parts[i] : zero;
                int cmp = (ta.IsNum && tb.IsNum)
                    ? ta.Num.CompareTo(tb.Num)
                    : string.Compare(ta.Str, tb.Str, StringComparison.OrdinalIgnoreCase);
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
