using System;
using UnityEditor;
using UnityEngine;

namespace KenChanTools.Checker
{
    /// <summary>
    /// 画面なしの起動の入口。外側のスクリプトが
    /// <c>Unity -batchmode -projectPath … -executeMethod KenChanTools.Checker.BatchEntry.Run -kctTrigger ai -kctBranch main -kctResult …</c>
    /// の形で呼ぶ。-quit は付けない（チェックが終わったら自分で閉じる）。
    /// </summary>
    public static class BatchEntry
    {
        public static void Run()
        {
            var trigger = Arg("-kctTrigger") ?? Triggers.Ai;
            var branch = Arg("-kctBranch") ?? "";
            var resultPath = Arg("-kctResult");
            var settingsPath = Arg("-kctSettings");
            try
            {
                if (!Triggers.IsKnown(trigger)) throw new ArgumentException("きっかけ（-kctTrigger）が分からない: " + trigger);
                var settings = string.IsNullOrEmpty(settingsPath) ? SettingsStore.Load() : SettingsStore.LoadFrom(settingsPath);
                var context = new CheckContext { Trigger = trigger, IsBatch = true, ReportProgress = text => { } };
                CheckRunner.Start(context, branch, settings, report =>
                {
                    ReportStore.Write(report, resultPath);
                    Debug.Log("[KenChanTools Checker] " + report.summary);
                    EditorApplication.Exit(report.exitCode);
                });
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                var report = new RunReport { trigger = trigger, branch = branch };
                foreach (var check in CheckCatalog.All)
                    report.results.Add(CheckResult.Create(check.Id, check.Name, CheckStatus.CouldNotRun, "Checker が始められなかった: " + e.Message));
                report.Finish(DateTime.UtcNow, 0);
                try { ReportStore.Write(report, resultPath); } catch (Exception) { }
                EditorApplication.Exit(2);
            }
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
