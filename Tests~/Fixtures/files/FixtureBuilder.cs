// 見本のプロジェクトの中だけで使う。シーンと参照切れを作る（make-fixture.sh が置いて呼ぶ）。
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FixtureBuilder
{
    public static void Build()
    {
        AssetDatabase.CreateFolder("Assets", "Scenes");
        AssetDatabase.CreateFolder("Assets", "Doomed");

        var mat = new Material(Shader.Find("Hidden/InternalErrorShader"));
        AssetDatabase.CreateAsset(mat, "Assets/Doomed/DoomedMaterial.mat");

        // シーン1: 消えるスクリプトの部品と、消えるマテリアルへの参照を持つ
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var a = new GameObject("Player");
        a.AddComponent(System.Type.GetType("DoomedBehaviour, Assembly-CSharp"));
        var b = new GameObject("Floor");
        var renderer = b.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = mat;
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");

        // シーン2: 問題のないシーン
        var clean = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Camera").AddComponent<Camera>();
        EditorSceneManager.SaveScene(clean, "Assets/Scenes/Title.unity");

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene("Assets/Scenes/Title.unity", true),
            new EditorBuildSettingsScene("Assets/Scenes/Main.unity", true),
            new EditorBuildSettingsScene("Assets/Scenes/Main.unity", true),       // 重なり
            new EditorBuildSettingsScene("Assets/Scenes/Removed.unity", true),    // 無いシーン
        };
        AssetDatabase.SaveAssets();
        EditorApplication.Exit(0);
    }
}
