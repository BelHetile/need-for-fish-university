using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class NffPlayStart
{
    const string MenuScene = "Assets/Scenes/MainMenu.unity";
    const string ScriptedKey = "nff_play_open_scene";

    static NffPlayStart()
    {
        FromMenu();
        EditorApplication.delayCall += FromMenu;
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredEditMode) { SessionState.SetBool(ScriptedKey, false); FromMenu(); } };
    }

    static void FromMenu()
    {
        if (SessionState.GetBool(ScriptedKey, false)) return;
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScene);
    }

    public static void PlayOpenScene()
    {
        SessionState.SetBool(ScriptedKey, true);
        EditorSceneManager.playModeStartScene = null;
        EditorApplication.EnterPlaymode();
    }
}
