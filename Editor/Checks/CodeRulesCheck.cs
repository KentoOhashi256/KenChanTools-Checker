using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace KenChanTools.Checker
{
    /// <summary>
    /// コードの規則: コンパイルエラーと、使ってはいけない命令（決まったこと 8）。
    /// Unity に入っているコンパイラーで、プロジェクトのコードを一時フォルダにコンパイルし直して集める（段0の 0-4）。
    /// こうすると、Unity がコンパイルを省いた2回目以降の起動でも違反を拾える。
    /// 画面なしの起動でコンパイルエラーがあるときは、Unity がここまで来ないので、外側のスクリプトが拾う。
    /// </summary>
    sealed class CodeRulesCheck : ICheck
    {
        public const string CheckId = "code-rules";
        public const string AnalyzerFile = "Analyzers/KenChanTools.Checker.BannedApi.dll";
        public string Id => CheckId;
        public string Name => "コードの規則";
        public string Description => "コンパイルエラーと、一覧に書いた「使ってはいけない命令」が無いかを見ます。";

        public void Run(CheckContext context, Action<CheckResult> done)
        {
            context.ReportProgress("コードを調べている");
            List<Job> jobs;
            string dotnet, csc;
            try
            {
                (dotnet, csc) = FindCompiler();
                jobs = PrepareJobs();
            }
            catch (Exception e)
            {
                done(CheckResult.Create(Id, Name, CheckStatus.CouldNotRun, "コンパイラーを用意できなかった: " + e.Message));
                return;
            }

            var unityFailed = EditorUtility.scriptCompilationFailed;
            var root = ProjectPaths.Root;
            string error = null;
            var thread = new Thread(() =>
            {
                try { foreach (var job in jobs) job.Output = Compile(dotnet, csc, job.RspPath, root); }
                catch (Exception e) { error = e.Message; }
            }) { IsBackground = true };
            thread.Start();

            void Poll()
            {
                if (thread.IsAlive) return;
                EditorApplication.update -= Poll;
                if (error != null)
                {
                    done(CheckResult.Create(Id, Name, CheckStatus.CouldNotRun, "コンパイラーを動かせなかった: " + error));
                    return;
                }
                var problems = TextParsers.CollectProblems(jobs.SelectMany(j => j.Output.Split('\n')));
                // Unity のコンパイルが通っているのにここでエラーが出るのは、コンパイルし直しの組み立ての違い。違反だけを見る。
                var errors = problems.Where(p => p.Severity == "error").ToList();
                if (!unityFailed && errors.Count > 0)
                {
                    foreach (var e in errors.Take(5)) UnityEngine.Debug.LogWarning("[KenChanTools Checker] コンパイルし直しで出たエラー（違反の点検には使わない）: " + e.Path + "(" + e.Line + "): " + e.Code + " " + e.Message);
                    problems = problems.Where(p => p.Severity != "error").ToList();
                    errors.Clear();
                }
                var banned = problems.Where(p => p.Code.StartsWith("KCT", StringComparison.Ordinal)).ToList();
                var details = errors.Select(p => new CheckDetail("コンパイルエラー " + p.Code, p.Message, p.Path, p.Line))
                    .Concat(banned.Select(p => new CheckDetail("使ってはいけない命令", p.Message, p.Path, p.Line)))
                    .ToList();
                if (details.Count == 0) { done(CheckResult.Create(Id, Name, CheckStatus.Passed, "問題なし")); return; }
                var parts = new List<string>();
                if (errors.Count > 0) parts.Add("コンパイルエラー " + errors.Count + "件");
                if (banned.Count > 0) parts.Add("使ってはいけない命令 " + banned.Count + "件");
                done(CheckResult.Create(Id, Name, CheckStatus.Failed, string.Join("・", parts), details));
            }
            EditorApplication.update += Poll;
        }

        sealed class Job
        {
            public string Name;
            public string RspPath;
            public string Output = "";
        }

        static (string dotnet, string csc) FindCompiler()
        {
            var contents = EditorApplication.applicationContentsPath;
            var exe = Application.platform == RuntimePlatform.WindowsEditor ? "dotnet.exe" : "dotnet";
            // Windows は Editor/Data のすぐ下、Mac は Unity.app/Contents/Resources/Scripting の下にある
            var root = contents;
            var mac = Path.Combine(contents, "Resources", "Scripting");
            if (!File.Exists(Path.Combine(root, "NetCoreRuntime", exe)) && File.Exists(Path.Combine(mac, "NetCoreRuntime", exe))) root = mac;
            var dotnet = Path.Combine(root, "NetCoreRuntime", exe);
            var csc = Path.Combine(root, "DotNetSdkRoslyn", "csc.dll");
            if (!File.Exists(dotnet)) throw new FileNotFoundException("Unity の中に dotnet が見つからない: " + dotnet);
            if (!File.Exists(csc)) throw new FileNotFoundException("Unity の中に csc.dll が見つからない: " + csc);
            return (dotnet, csc);
        }

        static List<Job> PrepareJobs()
        {
            var root = ProjectPaths.Root;
            var work = Path.Combine(root, ProjectPaths.ExchangeDir, "compile");
            if (Directory.Exists(work)) Directory.Delete(work, true);
            Directory.CreateDirectory(work);

            // 点検の部品は、Unity が渡す「…UnityAdditionalFile.txt」の中身（プロジェクトの場所）から一覧を読む。
            var additional = Path.Combine(work, "Project.UnityAdditionalFile.txt");
            File.WriteAllText(additional, root);
            var analyzer = Path.Combine(ProjectPaths.PackageRoot, AnalyzerFile);
            // Windows は Editor/Data/Tools の下、Mac は Unity.app/Contents/Resources の下にある
            var generatorsDir = Path.Combine(EditorApplication.applicationContentsPath, "Tools", "BuildPipeline", "Unity.SourceGenerators");
            var macGenerators = Path.Combine(EditorApplication.applicationContentsPath, "Resources", "BuildPipeline", "Unity.SourceGenerators");
            if (!Directory.Exists(generatorsDir) && Directory.Exists(macGenerators)) generatorsDir = macGenerators;
            var generators = Directory.Exists(generatorsDir) ? Directory.GetFiles(generatorsDir, "*.dll") : new string[0];

            var jobs = new List<Job>();
            foreach (var asm in ProjectPaths.ProjectOwnedEditorAssemblies())
            {
                var rsp = new StringBuilder();
                rsp.AppendLine("-target:library").AppendLine("-nologo").AppendLine("-utf8output").AppendLine("-preferreduilang:en-US");
                rsp.AppendLine("-out:\"" + Path.Combine(work, asm.name + ".dll") + "\"");
                var lang = asm.compilerOptions.LanguageVersion;
                rsp.AppendLine("-langversion:" + (string.IsNullOrEmpty(lang) ? "9.0" : lang));
                if (asm.compilerOptions.AllowUnsafeCode) rsp.AppendLine("-unsafe");
                foreach (var d in asm.defines) rsp.AppendLine("-define:" + d);
                foreach (var r in asm.allReferences) rsp.AppendLine("-r:\"" + r + "\"");
                foreach (var g in generators) rsp.AppendLine("-analyzer:\"" + g + "\"");
                if (File.Exists(analyzer)) rsp.AppendLine("-analyzer:\"" + analyzer + "\"");
                rsp.AppendLine("-additionalfile:\"" + additional + "\"");
                foreach (var s in asm.sourceFiles) rsp.AppendLine("\"" + s + "\"");
                var rspPath = Path.Combine(work, asm.name + ".rsp");
                File.WriteAllText(rspPath, rsp.ToString(), new UTF8Encoding(false));
                jobs.Add(new Job { Name = asm.name, RspPath = rspPath });
            }
            return jobs;
        }

        static string Compile(string dotnet, string csc, string rspPath, string root)
        {
            var psi = new ProcessStartInfo(dotnet, "\"" + csc + "\" @\"" + rspPath + "\"")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = root,
                CreateNoWindow = true,
            };
            using (var p = Process.Start(psi))
            {
                var errTask = p.StandardError.ReadToEndAsync();
                var output = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                return output + "\n" + errTask.Result;
            }
        }
    }
}
