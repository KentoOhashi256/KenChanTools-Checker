using System.IO;
using System.Text.RegularExpressions;

namespace KenChanTools.Checker
{
    /// <summary>
    /// AI 用のコマンド（Tools/KenChanToolsChecker/check.sh）の書き出し。
    /// 書き出す物はパッケージの中の本体（Runner~/check.sh）を呼ぶだけ。呼び方を変えたときだけ版を上げる。
    /// </summary>
    static class AiCommand
    {
        public const string RelativePath = "Tools/KenChanToolsChecker/check.sh";
        public const string Command = "sh " + RelativePath;

        public enum State { NotWritten, Current, Old }

        static readonly Regex VersionLine = new Regex(@"kenchantools-checker-launcher:\s*(\d+)");

        static string TemplatePath => Path.Combine(ProjectPaths.PackageRoot, "Runner~", "launcher.sh");
        public static State Check()
        {
            if (!File.Exists(ProjectPaths.Abs(RelativePath))) return State.NotWritten;
            return LauncherIsCurrent(RelativePath) ? State.Current : State.Old;
        }

        public static void Write() => WriteLauncher(RelativePath);

        /// <summary>入口（check.sh・gitea.sh）を書き出す。中身は同じで、名前で呼ぶ本体が決まる。</summary>
        public static void WriteLauncher(string relativePath)
        {
            var target = ProjectPaths.Abs(relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.WriteAllText(target, File.ReadAllText(TemplatePath).Replace("\r\n", "\n"));
            // Windows の git が改行を CRLF に替えると sh で動かないので、LF のままにさせる
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(target), ".gitattributes"), "*.sh text eol=lf\n");
        }

        public static bool LauncherIsCurrent(string relativePath)
        {
            var target = ProjectPaths.Abs(relativePath);
            return File.Exists(target) && VersionOf(target) >= VersionOf(TemplatePath);
        }

        static int VersionOf(string path)
        {
            if (!File.Exists(path)) return 0;
            var m = VersionLine.Match(File.ReadAllText(path));
            return m.Success ? int.Parse(m.Groups[1].Value) : 0;
        }

        /// <summary>AI（Claude Code など）に渡す説明。CLAUDE.md などに貼る。</summary>
        public const string TextForAi =
            "Unity の品質チェック（コードの規則・EditMode テスト・参照切れ・シーン一覧）は、Unity のプロジェクトのフォルダで `" + Command + "` を呼んで回す。\n" +
            "- 終わりの番号: 0 = 全部通った / 1 = 落ちた物がある / 2 = 動かせなかった（ライセンス・時間切れ・コンパイルエラーなど。理由は結果に出る）\n" +
            "- 結果は Logs/KenChanToolsChecker/result.txt（短い文）と result.json（詳しい形）。落ちた所はファイルと行が出る\n" +
            "- Editor が開いていれば、Editor が読み直してから回す。保存していないシーンがあると回らないので、人に保存を頼む\n" +
            "- コードを直したら、もう1度呼んで確かめる\n";
    }
}
