using System.Collections.Generic;
using UnityEngine;

public static class GameSettings
{
    public const float InterfaceScale = 0.85f;
    private const string WidthKey = "Settings.Display.Width";
    private const string HeightKey = "Settings.Display.Height";
    private const string ModeKey = "Settings.Display.Mode";
    private const string NameKey = "Settings.Gameplay.ShowNickname";
    private static Vector2Int desktopResolution;

    public static Vector2Int DesktopResolution
    {
        get
        {
            if (desktopResolution.x <= 0 || desktopResolution.y <= 0)
                ReadDesktopResolution();
            return desktopResolution;
        }
    }
    public static Vector2Int Resolution => new(
        PlayerPrefs.GetInt(WidthKey, DesktopResolution.x),
        PlayerPrefs.GetInt(HeightKey, DesktopResolution.y));
    public static FullScreenMode Mode => (FullScreenMode)PlayerPrefs.GetInt(ModeKey, (int)FullScreenMode.ExclusiveFullScreen);
    public static bool ShowNickname => PlayerPrefs.GetInt(NameKey, 1) != 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        ReadDesktopResolution();
        ApplyDisplay();
    }

    private static void ReadDesktopResolution()
    {
        desktopResolution = new Vector2Int(Display.main.systemWidth, Display.main.systemHeight);
        if (desktopResolution.x <= 0 || desktopResolution.y <= 0)
            desktopResolution = new Vector2Int(1920, 1080);
    }

    public static List<Vector2Int> ResolutionOptions()
    {
        var options = new List<Vector2Int>
        {
            new(3840, 2160), new(2560, 1440), new(1920, 1080), new(1280, 720)
        };
        if (!options.Contains(DesktopResolution))
            options.Add(DesktopResolution);
        options.Sort((a, b) => ((long)b.x * b.y).CompareTo((long)a.x * a.y));
        return options;
    }

    public static void SetResolution(Vector2Int resolution)
    {
        PlayerPrefs.SetInt(WidthKey, resolution.x);
        PlayerPrefs.SetInt(HeightKey, resolution.y);
        SaveDisplay();
    }

    public static void SetMode(FullScreenMode mode)
    {
        PlayerPrefs.SetInt(ModeKey, (int)mode);
        SaveDisplay();
    }

    public static void ToggleNickname()
    {
        PlayerPrefs.SetInt(NameKey, ShowNickname ? 0 : 1);
        PlayerPrefs.Save();
    }

    public static void Reset()
    {
        PlayerPrefs.DeleteKey(WidthKey);
        PlayerPrefs.DeleteKey(HeightKey);
        PlayerPrefs.DeleteKey(ModeKey);
        PlayerPrefs.DeleteKey(NameKey);
        SaveDisplay();
    }

    private static void SaveDisplay()
    {
        PlayerPrefs.Save();
        ApplyDisplay();
    }

    private static void ApplyDisplay()
    {
        if (Application.isEditor)
            return;

        Vector2Int size = Resolution;
        FullScreenMode mode = Mode;
        if (mode == FullScreenMode.ExclusiveFullScreen && Application.platform != RuntimePlatform.WindowsPlayer)
            mode = FullScreenMode.FullScreenWindow;
        Screen.SetResolution(size.x, size.y, mode);
    }
}
