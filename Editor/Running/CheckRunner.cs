using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace KenChanTools.Checker
{
    /// <summary>選んだチェックを順に回し、1つの結果にまとめる。設定で外したチェックは「回していない」にする。</summary>
    sealed class CheckRunner
    {
        public static bool IsRunning { get; private set; }

        readonly CheckContext context;
        readonly List<string> toRun;
        readonly RunReport report;
        readonly Action<RunReport> finished;
        readonly Stopwatch watch = new Stopwatch();
        int index;

        CheckRunner(CheckContext context, List<string> toRun, string branch, Action<RunReport> finished)
        {
            this.context = context;
            this.toRun = toRun;
            this.finished = finished;
            report = new RunReport { trigger = context.Trigger, branch = branch ?? "" };
        }

        /// <summary>設定（いつ回すか）で選ばれたチェックを回す。</summary>
        public static void Start(CheckContext context, string branch, ScheduleSettings settings, Action<RunReport> finished)
        {
            var ids = settings.Resolve(context.Trigger, branch ?? "", CheckCatalog.AllIds);
            new CheckRunner(context, ids, branch, finished).Begin();
        }

        void Begin()
        {
            IsRunning = true;
            watch.Start();
            Next();
        }

        void Next()
        {
            while (index < CheckCatalog.All.Count)
            {
                var check = CheckCatalog.All[index++];
                if (!toRun.Contains(check.Id))
                {
                    report.results.Add(CheckResult.Create(check.Id, check.Name, CheckStatus.Skipped, "回していない（設定で外した）"));
                    continue;
                }
                // コンパイルエラーがあると、ほかのチェックは古いコードで回ってしまう。コードの規則だけが場所を知らせる
                if (check.Id != CodeRulesCheck.CheckId && UnityEditor.EditorUtility.scriptCompilationFailed)
                {
                    report.results.Add(CheckResult.Create(check.Id, check.Name, CheckStatus.CouldNotRun, "動かせなかった（コンパイルエラー）"));
                    continue;
                }
                var position = toRun.IndexOf(check.Id) + 1;
                var inner = context.ReportProgress;
                var stepContext = new CheckContext
                {
                    Trigger = context.Trigger,
                    IsBatch = context.IsBatch,
                    ReportProgress = text => inner("（" + position + "/" + toRun.Count + " " + check.Name + "）" + text),
                };
                stepContext.ReportProgress("");
                var called = false;
                try
                {
                    check.Run(stepContext, result =>
                    {
                        if (called) return;
                        called = true;
                        report.results.Add(result);
                        Next();
                    });
                }
                catch (Exception e)
                {
                    if (called) return;
                    called = true;
                    UnityEngine.Debug.LogException(e);
                    report.results.Add(CheckResult.Create(check.Id, check.Name, CheckStatus.CouldNotRun, "途中で止まった: " + e.Message));
                    continue;
                }
                return; // 結果が来たら Next が続きを回す
            }
            watch.Stop();
            report.Finish(DateTime.UtcNow, watch.Elapsed.TotalSeconds);
            IsRunning = false;
            finished(report);
        }
    }
}
