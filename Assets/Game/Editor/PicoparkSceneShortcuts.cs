using UnityEditor;
using UnityEditor.SceneManagement;

public static class PicoparkSceneShortcuts
{
    private const string LobbyScenePath = "Assets/Game/Scenes/Lobby.unity";
    private const string Level01ScenePath = "Assets/Game/Scenes/Level01.unity";

    [MenuItem("Picopark/Open Lobby")]
    private static void OpenLobby()
    {
        EditorSceneManager.OpenScene(LobbyScenePath);
    }

    [MenuItem("Picopark/Open Level01")]
    private static void OpenLevel01()
    {
        EditorSceneManager.OpenScene(Level01ScenePath);
    }
}