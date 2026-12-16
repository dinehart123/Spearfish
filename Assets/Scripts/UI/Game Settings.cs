using System;
using UnityEngine;

/// <summary>
/// The player's settings (Settings menu), saved between sessions in PlayerPrefs. Apply() pushes them into the game:
/// mouse look (PlayerLook), speargun aiming (WeaponAttacks), quality / window / VSync / frame rate, master volume,
/// and the on-screen extras (CatchHud reads ShowCatchPanel / ShowCatchPopups, BoatWaypoint reads ShowBoatMarker).
/// </summary>
public static class GameSettings
{
    const string Prefix = "Spearfish.Settings.";

    // Controls
    public static float MouseSensitivity = 1f;      // multiplier on the look speed the scene was built with
    public static float AimSensitivity = 0.3f;      // look speed while aiming the speargun (share of normal)
    public static bool InvertY = false;
    // Display
    public static int Quality = -1;                 // index into QualitySettings.names; -1 = leave the project's level
    public static bool Fullscreen = true;
    public static bool VSync = true;
    public static int FrameRateCap = 0;             // 0 = no cap
    // Audio
    public static float MasterVolume = 1f;
    // Interface
    public static bool ShowCatchPanel = true;
    public static bool ShowCatchPopups = true;
    public static bool ShowBoatMarker = true;

    public static readonly int[] FrameRateOptions = { 0, 30, 60, 120, 144 };

    /// <summary>Raised after Apply().</summary>
    public static event Action Changed;

    static bool loaded;
    // Look speeds the scene was built with, so the sensitivity setting multiplies them rather than replacing them.
    static PlayerLook baseLook;
    static float baseX, baseY;

    public static void Load()
    {
        MouseSensitivity = PlayerPrefs.GetFloat(Prefix + "MouseSensitivity", 1f);
        AimSensitivity = PlayerPrefs.GetFloat(Prefix + "AimSensitivity", 0.3f);
        InvertY = PlayerPrefs.GetInt(Prefix + "InvertY", 0) == 1;
        Quality = PlayerPrefs.GetInt(Prefix + "Quality", -1);
        Fullscreen = PlayerPrefs.GetInt(Prefix + "Fullscreen", 1) == 1;
        VSync = PlayerPrefs.GetInt(Prefix + "VSync", 1) == 1;
        FrameRateCap = PlayerPrefs.GetInt(Prefix + "FrameRateCap", 0);
        MasterVolume = PlayerPrefs.GetFloat(Prefix + "MasterVolume", 1f);
        ShowCatchPanel = PlayerPrefs.GetInt(Prefix + "ShowCatchPanel", 1) == 1;
        ShowCatchPopups = PlayerPrefs.GetInt(Prefix + "ShowCatchPopups", 1) == 1;
        ShowBoatMarker = PlayerPrefs.GetInt(Prefix + "ShowBoatMarker", 1) == 1;
        loaded = true;
    }

    public static void EnsureLoaded() { if (!loaded) Load(); }

    public static void Save()
    {
        PlayerPrefs.SetFloat(Prefix + "MouseSensitivity", MouseSensitivity);
        PlayerPrefs.SetFloat(Prefix + "AimSensitivity", AimSensitivity);
        PlayerPrefs.SetInt(Prefix + "InvertY", InvertY ? 1 : 0);
        PlayerPrefs.SetInt(Prefix + "Quality", Quality);
        PlayerPrefs.SetInt(Prefix + "Fullscreen", Fullscreen ? 1 : 0);
        PlayerPrefs.SetInt(Prefix + "VSync", VSync ? 1 : 0);
        PlayerPrefs.SetInt(Prefix + "FrameRateCap", FrameRateCap);
        PlayerPrefs.SetFloat(Prefix + "MasterVolume", MasterVolume);
        PlayerPrefs.SetInt(Prefix + "ShowCatchPanel", ShowCatchPanel ? 1 : 0);
        PlayerPrefs.SetInt(Prefix + "ShowCatchPopups", ShowCatchPopups ? 1 : 0);
        PlayerPrefs.SetInt(Prefix + "ShowBoatMarker", ShowBoatMarker ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static void ResetToDefaults()
    {
        foreach (var k in new[] { "MouseSensitivity", "AimSensitivity", "InvertY", "Quality", "Fullscreen", "VSync", "FrameRateCap",
                                  "MasterVolume", "ShowCatchPanel", "ShowCatchPopups", "ShowBoatMarker" })
            PlayerPrefs.DeleteKey(Prefix + k);
        Load();
        Apply();
    }

    /// <summary>Pushes the settings into the game (call after changing any).</summary>
    public static void Apply()
    {
        EnsureLoaded();

        var look = UnityEngine.Object.FindAnyObjectByType<PlayerLook>(FindObjectsInactive.Include);
        if (look != null)
        {
            if (look != baseLook) { baseLook = look; baseX = Mathf.Abs(look.x_sensitivity); baseY = Mathf.Abs(look.y_sensitivity); }
            look.x_sensitivity = baseX * MouseSensitivity;
            look.y_sensitivity = baseY * MouseSensitivity * (InvertY ? -1f : 1f);   // negative = inverted up/down
        }
        var attacks = UnityEngine.Object.FindAnyObjectByType<WeaponAttacks>(FindObjectsInactive.Include);
        if (attacks != null) attacks.aimSensitivity = Mathf.Clamp(AimSensitivity, 0.05f, 1f);

        if (Quality >= 0 && Quality < QualitySettings.names.Length && QualitySettings.GetQualityLevel() != Quality)
            QualitySettings.SetQualityLevel(Quality, true);
        QualitySettings.vSyncCount = VSync ? 1 : 0;                         // after the quality level, which resets it
        Application.targetFrameRate = FrameRateCap > 0 ? FrameRateCap : -1;  // only matters with VSync off
        if (!Application.isEditor)
            Screen.fullScreenMode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;

        AudioListener.volume = Mathf.Clamp01(MasterVolume);
        Changed?.Invoke();
    }

    public static string QualityName(int i)
    {
        var names = QualitySettings.names;
        if (i < 0 || i >= names.Length) i = QualitySettings.GetQualityLevel();
        return i >= 0 && i < names.Length ? names[i] : "Default";
    }

    public static string FrameRateName(int cap) => cap > 0 ? cap + " fps" : "No cap";
}
