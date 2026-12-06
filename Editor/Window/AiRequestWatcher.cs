using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace KenChanTools.Checker
{
    /// <summary>
    /// 開いている Editor が、外側のスクリプト（AI 用のコマンド）からの頼みを受けて回す（段0の 0-5）。
    /// Temp/KenChanToolsChecker/ に、Editor は「生きている」の印を1秒ごとに書き、頼みのファイルを見張る。
    /// 頼みが来たら、先にコードとアセットを読み直してから回す（古いコードで回さない）。
    /// </summary>
    [InitializeOnLoad]
    static class AiRequestWatcher
    {
        public const string AliveFile = "editor.alive";
        public const string RequestFile = "request.txt";
        public const string DoneFile = "done.txt";
        static double next;

        static AiRequestWatcher()
        {
            if (Application.isBatchMode) return;
            EditorApplication.update += Tick;
        }

        static string Dir => ProjectPaths.Abs(ProjectPaths.ExchangeDir);

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + 1.0;
            try
            {
                Directory.CreateDirectory(Dir);
                // 外のスクリプト（sh）が比べやすいよう、1970年からの秒で書く
                File.WriteAllText(Path.Combine(Dir, AliveFile), DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString());
                var requestPath = Path.Combine(Dir, RequestFile);
                if (!File.Exists(requestPath)) return;
                var lines = File.ReadAllLines(requestPath);
                // 1行目: 頼みの ID、2行目: きっかけ、3行目: ブランチ、4行目: 状態
                if (lines.Length < 3) return;
                var id = lines[0].Trim();
                var trigger = lines[1].Trim();
                var branch = lines[2].Trim();
                var state = lines.Length >= 4 ? lines[3].Trim() : "new";
                switch (state)
                {
                    case "new":
                        Write(requestPath, id, trigger, branch, "refreshing");
                        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                        break;
                    case "refreshing":
                    case "running": // 回している途中で読み直しが起きたら、やり直す
                        if (EditorApplication.isCompiling || EditorApplication.isUpdating || CheckRunner.IsRunning) return;
                        if (EditorApplication.isPlayingOrWillChangePlaymode)
                        {
                            Finish(requestPath, id, "Editor が再生中なので回せない");
                            return;
                        }
                        var unsaved = OpenScenes.Unsaved();
                        if (unsaved.Count > 0)
                        {
                            // 保存は人に任せる。勝手に保存も、捨てもしない
                            Finish(requestPath, id, "Editor に保存していないシーンがあるので回せない（" + OpenScenes.Names(unsaved).Replace("\n", "・") + "）。保存してから、もう1度頼む");
                            return;
                        }
                        Write(requestPath, id, trigger, branch, "running");
                        var context = new CheckContext { Trigger = Triggers.IsKnown(trigger) ? trigger : Triggers.Ai, IsBatch = false, ReportProgress = _ => { } };
                        CheckRunner.Start(context, branch, SettingsStore.Load(), report =>
                        {
                            ReportStore.Write(report);
                            CheckerWindow.RefreshOpenWindows();
                            Finish(requestPath, id, "");
                        });
                        break;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[KenChanTools Checker] AI からの頼みを受けられなかった: " + e.Message);
            }
        }

        static void Write(string path, string id, string trigger, string branch, string state) =>
            File.WriteAllText(path, id + "\n" + trigger + "\n" + branch + "\n" + state + "\n");

        static void Finish(string requestPath, string id, string error)
        {
            File.Delete(requestPath);
            File.WriteAllText(Path.Combine(Dir, DoneFile), id + "\n" + error + "\n");
        }
    }
}
