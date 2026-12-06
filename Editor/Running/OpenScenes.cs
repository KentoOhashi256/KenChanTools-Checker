using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace KenChanTools.Checker
{
    /// <summary>
    /// 開いているシーンの、保存していない変更。
    /// EditMode テストを回すと、テストの仕組みがシーンをディスクから読み直すので、保存していない変更が消える（段1で確かめた）。
    /// そのため、回す前に保存してもらう。
    /// </summary>
    static class OpenScenes
    {
        public static List<Scene> Unsaved()
        {
            var list = new List<Scene>();
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s.isLoaded && s.isDirty) list.Add(s);
            }
            return list;
        }

        public static string Names(List<Scene> scenes)
        {
            var names = new List<string>();
            foreach (var s in scenes) names.Add(string.IsNullOrEmpty(s.path) ? "（名前のないシーン）" : s.path);
            return string.Join("\n", names);
        }
    }
}
