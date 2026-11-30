using UnityEngine;
using UnityEngine.SceneManagement;

public static class CharacterSession
{
    public const string SelectionScene = "CharacterSelection";
    public const string GameplayScene = "SampleScene";
    public static CharacterSave Active { get; private set; }
    public static string LastSelectedId { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        Active = null;
        LastSelectedId = null;
    }

    public static void Play(CharacterSave character)
    {
        Active = character;
        LastSelectedId = character.id;
        SceneManager.LoadScene(GameplayScene);
    }

    public static void ReturnToSelection()
    {
        Active = null;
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
