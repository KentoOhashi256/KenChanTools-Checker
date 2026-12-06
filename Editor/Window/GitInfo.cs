using System;
using System.IO;

namespace KenChanTools.Checker
{
    /// <summary>今のブランチの名前を、.git の中を直に読んで調べる（git のコマンドに頼らない）。</summary>
    static class GitInfo
    {
        public static string CurrentBranch()
        {
            try
            {
                var dir = new DirectoryInfo(ProjectPaths.Root);
                while (dir != null)
                {
                    var git = Path.Combine(dir.FullName, ".git");
                    if (Directory.Exists(git)) return ReadHead(git);
                    if (File.Exists(git))
                    {
                        var line = File.ReadAllText(git).Trim();
                        if (line.StartsWith("gitdir:", StringComparison.Ordinal))
                        {
                            var target = line.Substring(7).Trim();
                            if (!Path.IsPathRooted(target)) target = Path.Combine(dir.FullName, target);
                            return ReadHead(target);
                        }
                    }
                    dir = dir.Parent;
                }
            }
            catch (Exception) { }
            return "";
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
