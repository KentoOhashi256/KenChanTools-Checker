using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;

namespace KenChanTools.Checker
{
    /// <summary>「KenChanTools > Checker」のウィンドウ。チェック／いつ回すか／準備 の3つのタブ。</summary>
    sealed class CheckerWindow : EditorWindow
    {
        static readonly string[] TabNames = { "チェック", "いつ回すか", "準備" };
        static readonly Color Green = new Color(0.30f, 0.69f, 0.31f);
        static readonly Color Red = new Color(0.88f, 0.32f, 0.32f);
        static readonly Color Orange = new Color(0.95f, 0.62f, 0.20f);
        static readonly Color Gray = new Color(0.55f, 0.55f, 0.55f);
        static readonly Color Accent = new Color(0.23f, 0.47f, 0.73f);

        [SerializeField] int tab;
        [SerializeField] List<string> expanded = new List<string>();
        RunReport report;
        ScheduleSettings settings;
        string progress = "";
        Vector2 scroll;
        GUIStyle bigButton, mark, rowName, rowSummary, link, help, detailText;

        [MenuItem("KenChanTools/Checker", priority = 20)]
        public static void Open()
        {
            var w = GetWindow<CheckerWindow>();
            w.titleContent = new GUIContent("KenChanTools Checker");
            w.minSize = new Vector2(420, 260);
            w.Show();
        }

        /// <summary>AI からの頼みで回した結果を、開いているウィンドウに出す。</summary>
        public static void RefreshOpenWindows()
        {
            foreach (var w in Resources.FindObjectsOfTypeAll<CheckerWindow>())
            {
                w.report = ReportStore.ReadLast();
                w.Repaint();
            }
        }

        void OnFocus()
        {
            if (!CheckRunner.IsRunning) report = ReportStore.ReadLast() ?? report;
            settings = SettingsStore.Load();
        }

        void OnEnable()
        {
            report = ReportStore.ReadLast();
            settings = SettingsStore.Load();
        }

        void Styles()
        {
            if (bigButton != null) return;
            bigButton = new GUIStyle(GUI.skin.button) { fontSize = 14, fontStyle = FontStyle.Bold, fixedHeight = 34, padding = new RectOffset(18, 18, 6, 6) };
            mark = new GUIStyle(EditorStyles.boldLabel) { fontSize = 15, alignment = TextAnchor.MiddleCenter, fixedWidth = 22 };
            rowName = new GUIStyle(EditorStyles.label) { fontSize = 13 };
            rowSummary = new GUIStyle(EditorStyles.label) { fontSize = 12, alignment = TextAnchor.MiddleRight };
            link = new GUIStyle(EditorStyles.label) { normal = { textColor = new Color(0.45f, 0.68f, 0.98f) }, hover = { textColor = new Color(0.6f, 0.8f, 1f) }, wordWrap = true };
            help = new GUIStyle(EditorStyles.wordWrappedMiniLabel) { fontSize = 11, normal = { textColor = Gray } };
            detailText = new GUIStyle(EditorStyles.wordWrappedLabel) { normal = { textColor = new Color(0.78f, 0.78f, 0.78f) } };
        }

        void OnGUI()
        {
            Styles();
            EditorGUILayout.Space(4);
            tab = GUILayout.Toolbar(tab, TabNames, GUILayout.Height(26));
            EditorGUILayout.Space(8);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            switch (tab)
            {
                case 0: DrawCheckTab(); break;
                case 1: DrawScheduleTab(); break;
                default: DrawSetupTab(); break;
            }
            EditorGUILayout.EndScrollView();
        }

        // ── チェック ─────────────────────────────────────────

        void DrawCheckTab()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                var running = CheckRunner.IsRunning;
                using (new EditorGUI.DisabledScope(running || EditorApplication.isCompiling || EditorApplication.isPlaying))
                {
                    var old = GUI.backgroundColor;
                    GUI.backgroundColor = Accent;
                    var label = running ? "回している…" + progress : "チェックする";
                    // ダイアログと保存は、画面を描いている途中ではなく、描き終わった後に行う
                    if (GUILayout.Button(label, bigButton, GUILayout.MinWidth(160), GUILayout.ExpandWidth(running))) EditorApplication.delayCall += StartRun;
                    GUI.backgroundColor = old;
                }
                if (!running && report != null)
                {
                    GUILayout.Space(10);
                    GUILayout.Label(report.summary + "・" + When(report), EditorStyles.label, GUILayout.Height(34));
                }
                GUILayout.FlexibleSpace();
            }
            if (EditorApplication.isPlaying) EditorGUILayout.LabelField("再生中は回せません。", help);
            EditorGUILayout.Space(8);

            if (report == null)
            {
                EditorGUILayout.LabelField("「チェックする」を押すと、コードの規則・EditMode テスト・参照切れ・シーン一覧を回します。", help);
                return;
            }
            foreach (var r in report.results) DrawResult(r);
        }

        void DrawResult(CheckResult r)
        {
            Line();
            var hasDetails = r.details != null && r.details.Count > 0;
            var isOpen = hasDetails && (expanded.Contains(r.id) || (r.Status == CheckStatus.Failed && !expanded.Contains("-" + r.id)));
            using (new EditorGUILayout.HorizontalScope(GUILayout.Height(26)))
            {
                if (hasDetails)
                {
                    if (GUILayout.Button(isOpen ? "▼" : "▶", EditorStyles.label, GUILayout.Width(16), GUILayout.Height(24))) Toggle(r, !isOpen);
                }
                else GUILayout.Space(16);
                var (text, color) = MarkOf(r.Status);
                var old = GUI.contentColor;
                GUI.contentColor = color;
                GUILayout.Label(text, mark, GUILayout.Height(24));
                GUI.contentColor = old;
                GUILayout.Label(r.name, rowName, GUILayout.Height(24));
                GUILayout.FlexibleSpace();
                var summaryStyle = r.Status == CheckStatus.Skipped ? new GUIStyle(rowSummary) { normal = { textColor = Gray } } : rowSummary;
                GUILayout.Label(r.summary, summaryStyle, GUILayout.Height(24));
            }
            if (!isOpen) return;
            using (new EditorGUILayout.VerticalScope())
            {
                foreach (var d in r.details) DrawDetail(d);
                if (r.detailCount > r.details.Count)
                    EditorGUILayout.LabelField("ほか " + (r.detailCount - r.details.Count) + " 件（全部は Logs/KenChanToolsChecker/result.json）", help);
                EditorGUILayout.Space(4);
            }
        }

        void Toggle(CheckResult r, bool open)
        {
            expanded.Remove(r.id);
            expanded.Remove("-" + r.id);
            if (r.Status == CheckStatus.Failed) { if (!open) expanded.Add("-" + r.id); }
            else if (open) expanded.Add(r.id);
        }

        void DrawDetail(CheckDetail d)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(52);
                using (new EditorGUILayout.VerticalScope())
                {
                    var canOpen = !string.IsNullOrEmpty(d.path);
                    var title = new GUIContent(d.title, canOpen ? d.path + (d.line > 0 ? ":" + d.line : "") : null);
                    if (canOpen)
                    {
                        var rect = GUILayoutUtility.GetRect(title, link);
                        EditorGUIUtility.AddCursorRect(rect, MouseCursor.Link);
                        if (GUI.Button(rect, title, link)) OpenLocation(d);
                    }
                    else GUILayout.Label(title, EditorStyles.wordWrappedLabel);
                    if (!string.IsNullOrEmpty(d.message)) GUILayout.Label(d.message, detailText);
                }
            }
            EditorGUILayout.Space(2);
        }

        static void OpenLocation(CheckDetail d)
        {
            var path = d.path.Replace('\\', '/');
            if (path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                var script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                if (script != null) { AssetDatabase.OpenAsset(script, Math.Max(d.line, 1)); return; }
                InternalEditorUtility.OpenFileAtLineExternal(ProjectPaths.Abs(path), Math.Max(d.line, 1));
                return;
            }
            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset != null) { Selection.activeObject = asset; EditorGUIUtility.PingObject(asset); }
            else if (path.StartsWith("ProjectSettings/", StringComparison.Ordinal)) SettingsService.OpenProjectSettings("Project/Build Profiles");
        }

        void StartRun()
        {
            if (CheckRunner.IsRunning || EditorApplication.isCompiling || EditorApplication.isPlaying) return;
            if (!SaveScenesFirst()) return;
            AssetDatabase.SaveAssets();
            progress = "";
            var context = new CheckContext
            {
                Trigger = Triggers.Editor,
                IsBatch = false,
                ReportProgress = text => { progress = text; Repaint(); },
            };
            CheckRunner.Start(context, GitInfo.CurrentBranch(), SettingsStore.Load(), r =>
            {
                ReportStore.Write(r);
                report = r;
                expanded.Clear();
                Repaint();
            });
        }

        /// <summary>保存してよいかを聞く。Checker 自身の試験では、人の代わりに答える物に差し替える。</summary>
        internal static Func<string, bool> AskSave = message =>
            EditorUtility.DisplayDialog("KenChanTools Checker", message, "保存して回す", "やめる");

        /// <summary>保存していないシーンがあれば、保存してよいかを聞いて保存する。やめたときは false。</summary>
        static bool SaveScenesFirst()
        {
            var unsaved = OpenScenes.Unsaved();
            if (unsaved.Count == 0) return true;
            var ok = AskSave("保存していないシーンがあります。\n" + OpenScenes.Names(unsaved) +
                "\n\nテストを回すとシーンが読み直されて、保存していない変更が消えます。先に保存してから回します。");
            if (!ok) return false;
            EditorSceneManager.SaveOpenScenes();
            return OpenScenes.Unsaved().Count == 0; // 名前のないシーンの保存をやめたときなど
        }

        static string When(RunReport r)
        {
            if (!DateTime.TryParse(r.finishedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t)) return "";
            return t.ToLocalTime().ToString("MM/dd HH:mm") + "（" + Math.Round(r.seconds) + "秒）";
        }

        static (string, Color) MarkOf(CheckStatus s)
        {
            switch (s)
            {
                case CheckStatus.Passed: return ("✓", Green);
                case CheckStatus.Failed: return ("✗", Red);
                case CheckStatus.CouldNotRun: return ("!", Orange);
                default: return ("－", Gray);
            }
        }

        static void Line()
        {
            var rect = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(rect, new Color(0, 0, 0, 0.25f));
        }

        // ── いつ回すか ───────────────────────────────────────

        static readonly string[] TriggerLabels = Triggers.All.Select(Triggers.Label).ToArray();

        void DrawScheduleTab()
        {
            EditorGUILayout.LabelField("行に当てはまるときだけ、選んだチェックを回します。設定はプロジェクトにコミットされます。PR では、マージ先のブランチの設定を使います。", help);
            EditorGUILayout.Space(6);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("ブランチ", EditorStyles.boldLabel, GUILayout.Width(140));
                GUILayout.Label("きっかけ", EditorStyles.boldLabel, GUILayout.Width(130));
                GUILayout.Label("チェック", EditorStyles.boldLabel);
            }
            var changed = false;
            ScheduleRow remove = null;
            foreach (var row in settings.rows)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    var branch = PlaceholderField(row.branch == "*" ? "" : row.branch, "どれでも", GUILayout.Width(140));
                    var newBranch = string.IsNullOrWhiteSpace(branch) ? "*" : branch.Trim();
                    if (newBranch != row.branch) { row.branch = newBranch; changed = true; }

                    var ti = Math.Max(0, Array.IndexOf(Triggers.All, row.trigger));
                    var nt = EditorGUILayout.Popup(ti, TriggerLabels, GUILayout.Width(130));
                    if (nt != ti) { row.trigger = Triggers.All[nt]; changed = true; }

                    if (EditorGUILayout.DropdownButton(new GUIContent(ChecksLabel(row)), FocusType.Keyboard))
                        ChecksMenu(row);

                    if (GUILayout.Button(EditorGUIUtility.IconContent("TreeEditor.Trash", "|この行を消す"), GUILayout.Width(28))) remove = row;
                }
            }
            if (remove != null) { settings.rows.Remove(remove); changed = true; }
            EditorGUILayout.Space(4);
            if (GUILayout.Button("＋ 行を足す", GUILayout.Width(110))) { settings.rows.Add(new ScheduleRow("*", Triggers.Push)); changed = true; }
            if (settings.rows.Count == 0) EditorGUILayout.LabelField("行がありません。どのきっかけでも、チェックは回りません。", help);
            if (changed) SettingsStore.Save(settings);
        }

        static string PlaceholderField(string value, string placeholder, params GUILayoutOption[] options)
        {
            var v = EditorGUILayout.DelayedTextField(value, options);
            if (string.IsNullOrEmpty(v) && Event.current.type == EventType.Repaint)
            {
                var r = GUILayoutUtility.GetLastRect();
                GUI.Label(new Rect(r.x + 4, r.y, r.width, r.height), placeholder, new GUIStyle(EditorStyles.label) { normal = { textColor = Gray } });
            }
            return v;
        }

        static string ChecksLabel(ScheduleRow row)
        {
            if (row.allChecks) return CheckCatalog.All.Count + "つ全部";
            var names = CheckCatalog.All.Where(c => row.checks.Contains(c.Id)).Select(c => c.Name).ToList();
            return names.Count == 0 ? "（なし）" : string.Join("・", names);
        }

        void ChecksMenu(ScheduleRow row)
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent(CheckCatalog.All.Count + "つ全部"), row.allChecks, () => { row.allChecks = true; row.checks.Clear(); SettingsStore.Save(settings); });
            menu.AddSeparator("");
            foreach (var c in CheckCatalog.All)
            {
                var on = row.allChecks || row.checks.Contains(c.Id);
                menu.AddItem(new GUIContent(c.Name), on, () =>
                {
                    if (row.allChecks) { row.allChecks = false; row.checks = CheckCatalog.AllIds.ToList(); }
                    if (row.checks.Contains(c.Id)) row.checks.Remove(c.Id); else row.checks.Add(c.Id);
                    if (row.checks.Count == CheckCatalog.All.Count) { row.allChecks = true; row.checks.Clear(); }
                    SettingsStore.Save(settings);
                });
            }
            menu.ShowAsContext();
        }

        // ── 準備 ─────────────────────────────────────────────

        void DrawSetupTab()
        {
            switch (AiCommand.Check())
            {
                case AiCommand.State.NotWritten:
                    SetupRow("AI 用のコマンド", "書き出す", "まだ", Gray, WriteAiCommand);
                    break;
                case AiCommand.State.Old:
                    SetupRow("AI 用のコマンド", "書き直す", "古い。書き直してください", Orange, WriteAiCommand);
                    break;
                default:
                    SetupRow("AI 用のコマンド", "AI に伝える文をコピー", "書き出した", Green, () =>
                    {
                        EditorGUIUtility.systemCopyBuffer = AiCommand.TextForAi;
                        ShowNotification(new GUIContent("コピーしました。AI への指示（CLAUDE.md など）に貼ってください"));
                    });
                    break;
            }

            switch (GiteaWorkflow.Check())
            {
                case GiteaWorkflow.State.NoRepository:
                    SetupRow("Gitea の自動処理", "書き出す", "git のリポジトリの中ではない", Gray, WriteGiteaWorkflow);
                    break;
                case GiteaWorkflow.State.NotWritten:
                    SetupRow("Gitea の自動処理", "書き出す", "まだ（使うときだけ）", Gray, WriteGiteaWorkflow);
                    break;
                case GiteaWorkflow.State.Old:
                    SetupRow("Gitea の自動処理", "書き直す", "古い。書き直してください", Orange, WriteGiteaWorkflow);
                    break;
                default:
                    SetupRow("Gitea の自動処理", "受け口の建て方を開く", "書き出した", Green, () => EditorUtility.OpenWithDefaultApp(GiteaWorkflow.GuidePath));
                    break;
            }

            var listPath = ProjectPaths.Abs(BannedApiList.RelativePath);
            var count = File.Exists(listPath) ? BannedApiList.Parse(File.ReadAllLines(listPath)).Count : 0;
            SetupRow("使ってはいけない命令", "一覧を開く", count + "件", Gray, OpenBannedList);
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("書き出した物（" + AiCommand.RelativePath + "・" + GiteaWorkflow.LauncherRelativePath + "・" + GiteaWorkflow.WorkflowRelativePath + "）と、使ってはいけない命令の一覧（" + BannedApiList.RelativePath + "）は、コミットしてください。", help);
        }

        void WriteGiteaWorkflow()
        {
            if (GiteaWorkflow.Check() == GiteaWorkflow.State.NoRepository)
            {
                EditorUtility.DisplayDialog("KenChanTools Checker", "このプロジェクトは git のリポジトリの中にありません。リポジトリに入れてから書き出してください。", "閉じる");
                return;
            }
            try
            {
                GiteaWorkflow.Write();
                ShowNotification(new GUIContent("書き出しました。コミットして push すると、PR で回ります"));
            }
            catch (Exception e)
            {
                EditorUtility.DisplayDialog("KenChanTools Checker", "書き出せませんでした。\n" + e.Message, "閉じる");
            }
        }

        void WriteAiCommand()
        {
            try
            {
                AiCommand.Write();
                ShowNotification(new GUIContent("書き出しました: " + AiCommand.RelativePath));
            }
            catch (Exception e)
            {
                EditorUtility.DisplayDialog("KenChanTools Checker", "書き出せませんでした。\n" + e.Message, "閉じる");
            }
        }

        static void SetupRow(string label, string button, string status, Color statusColor, Action onClick)
        {
            Line();
            using (new EditorGUILayout.HorizontalScope(GUILayout.Height(34)))
            {
                GUILayout.Label(label, EditorStyles.label, GUILayout.Width(170), GUILayout.Height(30));
                if (GUILayout.Button(button, GUILayout.Width(170), GUILayout.Height(24))) onClick();
                GUILayout.Space(12);
                GUILayout.Label(status, new GUIStyle(EditorStyles.label) { normal = { textColor = statusColor } }, GUILayout.Height(30));
            }
        }

        static void OpenBannedList()
        {
            var path = ProjectPaths.Abs(BannedApiList.RelativePath);
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, BannedApiList.Template);
            }
            EditorUtility.OpenWithDefaultApp(path);
        }
    }
}
