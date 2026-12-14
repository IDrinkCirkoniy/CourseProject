using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

public static class RhythmSortBuildPipeline
{
    private const string WindowsOutputExe = "Builds/Windows/UtilCat.exe";
    private const string MacOutputApp = "Builds/macOS/UtilCat.app";

    [MenuItem("Tools/RhythmSort/Build/Build Windows (SQLite Portable)")]
    public static void BuildWindowsSqlite()
    {
        BuildForTarget(BuildTarget.StandaloneWindows64, WindowsOutputExe, "Windows (Win64 + SQLite)", useSqlite: true);
    }

    [MenuItem("Tools/RhythmSort/Build/Build Windows (PostgreSQL)")]
    public static void BuildWindowsPostgres()
    {
        BuildForTarget(BuildTarget.StandaloneWindows64, WindowsOutputExe, "Windows (Win64 + PostgreSQL)", useSqlite: false);
    }

    [MenuItem("Tools/RhythmSort/Build/Build macOS (SQLite Portable)")]
    public static void BuildMacOSSqlite()
    {
        BuildMacInternal(useSqlite: true);
    }

    [MenuItem("Tools/RhythmSort/Build/Build macOS (PostgreSQL)")]
    public static void BuildMacOSPostgres()
    {
        BuildMacInternal(useSqlite: false);
    }

    private static void BuildMacInternal(bool useSqlite)
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX))
        {
            Debug.LogError(
                "RhythmSortBuildPipeline: Модуль 'Mac Build Support' не установлен в Unity Hub для 6000.6.2f1. " +
                "Установите его в Unity Hub -> Installs -> Add Modules -> Mac Build Support (Mono), затем повторите.");
            return;
        }

        string label = useSqlite ? "macOS (.app + SQLite)" : "macOS (.app + PostgreSQL)";
        BuildForTarget(BuildTarget.StandaloneOSX, MacOutputApp, label, useSqlite);
    }

    [MenuItem("Tools/RhythmSort/Build/Build All Platforms (SQLite Portable)")]
    public static void BuildAllSqlite()
    {
        BuildWindowsSqlite();
        if (BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX))
        {
            BuildMacOSSqlite();
        }
        else
        {
            Debug.LogWarning("RhythmSortBuildPipeline: macOS пропущен — не установлен модуль Mac Build Support в Unity Hub.");
        }
    }

    [MenuItem("Tools/RhythmSort/Build/Package Installers (Windows & macOS)")]
    public static void PackageInstallers()
    {
        string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? "";
        string ps1Path = Path.Combine(projectRoot, "Installers", "package_installers.ps1");
        if (!File.Exists(ps1Path))
        {
            Debug.LogError($"RhythmSortBuildPipeline: не найден скрипт {ps1Path}");
            return;
        }

        ProcessStartInfo psi = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-ExecutionPolicy Bypass -File \"{ps1Path}\"",
            WorkingDirectory = projectRoot,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using Process proc = Process.Start(psi);
        if (proc != null)
        {
            string stdout = proc.StandardOutput.ReadToEnd();
            string stderr = proc.StandardError.ReadToEnd();
            proc.WaitForExit();
            if (!string.IsNullOrWhiteSpace(stdout)) Debug.Log(stdout);
            if (!string.IsNullOrWhiteSpace(stderr)) Debug.LogWarning(stderr);
        }
    }

    private static void BuildForTarget(BuildTarget target, string locationPathName, string label, bool useSqlite)
    {
        string[] scenes = GetEnabledScenes();
        if (scenes.Length == 0)
        {
            Debug.LogError("RhythmSortBuildPipeline: не найдены сцены для сборки.");
            return;
        }

        string fullOutputPath = Path.GetFullPath(locationPathName);
        string outputDir = Path.GetDirectoryName(fullOutputPath);

        if (!string.IsNullOrEmpty(outputDir))
        {
            Directory.CreateDirectory(outputDir);
        }

        EnsurePsxShadersIncluded();

        PlayerSettings.companyName = "UtilCat";
        PlayerSettings.productName = "UtilCat";
        PlayerSettings.bundleVersion = "1.0.0";
        PlayerSettings.runInBackground = true;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = fullOutputPath,
            target = target,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError($"RhythmSortBuildPipeline: сборка {label} завершилась с ошибкой ({report.summary.result}).");
            return;
        }

        if (target == BuildTarget.StandaloneOSX && !File.Exists(Path.Combine(fullOutputPath, "Contents", "Info.plist")))
        {
            Debug.LogError("RhythmSortBuildPipeline: Unity не создал Contents/Info.plist внутри UtilCat.app. Проверьте, что модуль Mac Build Support установлен полностью.");
            return;
        }

        CopyApiToBuild(target, fullOutputPath, useSqlite);
        Debug.Log($"RhythmSortBuildPipeline: сборка {label} успешно завершена -> {fullOutputPath}");
        PackageInstallers();
    }

    private static string[] GetEnabledScenes()
    {
        List<string> scenes = new List<string>();
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
        {
            if (s.enabled && !string.IsNullOrEmpty(s.path))
            {
                scenes.Add(s.path);
            }
        }

        if (scenes.Count == 0 && File.Exists("Assets/Scenes/SampleScene.unity"))
        {
            scenes.Add("Assets/Scenes/SampleScene.unity");
        }

        return scenes.ToArray();
    }

    private static void CopyApiToBuild(BuildTarget target, string fullOutputPath, bool useSqlite)
    {
        string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? "";
        string apiRoot = Path.Combine(projectRoot, "RhythmSort.Api");
        if (!Directory.Exists(apiRoot))
        {
            return;
        }

        string[] binCandidates =
        {
            Path.Combine(apiRoot, "bin", "Release", "net10.0"),
            Path.Combine(apiRoot, "bin", "Debug", "net10.0")
        };

        string sourceBin = null;
        for (int i = 0; i < binCandidates.Length; i++)
        {
            if (Directory.Exists(binCandidates[i]))
            {
                sourceBin = binCandidates[i];
                break;
            }
        }

        if (string.IsNullOrEmpty(sourceBin))
        {
            return;
        }

        // LocalApiServerLauncher ищет папку Api рядом с Data (Windows) или в Contents/Resources/Data/StreamingAssets/Api
        string targetApiDir = target == BuildTarget.StandaloneOSX
            ? Path.Combine(fullOutputPath, "Contents", "Resources", "Data", "StreamingAssets", "Api")
            : Path.Combine(Path.GetDirectoryName(fullOutputPath) ?? "", "Api");

        CopyDirectoryRecursive(sourceBin, targetApiDir);

        string appSettings = Path.Combine(apiRoot, useSqlite ? "appsettings.Sqlite.json" : "appsettings.json");
        if (!File.Exists(appSettings))
        {
            appSettings = Path.Combine(apiRoot, "appsettings.json");
        }
        if (File.Exists(appSettings))
        {
            File.Copy(appSettings, Path.Combine(targetApiDir, "appsettings.json"), true);
        }

        string wwwroot = Path.Combine(apiRoot, "wwwroot");
        if (Directory.Exists(wwwroot))
        {
            CopyDirectoryRecursive(wwwroot, Path.Combine(targetApiDir, "wwwroot"));
        }

        string[] extraSql = { "seed_tracks.sql", "seed_users.sql" };
        for (int i = 0; i < extraSql.Length; i++)
        {
            string sqlSrc = Path.Combine(apiRoot, extraSql[i]);
            if (File.Exists(sqlSrc))
            {
                File.Copy(sqlSrc, Path.Combine(targetApiDir, extraSql[i]), true);
            }
        }
    }

    private static void EnsurePsxShadersIncluded()
    {
        string[] shaderNames =
        {
            "PostEffect/Pixelation",
            "PostEffect/Dithering",
            "TextMeshPro/Mobile/Distance Field - Overlay",
            "TextMeshPro/Distance Field Overlay"
        };
        UnityEngine.Object[] graphicsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (graphicsAssets == null || graphicsAssets.Length == 0)
        {
            return;
        }

        SerializedObject graphicsSo = new SerializedObject(graphicsAssets[0]);
        SerializedProperty shadersProp = graphicsSo.FindProperty("m_AlwaysIncludedShaders");
        if (shadersProp == null)
        {
            return;
        }

        bool changed = false;
        for (int i = 0; i < shaderNames.Length; i++)
        {
            Shader shader = Shader.Find(shaderNames[i]);
            if (shader == null) continue;

            bool exists = false;
            for (int j = 0; j < shadersProp.arraySize; j++)
            {
                if (shadersProp.GetArrayElementAtIndex(j).objectReferenceValue == shader)
                {
                    exists = true;
                    break;
                }
            }

            if (!exists)
            {
                int idx = shadersProp.arraySize;
                shadersProp.InsertArrayElementAtIndex(idx);
                shadersProp.GetArrayElementAtIndex(idx).objectReferenceValue = shader;
                changed = true;
            }
        }

        if (changed)
        {
            graphicsSo.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
        }
    }

    private static void CopyDirectoryRecursive(string sourceDir, string destDir)
    {
        Directory.CreateDirectory(destDir);
        foreach (string file in Directory.GetFiles(sourceDir))
        {
            string destFile = Path.Combine(destDir, Path.GetFileName(file));
            File.Copy(file, destFile, true);
        }

        foreach (string subDir in Directory.GetDirectories(sourceDir))
        {
            string destSub = Path.Combine(destDir, Path.GetFileName(subDir));
            CopyDirectoryRecursive(subDir, destSub);
        }
    }
}
