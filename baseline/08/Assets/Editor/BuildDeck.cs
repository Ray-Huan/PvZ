using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BuildDeck
{
    const string Lawn = "Assets/Courtyard.unity";
    public static void Prepare()
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
            throw new Exception("Win64 build target unavailable");
        PlayerSettings.companyName = "Sproutfront GPT Isolated Dot06 20261227";
        PlayerSettings.productName = "Sproutfront Dot06";
        PlayerSettings.bundleVersion = "0.4.1";
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone,ScriptingImplementation.Mono2x);
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 800;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.forceSingleInstance = true;
        PlayerSettings.allowFullscreenSwitch = false;
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone,ManagedStrippingLevel.Disabled);
        if(!File.Exists(Lawn)){
            var s=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera=new GameObject("庭院 · 游戏视口").AddComponent<Camera>();
            camera.orthographic=true;
            camera.backgroundColor = new Color32(12,33,30,255);
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.gameObject.AddComponent<AudioListener>();
            if (!EditorSceneManager.SaveScene(s,Lawn)) throw new IOException(Lawn);
        }
        EditorBuildSettings.scenes = new[]{new EditorBuildSettingsScene(Lawn,true)};
        AssetDatabase.SaveAssets();
        Debug.Log("GARDEN_READY "+Application.unityVersion+" win64");
    }
    public static void Local(){Package(false);}
    public static void Verify(){Package(true);}
    // Distinct Unity product keeps saves and the single-instance lock separate from the main build.
    public static void Trial(){Package(false,true);}
    public static void LawnCheck(){Package(true,false,true);}
    public static void LawnSample(){Package(false,true,true);}
    static string SampleOutput(bool check){
        string prefix=check?"Builds/Integrated-Check-":"Builds/Integrated-Play-";
        string root=prefix+"06";
        if(Directory.Exists(root))throw new IOException("Refusing to overwrite existing candidate: "+root);
        return root+(check?"/SproutfrontCheck06.exe":"/SproutfrontIntegrated06.exe");
    }
    static void Package(bool check,bool trial=false,bool sample=false)
    {
        Prepare();
        var options=new BuildPlayerOptions {
            target=BuildTarget.StandaloneWindows64,
            scenes=new[]{Lawn},
            locationPathName=SampleOutput(check),
            options=BuildOptions.StrictMode,
            extraScriptingDefines=check?new[]{"GARDEN_TEST"}:sample?new[]{"GARDEN_PORTABLE"}:Array.Empty<string>()
        };
        var product=PlayerSettings.productName;
        BuildSummary report;
        try {
            if(check)PlayerSettings.productName="Sproutfront Dot06 Check";
            if(trial)PlayerSettings.productName="Sproutfront Dot06 Trial";
            report=BuildPipeline.BuildPlayer(options).summary;
        } finally {
            if(check||trial)PlayerSettings.productName=product;
        }
        Debug.Log("GARDEN_RESULT "+report.result+" errors="+report.totalErrors+" warnings="+report.totalWarnings+" bytes="+report.totalSize);
        if(report.result!=BuildResult.Succeeded)EditorApplication.Exit(3);
    }
}
