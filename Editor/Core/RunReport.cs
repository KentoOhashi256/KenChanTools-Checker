using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace KenChanTools.Checker
{
    /// <summary>1回の実行で回したチェック全部の結果。AI 用のファイルにそのまま書く。</summary>
    [Serializable]
    public sealed class RunReport
    {
        /// <summary>この形の版。形を変えたら上げる。</summary>
        public int formatVersion = 1;
        /// <summary>pr / push / editor / ai</summary>
        public string trigger = "";
        public string branch = "";
        /// <summary>ISO 8601（UTC）。</summary>
        public string finishedAt = "";
        public double seconds;
        /// <summary>0 = 通った / 1 = 落ちた / 2 = 動かせなかった。</summary>
        public int exitCode;
        public string summary = "";
        public List<CheckResult> results = new List<CheckResult>();

        public void Finish(DateTime finishedUtc, double seconds)
        {
            finishedAt = finishedUtc.ToString("o");
            this.seconds = Math.Round(seconds, 1);
            exitCode = Verdict.ExitCode(results);
            summary = Verdict.Summary(results);
        }

        /// <summary>人と AI が読む短い文。</summary>
        public string ToText()
        {
            var sb = new StringBuilder();
            sb.AppendLine("KenChanTools Checker: " + summary);
            foreach (var r in results)
            {
                sb.Append(Verdict.Mark(r.Status)).Append(' ').Append(r.name).Append(" … ").AppendLine(r.summary);
                foreach (var d in r.details)
                {
                    sb.Append("    ").Append(d.title);
                    if (!string.IsNullOrEmpty(d.path)) sb.Append(" (").Append(d.path).Append(d.line > 0 ? ":" + d.line : "").Append(')');
                    if (!string.IsNullOrEmpty(d.message)) sb.Append(" … ").Append(d.message);
                    sb.AppendLine();
                }
                if (r.detailCount > r.details.Count) sb.Append("    ほか ").Append(r.detailCount - r.details.Count).AppendLine(" 件");
            }
            return sb.ToString();
        }
    }

    public static class Verdict
    {
        /// <summary>
        /// 終わりの番号。落ちた物が1つでもあれば 1（確かな失敗を先に知らせる）、
        /// 落ちた物が無く動かせなかった物があれば 2、ほかは 0。回していない物は数えない。
        /// </summary>
        public static int ExitCode(IEnumerable<CheckResult> results)
        {
            var list = results.ToList();
            if (list.Any(r => r.Status == CheckStatus.Failed)) return 1;
            if (list.Any(r => r.Status == CheckStatus.CouldNotRun)) return 2;
            return 0;
        }

        public static string Summary(IEnumerable<CheckResult> results)
        {
            var list = results.ToList();
            var ran = list.Where(r => r.Status != CheckStatus.Skipped).ToList();
            if (ran.Count == 0) return "回したチェックはありません";
            var failed = ran.Count(r => r.Status == CheckStatus.Failed);
            var couldNot = ran.Count(r => r.Status == CheckStatus.CouldNotRun);
            if (failed == 0 && couldNot == 0) return ran.Count + "つとも通った";
            var parts = new List<string>();
            if (failed > 0) parts.Add(failed + "つ落ちた");
            if (couldNot > 0) parts.Add(couldNot + "つ動かせなかった");
            return ran.Count + "つ中 " + string.Join("・", parts);
        }

        public static string Mark(CheckStatus s)
        {
            switch (s)
            {
                case CheckStatus.Passed: return "✓";
                case CheckStatus.Failed: return "✗";
                case CheckStatus.CouldNotRun: return "!";
                default: return "－";
            }
        }
    }
}
