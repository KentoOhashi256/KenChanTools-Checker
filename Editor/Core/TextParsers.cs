using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace KenChanTools.Checker
{
    /// <summary>コンパイラーの出力の1行。</summary>
    public sealed class CompilerLine
    {
        public string Path;
        public int Line;
        public string Severity; // error / warning
        public string Code;     // CS0029 / KCT001
        public string Message;
    }

    public static class TextParsers
    {
        // Assets\Scripts\A.cs(12,5): error CS0029: Cannot implicitly convert ...
        static readonly Regex CompilerRegex = new Regex(
            @"^(?<path>[^\r\n()]+?)\((?<line>\d+),(?<col>\d+)\):\s*(?<sev>error|warning)\s+(?<code>[A-Z]+\d+):\s*(?<msg>.*?)\s*$",
            RegexOptions.Compiled);

        public static CompilerLine ParseCompilerLine(string line)
        {
            if (string.IsNullOrEmpty(line)) return null;
            var m = CompilerRegex.Match(line.Trim());
            if (!m.Success) return null;
            return new CompilerLine
            {
                Path = NormalizePath(m.Groups["path"].Value),
                Line = int.Parse(m.Groups["line"].Value, CultureInfo.InvariantCulture),
                Severity = m.Groups["sev"].Value,
                Code = m.Groups["code"].Value,
                Message = m.Groups["msg"].Value,
            };
        }

        /// <summary>コンパイラーの出力全部から、エラーと KenChanTools の警告だけを、重ならないように集める。</summary>
        public static List<CompilerLine> CollectProblems(IEnumerable<string> lines)
        {
            var seen = new HashSet<string>();
            var list = new List<CompilerLine>();
            foreach (var raw in lines)
            {
                var c = ParseCompilerLine(raw);
                if (c == null) continue;
                var keep = c.Severity == "error" || c.Code.StartsWith("KCT", StringComparison.Ordinal);
                if (!keep) continue;
                var key = c.Path + "|" + c.Line + "|" + c.Code + "|" + c.Message;
                if (seen.Add(key)) list.Add(c);
            }
            return list;
        }

        // "(at Assets/Tests/FooTests.cs:12)"・"in C:\...\FooTests.cs:12"（Mono）・"in C:\...\FooTests.cs:line 12"（.NET）
        static readonly Regex UnityFrame = new Regex(@"\(at (?<path>[^:()]+?\.cs):(?<line>\d+)\)", RegexOptions.Compiled);
        static readonly Regex DotnetFrame = new Regex(@" in (?<path>.+?\.cs):(?:line )?(?<line>\d+)", RegexOptions.Compiled);

        /// <summary>スタックトレースから、プロジェクトの中の最初の場所を探す。見つからなければ (null, 0)。</summary>
        public static (string path, int line) FirstProjectFrame(string stackTrace, string projectRoot)
        {
            if (string.IsNullOrEmpty(stackTrace)) return (null, 0);
            var root = NormalizePath(projectRoot ?? "").TrimEnd('/');
            foreach (var raw in stackTrace.Split('\n'))
            {
                var m = UnityFrame.Match(raw);
                if (!m.Success) m = DotnetFrame.Match(raw);
                if (!m.Success) continue;
                var path = NormalizePath(m.Groups["path"].Value);
                if (root.Length > 0 && path.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase)) path = path.Substring(root.Length + 1);
                if (path.StartsWith("Assets/", StringComparison.Ordinal) || path.StartsWith("Packages/", StringComparison.Ordinal))
                    return (path, int.Parse(m.Groups["line"].Value, CultureInfo.InvariantCulture));
            }
            return (null, 0);
        }

        /// <summary>テストの失敗の文の、最初の空でない行。</summary>
        public static string FirstLine(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            foreach (var raw in text.Split('\n'))
            {
                var s = raw.Trim();
                if (s.Length > 0) return s;
            }
            return "";
        }

        public static string NormalizePath(string path) => (path ?? "").Trim().Replace('\\', '/');
    }

    /// <summary>「使ってはいけない命令」の一覧。1行に「命令の名前 ; 理由」。# から後は無視。</summary>
    public static class BannedApiList
    {
        public const string RelativePath = "ProjectSettings/KenChanToolsChecker/BannedApi.txt";

        public static List<KeyValuePair<string, string>> Parse(IEnumerable<string> lines)
        {
            var list = new List<KeyValuePair<string, string>>();
            foreach (var raw in lines)
            {
                var s = (raw ?? "").Trim();
                if (s.Length == 0 || s.StartsWith("#", StringComparison.Ordinal)) continue;
                var semi = s.IndexOf(';');
                var name = (semi < 0 ? s : s.Substring(0, semi)).Trim();
                var reason = semi < 0 ? "" : s.Substring(semi + 1).Trim();
                if (name.Length > 0) list.Add(new KeyValuePair<string, string>(name, reason));
            }
            return list;
        }

        public const string Template =
            "# KenChanTools Checker: 使ってはいけない命令の一覧\n" +
            "# 1行に「命令の名前 ; 理由」を書く。理由は警告の文に出る。# から始まる行は無視する。\n" +
            "# 型の名前を書くと、その型の命令が全部ひっかかる。\n" +
            "# 例:\n" +
            "# UnityEngine.Input.GetKey ; 新しい Input System を使う\n" +
            "# UnityEngine.Object.FindObjectOfType ; FindFirstObjectByType を使う\n";
    }
}
