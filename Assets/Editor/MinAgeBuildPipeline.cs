using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// MinAgeBuildPipeline — Produces an optimized Windows x64 standalone build
/// (F:\MinAge\Builds\Win64\MinAge.exe) ready for both 2-process Mirror LAN testing
/// and FitGirl-style Inno Setup installer packaging!
/// </summary>
public static class MinAgeBuildPipeline
{
    private const string BuildOutDir = "Builds/Win64";
    private const string ExeName = "MinAge.exe";

    [MenuItem("Tools/MinAge Cinema/Build Windows x64 Standalone")]
    public static string BuildWindows64()
    {
        EnsureScenesInBuildSettings();
        EnsureRequiredShadersAlwaysIncluded();

        // Register House.prefab into MainMenu.unity's RTSNetworkManager before building!
        RegisterHouseInMainMenuScene();

        string[] scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled && File.Exists(s.path))
            .Select(s => s.path)
            .ToArray();

        if (scenes.Length == 0)
            return "ERROR: No enabled scenes in BuildSettings!";

        Directory.CreateDirectory(BuildOutDir);
        string exePath = Path.Combine(BuildOutDir, ExeName);

        PlayerSettings.companyName = "MinAge Studios";
        PlayerSettings.productName = "MinAge";
        PlayerSettings.bundleVersion = "1.0.0";
        PlayerSettings.runInBackground = true; // Essential for smooth multiplayer alt-tab & LAN host!
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.resizableWindow = true;

        BuildPlayerOptions opts = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        Debug.Log($"[MinAgeBuildPipeline] Building Windows x64 ({scenes.Length} scenes) -> {exePath}");
        BuildReport report = BuildPipeline.BuildPlayer(opts);
        BuildSummary summary = report.summary;

        string resultMsg;
        if (summary.result == BuildResult.Succeeded)
        {
            resultMsg = $"BUILD SUCCEEDED: {exePath} ({summary.totalSize / (1024f * 1024f):F1} MB in {summary.totalTime.TotalSeconds:F1}s)";
            Debug.Log($"[MinAgeBuildPipeline] {resultMsg}");
        }
        else
        {
            resultMsg = $"BUILD FAILED: {summary.result} ({summary.totalErrors} errors)";
            Debug.LogError($"[MinAgeBuildPipeline] {resultMsg}");
        }

        try
        {
            Directory.CreateDirectory("Tools");
            File.WriteAllText("Tools/build_result.txt", resultMsg);
        }
        catch { }

        return resultMsg;
    }

    private static void EnsureRequiredShadersAlwaysIncluded()
    {
        string[] requiredShaders = new[]
        {
            "Hidden/AoE4PostProcess",
            "Custom/AoE4Water",
            "Custom/FogOfWar",
            "Legacy Shaders/Particles/Alpha Blended",
            "Legacy Shaders/Particles/Additive",
            "Particles/Standard Unlit",
            "Sprites/Default",
            "Skybox/Procedural",
            "Unlit/Color",
            "Unlit/Texture"
        };
        // Never force-compile all 8,192 unused variants of Standard/Terrain (Unity auto-includes used variants from scene materials!)
        string[] removeHeavyShaders = new[] { "Standard", "Nature/Terrain/Standard" };

        var gsObj = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset").FirstOrDefault();
        if (gsObj == null) return;
        var so = new SerializedObject(gsObj);
        var arr = so.FindProperty("m_AlwaysIncludedShaders");
        if (arr == null) return;

        bool changed = false;
        for (int i = arr.arraySize - 1; i >= 0; i--)
        {
            var sh = arr.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
            if (sh != null && removeHeavyShaders.Contains(sh.name))
            {
                arr.DeleteArrayElementAtIndex(i);
                changed = true;
            }
        }
        foreach (string sName in requiredShaders)
        {
            Shader sh = Shader.Find(sName);
            if (sh == null) continue;
            bool exists = false;
            for (int i = 0; i < arr.arraySize; i++)
            {
                if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh)
                {
                    exists = true;
                    break;
                }
            }
            if (!exists)
            {
                int idx = arr.arraySize;
                arr.InsertArrayElementAtIndex(idx);
                arr.GetArrayElementAtIndex(idx).objectReferenceValue = sh;
                changed = true;
            }
        }
        if (changed)
        {
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            Debug.Log("[MinAgeBuildPipeline] Ensured lightweight custom & particle shaders are in AlwaysIncludedShaders.");
        }
    }

    public static void BuildWindows64CLI()
    {
        string res = BuildWindows64();
        EditorApplication.Exit(res.StartsWith("BUILD SUCCEEDED") ? 0 : 1);
    }

    private static void EnsureScenesInBuildSettings()
    {
        string[] desired = new[] { "Assets/Scenes/MainMenu.unity", "Assets/Scenes/GameScene.unity" };
        var list = new System.Collections.Generic.List<EditorBuildSettingsScene>();
        foreach (string p in desired)
            if (File.Exists(p))
                list.Add(new EditorBuildSettingsScene(p, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    public static void RegisterHouseInMainMenuScene()
    {
        // Fix stray off-map position on playerPrefab.prefab so DistanceInterestManagement never filters map objects!
        string playerPrefabPath = "Assets/Prefabs/playerPrefab.prefab";
        if (File.Exists(playerPrefabPath))
        {
            GameObject pRoot = PrefabUtility.LoadPrefabContents(playerPrefabPath);
            try
            {
                if (pRoot.transform.localPosition.sqrMagnitude > 0.01f)
                {
                    pRoot.transform.localPosition = Vector3.zero;
                    PrefabUtility.SaveAsPrefabAsset(pRoot, playerPrefabPath);
                    Debug.Log("[MinAgeBuildPipeline] Reset playerPrefab.prefab transform to (0,0,0) for reliable Mirror sync!");
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(pRoot); }
        }

        GameObject houseA = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/House.prefab");
        GameObject houseB = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Prefabs/House.prefab");

        string prevScene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().path;
        if (File.Exists("Assets/Scenes/MainMenu.unity"))
        {
            var menuScene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
            foreach (var nm in UnityEngine.Object.FindObjectsOfType<RTSNetworkManager>(true))
            {
                bool dirty = false;
                if (nm.transform.position.sqrMagnitude > 0.01f)
                {
                    nm.transform.position = Vector3.zero;
                    dirty = true;
                }
                var distIm = nm.GetComponent<Mirror.DistanceInterestManagement>();
                if (distIm != null && distIm.visRange < 2000)
                {
                    distIm.visRange = 2000;
                    EditorUtility.SetDirty(distIm);
                    dirty = true;
                }
                if (houseA != null && !nm.spawnPrefabs.Contains(houseA)) { nm.spawnPrefabs.Add(houseA); dirty = true; }
                if (houseB != null && !nm.spawnPrefabs.Contains(houseB)) { nm.spawnPrefabs.Add(houseB); dirty = true; }
                if (dirty) EditorUtility.SetDirty(nm);
            }
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(menuScene);
        }

        if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene) && prevScene != "Assets/Scenes/MainMenu.unity")
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(prevScene, UnityEditor.SceneManagement.OpenSceneMode.Single);
        }
    }
}
