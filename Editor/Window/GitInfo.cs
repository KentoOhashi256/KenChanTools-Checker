using System;
using System.IO;

namespace KenChanTools.Checker
{
    /// <summary>今のブランチの名前とリポジトリの場所を、.git を直に読んで調べる（git のコマンドに頼らない）。</summary>
    static class GitInfo
    {
        /// <summary>.git があるフォルダ（リポジトリのいちばん上）。見つからなければ空。</summary>
        public static string RepositoryRoot()
        {
            var dir = FindGitHolder();
            return dir != null ? dir.FullName : "";
        }

        public static string CurrentBranch()
        {
            try
            {
                var dir = FindGitHolder();
                if (dir == null) return "";
                var git = Path.Combine(dir.FullName, ".git");
                if (Directory.Exists(git)) return ReadHead(git);
                var line = File.ReadAllText(git).Trim();
                if (!line.StartsWith("gitdir:", StringComparison.Ordinal)) return "";
                var target = line.Substring(7).Trim();
                if (!Path.IsPathRooted(target)) target = Path.Combine(dir.FullName, target);
                return ReadHead(target);
            }
            catch (Exception) { return ""; }
        }

        static DirectoryInfo FindGitHolder()
        {
            try
            {
                var dir = new DirectoryInfo(ProjectPaths.Root);
                while (dir != null)
                {
                    var git = Path.Combine(dir.FullName, ".git");
                    if (Directory.Exists(git) || File.Exists(git)) return dir;
                    dir = dir.Parent;
                }
            }
            catch (Exception) { }
            return null;
        }

        static string ReadHead(string gitDir)
        {
            var head = Path.Combine(gitDir, "HEAD");
            if (!File.Exists(head)) return "";
            var text = File.ReadAllText(head).Trim();
            const string prefix = "ref: refs/heads/";
            return text.StartsWith(prefix, StringComparison.Ordinal) ? text.Substring(prefix.Length) : "";
        }
    }
}
