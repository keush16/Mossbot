using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Play the game inside the (signed) Unity editor. Windows Smart App Control blocks the unsigned
/// MossBot.exe that Unity builds, so the desktop shortcut starts the editor with -mossplay instead.
///   Unity.exe -projectPath ... -mossplay                  → opens Main.unity, enters Play mode, maximises the Game view
///   Unity.exe -batchmode -projectPath ... -executeMethod BuildTools.CaptureShots -mossshots DIR
/// </summary>
[InitializeOnLoad]
public static class MossPlay
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    static MossPlay()
    {
        if (Application.isBatchMode) return;
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-mossplay") < 0) return;
        // runs again after every domain reload, so the handler survives the play-mode reload
        EditorApplication.playModeStateChanged += s =>
        {
            if (s == PlayModeStateChange.EnteredPlayMode) EditorApplication.delayCall += MaximizeGameView;
        };
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.delayCall += MaximizeGameView;
            return;
        }
        if (SessionState.GetBool("moss_autoplay_done", false)) return;
        SessionState.SetBool("moss_autoplay_done", true);
        EditorApplication.delayCall += Begin;
    }

    static void Begin()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    static void MaximizeGameView()
    {
        try
        {
            var t = Type.GetType("UnityEditor.GameView,UnityEditor");
            if (t == null) return;
            var w = EditorWindow.GetWindow(t);
            w.maximized = true;
            w.Focus();
        }
        catch (Exception e) { Debug.LogWarning("[MossBot] game view: " + e.Message); }
    }

    [MenuItem("MossBot/Play (maximized)")]
    public static void PlayMenu() => Begin();
}
