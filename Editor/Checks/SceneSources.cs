using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Profile;

namespace KenChanTools.Checker
{
    /// <summary>
    /// 調べるシーンの一覧: 共通のシーン一覧と、自分のシーン一覧を持つすべての Build Profile（決まったこと 5・9）。
    /// 今どの Profile を選んでいるかには頼らない。
    /// </summary>
    static class SceneSources
    {
        public sealed class SceneList
        {
            public string Name;
            public string AssetPath; // Build Profile のアセット。共通の一覧なら空
            public EditorBuildSettingsScene[] Scenes;
        }

        public static List<SceneList> Collect()
        {
            var lists = new List<SceneList>
            {
                new SceneList { Name = "共通のシーン一覧", AssetPath = "", Scenes = EditorBuildSettings.scenes ?? new EditorBuildSettingsScene[0] },
            };
            foreach (var guid in AssetDatabase.FindAssets("t:BuildProfile"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(path);
                if (profile == null || !profile.overrideGlobalScenes) continue;
                lists.Add(new SceneList { Name = "Build Profile「" + Path.GetFileNameWithoutExtension(path) + "」", AssetPath = path, Scenes = profile.scenes ?? new EditorBuildSettingsScene[0] });
            }
            return lists;
        }

        /// <summary>どれかの一覧で有効になっている、実在するシーンの場所（重なり無し）。</summary>
        public static List<string> EnabledExistingScenePaths()
        {
            var set = new List<string>();
            foreach (var list in Collect())
                foreach (var s in list.Scenes)
                    if (s != null && s.enabled && !string.IsNullOrEmpty(s.path) && File.Exists(ProjectPaths.Abs(s.path)) && !set.Contains(s.path))
                        set.Add(s.path);
            return set;
        }
    }
}
