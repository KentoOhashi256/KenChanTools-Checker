using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KenChanTools.Checker
{
    /// <summary>
    /// 参照切れ: ゲームに入るシーンと、そこから使われている Prefab だけを調べる（決まったこと 5）。
    /// 見るのは、スクリプトが消えた部品と、Inspector に Missing と出る切れた参照。
    /// 開いているシーンには触らず、開いていないシーンは足す形で開いて、調べてから閉じる。
    /// </summary>
    sealed class MissingReferencesCheck : ICheck
    {
        public const string CheckId = "missing-references";
        public string Id => CheckId;
        public string Name => "参照切れ";
        public string Description => "ゲームに入るシーンと Prefab に、消えたスクリプトや切れた参照（Missing）が無いかを見ます。";

        public void Run(CheckContext context, Action<CheckResult> done)
        {
            var details = new List<CheckDetail>();
            var scenePaths = SceneSources.EnabledExistingScenePaths();
            var prefabPaths = AssetDatabase.GetDependencies(scenePaths.ToArray(), true)
                .Where(p => p.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                .Distinct().OrderBy(p => p).ToList();

            try
            {
                var step = 0;
                var steps = scenePaths.Count + prefabPaths.Count;
                foreach (var scenePath in scenePaths)
                {
                    Progress(context, "シーン " + scenePath, ++step, steps);
                    ScanScene(scenePath, details);
                }
                foreach (var prefabPath in prefabPaths)
                {
                    Progress(context, "Prefab " + prefabPath, ++step, steps);
                    var root = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                    if (root != null) ScanGameObject(root, prefabPath, details);
                }
            }
            finally
            {
                if (!context.IsBatch) EditorUtility.ClearProgressBar();
            }

            var counted = "シーン " + scenePaths.Count + "・Prefab " + prefabPaths.Count + " を調べた";
            done(details.Count == 0
                ? CheckResult.Create(Id, Name, CheckStatus.Passed, counted)
                : CheckResult.Create(Id, Name, CheckStatus.Failed, details.Count + "件の参照切れ（" + counted + "）", details));
        }

        static void Progress(CheckContext context, string what, int step, int steps)
        {
            if (!context.IsBatch) EditorUtility.DisplayProgressBar("KenChanTools Checker", "参照切れを調べている: " + what, steps == 0 ? 1f : (float)step / steps);
        }

        static void ScanScene(string path, List<CheckDetail> details)
        {
            var scene = SceneManager.GetSceneByPath(path);
            var openedHere = false;
            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                openedHere = true;
            }
            try
            {
                foreach (var root in scene.GetRootGameObjects()) ScanGameObject(root, path, details);
            }
            finally
            {
                if (openedHere) EditorSceneManager.CloseScene(scene, true);
            }
        }

        static void ScanGameObject(GameObject root, string assetPath, List<CheckDetail> details)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                var go = t.gameObject;
                var where = HierarchyPath(t);
                var missingScripts = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                if (missingScripts > 0)
                    details.Add(new CheckDetail(where, "スクリプトが消えた部品が " + missingScripts + " 個ある", assetPath));

                foreach (var component in go.GetComponents<Component>())
                {
                    if (component == null) continue;
                    var so = new SerializedObject(component);
                    var p = so.GetIterator();
                    while (p.NextVisible(true))
                    {
                        if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
                        if (p.objectReferenceValue == null && p.objectReferenceInstanceIDValue != 0)
                            details.Add(new CheckDetail(where, component.GetType().Name + " の「" + FieldLabel(p) + "」が切れている（Missing）", assetPath));
                    }
                }
            }
        }

        static string HierarchyPath(Transform t)
        {
            var names = new List<string>();
            for (var x = t; x != null; x = x.parent) names.Add(x.name);
            names.Reverse();
            return string.Join("/", names);
        }

        /// <summary>「Element 0」ではなく「Materials[0]」のように、どの欄の何番目かが分かる名前にする。</summary>
        static string FieldLabel(SerializedProperty p)
        {
            // m_Materials.Array.data[0] → Materials[0]
            var path = p.propertyPath.Replace(".Array.data[", "[");
            var parts = path.Split('.');
            for (var i = 0; i < parts.Length; i++)
            {
                var name = parts[i];
                var bracket = name.IndexOf('[');
                var head = bracket < 0 ? name : name.Substring(0, bracket);
                var tail = bracket < 0 ? "" : name.Substring(bracket);
                parts[i] = ObjectNames.NicifyVariableName(head).Replace(" ", "") + tail;
            }
            return string.Join(".", parts);
        }
    }
}
