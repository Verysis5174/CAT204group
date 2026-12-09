using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
internal static class MenuPlayModeStart
{
    static MenuPlayModeStart()
    {
        EditorApplication.delayCall += SetStartScene;
    }

    private static void SetStartScene()
    {
        var menu = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/MainMenu.unity");
        if (menu != null)
            EditorSceneManager.playModeStartScene = menu;
    }
}
