using System;
using System.Collections.Generic;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace KenChanTools.Checker
{
    /// <summary>EditMode テスト。Unity の中から Test Runner の仕組みで回す（段0の 0-3）。</summary>
    sealed class EditModeCheck : ICheck
    {
        public const string CheckId = "editmode";
        public string Id => CheckId;
        public string Name => "EditMode テスト";
        public string Description => "ゲームを動かさずに回すテスト（EditMode）を、全部回します。";

        public void Run(CheckContext context, Action<CheckResult> done)
        {
            var hasTestCode = ProjectPaths.HasEditModeTestCode();
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            var collector = new Collector(ProjectPaths.Root, context);
            collector.Finished = result =>
            {
                api.UnregisterCallbacks(collector);
                UnityEngine.Object.DestroyImmediate(api);
                var (status, summary) = EditModeVerdict.Decide(hasTestCode, result.total, result.passed, result.failed, result.skipped);
                done(CheckResult.Create(Id, Name, status, summary, collector.Failures));
            };
            api.RegisterCallbacks(collector);
            context.ReportProgress("EditMode テストを回している");
            api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode }));
        }

        sealed class Collector : ICallbacks
        {
            readonly string root;
            readonly CheckContext context;
            public readonly List<CheckDetail> Failures = new List<CheckDetail>();
            public Action<(int total, int passed, int failed, int skipped)> Finished;
            int ran;

            public Collector(string root, CheckContext context)
            {
                this.root = root;
                this.context = context;
            }

            public void RunStarted(ITestAdaptor testsToRun) { }

            public void RunFinished(ITestResultAdaptor result)
            {
                var total = result.PassCount + result.FailCount + result.SkipCount + result.InconclusiveCount;
                Finished?.Invoke((total, result.PassCount, result.FailCount, result.SkipCount + result.InconclusiveCount));
                Finished = null;
            }

            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result)
            {
                if (result.HasChildren) return;
                ran++;
                context.ReportProgress("EditMode テストを回している（" + ran + "件目）");
                if (result.TestStatus != TestStatus.Failed) return;
                var (path, line) = TextParsers.FirstProjectFrame(result.StackTrace, root);
                var message = TextParsers.FirstLine(result.Message);
                Failures.Add(new CheckDetail(result.Test.FullName, message, path ?? "", line));
            }
        }
    }
}
