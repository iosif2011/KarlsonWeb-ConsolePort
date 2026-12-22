using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class PlaySelectedScene
{
    const string Selected = "Recovery.PlaySelected.Scene";
    const string Previous = "Recovery.PlaySelected.StartScene";
    const string Owned = "Recovery.PlaySelected.Owned";
    const string Initialize = "Assets/Scenes/Initialize.unity";

    static PlaySelectedScene()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.update += Update;
    }

    static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode)
        {
            string path = SceneManager.GetActiveScene().path;
            SessionState.SetString(Selected, "");
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/Scenes/") || path == Initialize)
                return;
            var start = EditorSceneManager.playModeStartScene;
            SessionState.SetString(Previous, start == null ? "" : AssetDatabase.GetAssetPath(start));
            SessionState.SetBool(Owned, true);
            SessionState.SetString(Selected, path);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Initialize);
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            if (SessionState.GetBool(Owned, false))
            {
                string previous = SessionState.GetString(Previous, "");
                EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(previous)
                    ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(previous);
            }
            SessionState.SetBool(Owned, false);
            SessionState.SetString(Selected, "");
        }
    }

    static void Update()
    {
        if (!EditorApplication.isPlaying || SceneManager.GetActiveScene().name != "MainMenu" || Game.Instance == null)
            return;
        string path = SessionState.GetString(Selected, "");
        if (string.IsNullOrEmpty(path)) return;
        SessionState.SetString(Selected, "");
        if (path == "Assets/Scenes/MainMenu.unity") return;
        SceneManager.LoadScene(path);
        Game.Instance.StartGame();
    }
}
