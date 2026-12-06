using System;
using System.Collections.Generic;
using System.IO;

namespace KenChanTools.Checker
{
    /// <summary>シーン一覧: 実在するか・同じシーンが2回入っていないか・1つ以上あるか（決まったこと 9）。</summary>
    sealed class SceneListCheck : ICheck
    {
        public const string CheckId = "scene-list";
        public string Id => CheckId;
        public string Name => "シーン一覧";
        public string Description => "Build Profile に入っているシーンが、実際にあるか・重なっていないか・1つ以上あるかを見ます。";

        public void Run(CheckContext context, Action<CheckResult> done)
        {
            var details = new List<CheckDetail>();
            var lists = SceneSources.Collect();
            var total = 0;
            var unique = new HashSet<string>();
            foreach (var list in lists)
            {
                var seen = new HashSet<string>();
                foreach (var s in list.Scenes)
                {
                    if (s == null) continue;
                    total++;
                    var path = s.path ?? "";
                    if (path.Length == 0 || !File.Exists(ProjectPaths.Abs(path)))
                        details.Add(new CheckDetail(list.Name, "無いシーンが入っている: " + (path.Length == 0 ? "（空）" : path), list.AssetPath));
                    else unique.Add(path);
                    if (path.Length > 0 && !seen.Add(path))
                        details.Add(new CheckDetail(list.Name, "同じシーンが2回入っている: " + path, list.AssetPath));
                }
            }
            if (total == 0)
                details.Add(new CheckDetail("共通のシーン一覧", "シーンが1つも入っていないので、ビルドできない", "ProjectSettings/EditorBuildSettings.asset"));

            done(details.Count == 0
                ? CheckResult.Create(Id, Name, CheckStatus.Passed, unique.Count + "シーン")
                : CheckResult.Create(Id, Name, CheckStatus.Failed, details.Count + "件の問題", details));
        }
    }
}
