using System;
using System.IO;
using CardGames.UI;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Создание сцены и сборка из командной строки (используется батниками):
///   Unity.exe -batchmode -quit -projectPath CardGames -executeMethod ProjectSetup.BuildWindows -buildPath Build/Windows/CardGames.exe
/// </summary>
public static class ProjectSetup
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    [MenuItem("CardGames/Создать главную сцену")]
    public static void CreateScene()
    {
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        new GameObject("CardGamesApp").AddComponent<App>();
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        PlayerSettings.companyName = "Lyokha";
        PlayerSettings.productName = "Карточный стол";
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        AssetDatabase.SaveAssets();
        Debug.Log("[ProjectSetup] Scene created: " + ScenePath);
    }

    [MenuItem("CardGames/Собрать под Windows")]
    public static void BuildWindows()
    {
        if (!File.Exists(ScenePath)) CreateScene();

        string path = GetArg("-buildPath") ?? "Build/Windows/CardGames.exe";
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = path,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(opts);
        var s = report.summary;
        Debug.Log($"[ProjectSetup] Build {s.result}: {s.outputPath}, {s.totalSize / (1024 * 1024)} MB, errors={s.totalErrors}");
        if (Application.isBatchMode)
            EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
    }

    static string GetArg(string name)
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == name) return args[i + 1];
        return null;
    }
}
