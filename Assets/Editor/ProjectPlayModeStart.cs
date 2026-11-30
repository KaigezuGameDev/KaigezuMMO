using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
internal static class ProjectPlayModeStart
{
    static ProjectPlayModeStart()
    {
        EditorApplication.delayCall += SetStartScene;
        EditorBuildSettings.sceneListChanged += SetStartScene;
        EditorApplication.playModeStateChanged += OnPlayModeChange;
    }

    private static void OnPlayModeChange(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode)
            SetStartScene();
    }

    private static void SetStartScene()
    {
        foreach (var scene in EditorBuildSettings.scenes)
        {
            if (!scene.enabled)
                continue;

            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path);
            return;
        }

        EditorSceneManager.playModeStartScene = null;
    }
}
