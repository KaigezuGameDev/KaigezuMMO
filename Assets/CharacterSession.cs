using UnityEngine;
using UnityEngine.SceneManagement;

public static class CharacterSession
{
    public const string Name = "KaigezuDev";
    public const string SelectionScene = "CharacterSelection";
    public const string GameplayScene = "SampleScene";
    public static bool EnteredThroughSelection { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => EnteredThroughSelection = false;

    public static void Play()
    {
        EnteredThroughSelection = true;
        SceneManager.LoadScene(GameplayScene);
    }

    public static void ReturnToSelection()
    {
        EnteredThroughSelection = false;
        SceneManager.LoadScene(SelectionScene);
    }

    public static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
