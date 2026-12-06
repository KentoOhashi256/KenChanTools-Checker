using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace KenChanTools.Checker
{
    /// <summary>きっかけ。設定のファイルには文字で書く。</summary>
    public static class Triggers
    {
        public const string PullRequest = "pr";
        public const string Push = "push";
        public const string Editor = "editor";
        public const string Ai = "ai";

        public static readonly string[] All = { PullRequest, Push, Editor, Ai };

        public static string Label(string trigger)
        {
            switch (trigger)
            {
                case PullRequest: return "PR が来たら";
                case Push: return "push されたら";
                case Editor: return "Editor から";
                case Ai: return "AI から";
                default: return trigger;
            }
        }

        public static bool IsKnown(string trigger) => Array.IndexOf(All, trigger) >= 0;
    }

    /// <summary>「いつ回すか」の1行。ブランチ／きっかけ／チェック。</summary>
    [Serializable]
    public sealed class ScheduleRow
    {
        /// <summary>ブランチの名前。「*」はどれでも。「release/*」のように * を使える。</summary>
        public string branch = "*";
        public string trigger = Triggers.PullRequest;
        /// <summary>true なら全部のチェック。false なら checks に書いた物。</summary>
        public bool allChecks = true;
        public List<string> checks = new List<string>();

        public ScheduleRow() { }

        public ScheduleRow(string branch, string trigger)
        {
            this.branch = branch;
            this.trigger = trigger;
        }

        public bool Matches(string trigger, string branch)
        {
            if (this.trigger != trigger) return false;
            return BranchPattern.Matches(this.branch, branch);
        }
    }

    /// <summary>「いつ回すか」の設定全部。プロジェクトにコミットする。</summary>
    [Serializable]
    public sealed class ScheduleSettings
    {
        public int formatVersion = 1;
        public List<ScheduleRow> rows = new List<ScheduleRow>();

        /// <summary>最初から入っている行: PR・Editor・AI で、それぞれ全部。push の行は入れない。</summary>
        public static ScheduleSettings CreateDefault()
        {
            var s = new ScheduleSettings();
            s.rows.Add(new ScheduleRow("*", Triggers.PullRequest));
            s.rows.Add(new ScheduleRow("*", Triggers.Editor));
            s.rows.Add(new ScheduleRow("*", Triggers.Ai));
            return s;
        }

        /// <summary>
        /// このきっかけとブランチで回すチェックの ID を、allIds の順で返す。
        /// 当てはまる行が無ければ空。
        /// </summary>
        public List<string> Resolve(string trigger, string branch, IReadOnlyList<string> allIds)
        {
            var chosen = new HashSet<string>();
            foreach (var row in rows ?? new List<ScheduleRow>())
            {
                if (row == null || !row.Matches(trigger, branch ?? "")) continue;
                if (row.allChecks) { foreach (var id in allIds) chosen.Add(id); }
                else if (row.checks != null) { foreach (var id in row.checks) chosen.Add(id); }
            }
            return allIds.Where(chosen.Contains).ToList();
        }
    }

    public static class BranchPattern
    {
        public static bool Matches(string pattern, string branch)
        {
            if (string.IsNullOrEmpty(pattern) || pattern == "*") return true;
            if (branch == null) return false;
            if (pattern.IndexOf('*') < 0) return string.Equals(pattern, branch, StringComparison.Ordinal);
            var regex = "^" + string.Join(".*", pattern.Split('*').Select(Regex.Escape)) + "$";
            return Regex.IsMatch(branch, regex);
        }
    }
}
