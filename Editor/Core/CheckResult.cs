using System;
using System.Collections.Generic;

namespace KenChanTools.Checker
{
    /// <summary>1つのチェックの状態。</summary>
    public enum CheckStatus
    {
        /// <summary>通った。</summary>
        Passed,
        /// <summary>落ちた。</summary>
        Failed,
        /// <summary>合否が出なかった（ライセンス・時間切れ・コンパイルエラーなど）。</summary>
        CouldNotRun,
        /// <summary>設定で外したので回していない。</summary>
        Skipped,
    }

    /// <summary>詳しい行1つ。場所（ファイルと行、またはアセット）と文1つ。</summary>
    [Serializable]
    public sealed class CheckDetail
    {
        /// <summary>何についての行か（テストの名前・GameObject の場所など）。</summary>
        public string title = "";
        /// <summary>理由の文1つ。</summary>
        public string message = "";
        /// <summary>プロジェクトからのファイルの場所。無ければ空。</summary>
        public string path = "";
        /// <summary>行番号。無ければ 0。</summary>
        public int line;

        public CheckDetail() { }

        public CheckDetail(string title, string message, string path = "", int line = 0)
        {
            this.title = title ?? "";
            this.message = message ?? "";
            this.path = path ?? "";
            this.line = line;
        }
    }

    /// <summary>1つのチェックの結果。状態・一言の要約・詳しい行。</summary>
    [Serializable]
    public sealed class CheckResult
    {
        public string id = "";
        public string name = "";
        /// <summary>passed / failed / could_not_run / skipped（AI が読みやすいよう文字で持つ）。</summary>
        public string status = "";
        public string summary = "";
        /// <summary>詳しい行の、全部の数（details は多いと切り詰める）。</summary>
        public int detailCount;
        public List<CheckDetail> details = new List<CheckDetail>();

        public const int MaxDetails = 50;

        public CheckStatus Status
        {
            get => StatusText.Parse(status);
            set => status = StatusText.ToText(value);
        }

        public static CheckResult Create(string id, string name, CheckStatus status, string summary, IEnumerable<CheckDetail> details = null)
        {
            var r = new CheckResult { id = id, name = name, Status = status, summary = summary ?? "" };
            if (details != null)
            {
                foreach (var d in details)
                {
                    r.detailCount++;
                    if (r.details.Count < MaxDetails) r.details.Add(d);
                }
            }
            return r;
        }
    }

    public static class StatusText
    {
        public static string ToText(CheckStatus s)
        {
            switch (s)
            {
                case CheckStatus.Passed: return "passed";
                case CheckStatus.Failed: return "failed";
                case CheckStatus.CouldNotRun: return "could_not_run";
                default: return "skipped";
            }
        }

        public static CheckStatus Parse(string s)
        {
            switch (s)
            {
                case "passed": return CheckStatus.Passed;
                case "failed": return CheckStatus.Failed;
                case "could_not_run": return CheckStatus.CouldNotRun;
                default: return CheckStatus.Skipped;
            }
        }

        /// <summary>人に見せる言葉。</summary>
        public static string Label(CheckStatus s)
        {
            switch (s)
            {
                case CheckStatus.Passed: return "通った";
                case CheckStatus.Failed: return "落ちた";
                case CheckStatus.CouldNotRun: return "動かせなかった";
                default: return "回していない";
            }
        }
    }
}
