using System;
using System.IO;
using System.Text.RegularExpressions;

namespace KenChanTools.Checker
{
    /// <summary>
    /// Gitea の自動処理の書き出し。リポジトリのいちばん上の .gitea/workflows/ に自動処理のファイルを、
    /// プロジェクトの Tools/KenChanToolsChecker/ に入口（gitea.sh）を置く。
    /// </summary>
    static class GiteaWorkflow
    {
        public const string WorkflowRelativePath = ".gitea/workflows/kenchantools-checker.yml";
        public const string LauncherRelativePath = "Tools/KenChanToolsChecker/gitea.sh";
        const string ProjectDirPlaceholder = "__KCT_PROJECT_DIR__";

        public enum State { NoRepository, NotWritten, Current, Old }

        static readonly Regex VersionLine = new Regex(@"kenchantools-checker-gitea:\s*(\d+)");
        static readonly Regex ProjectDirLine = new Regex(@"KCT_PROJECT_DIR:\s*""([^""]*)""");

        static string TemplatePath => Path.Combine(ProjectPaths.PackageRoot, "Runner~", "gitea-workflow.yml");
        public static string GuidePath => Path.Combine(ProjectPaths.PackageRoot, "Documentation~", "gitea-runner.md");

        public static State Check()
        {
            var root = GitInfo.RepositoryRoot();
            if (root == "") return State.NoRepository;
            var target = Path.Combine(root, WorkflowRelativePath);
            if (!File.Exists(target)) return State.NotWritten;
            var text = File.ReadAllText(target);
            var dir = ProjectDirLine.Match(text);
            var current = VersionOf(text) >= VersionOf(File.ReadAllText(TemplatePath))
                && dir.Success && dir.Groups[1].Value == ProjectDir(root)
                && AiCommand.LauncherIsCurrent(LauncherRelativePath);
            return current ? State.Current : State.Old;
        }

        public static void Write()
        {
            var root = GitInfo.RepositoryRoot();
            if (root == "") throw new InvalidOperationException("git のリポジトリが見つかりません。");
            var target = Path.Combine(root, WorkflowRelativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            var text = File.ReadAllText(TemplatePath).Replace("\r\n", "\n").Replace(ProjectDirPlaceholder, ProjectDir(root));
            File.WriteAllText(target, text);
            AiCommand.WriteLauncher(LauncherRelativePath);
        }

        /// <summary>リポジトリのいちばん上から見た、Unity のプロジェクトの場所。同じなら「.」。</summary>
        static string ProjectDir(string root)
        {
            var rootFull = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, '/');
            var projectFull = Path.GetFullPath(ProjectPaths.Root).TrimEnd(Path.DirectorySeparatorChar, '/');
            if (string.Equals(rootFull, projectFull, StringComparison.OrdinalIgnoreCase)) return ".";
            return projectFull.Substring(rootFull.Length + 1).Replace(Path.DirectorySeparatorChar, '/');
        }

        static int VersionOf(string text)
        {
            var m = VersionLine.Match(text);
            return m.Success ? int.Parse(m.Groups[1].Value) : 0;
        }
    }
}
