using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// The player's options, saved between sessions. Anything that depends on them reads the
/// values here and listens to <see cref="Changed"/>.
/// </summary>
public static class Settings
{
    public const float MinSensitivity = 0.2f, MaxSensitivity = 3f;
    public const float MinFieldOfView = 55f, MaxFieldOfView = 100f;

    private const string Prefix = "LastSignal.";

    private static bool loaded;
    private static float sensitivity;
    private static bool invertY;
    private static float fieldOfView;
    private static int quality;
    private static bool fullscreen;
    private static float volume;

    /// <summary>Raised after any value changes.</summary>
    public static event Action Changed;

    /// <summary>Multiplies the camera's look speed, for both mouse and stick.</summary>
    public static float Sensitivity { get { Load(); return sensitivity; } set => Set(ref sensitivity, Mathf.Clamp(value, MinSensitivity, MaxSensitivity)); }
    public static bool InvertY { get { Load(); return invertY; } set => Set(ref invertY, value); }
    public static float FieldOfView { get { Load(); return fieldOfView; } set => Set(ref fieldOfView, Mathf.Clamp(value, MinFieldOfView, MaxFieldOfView)); }
    public static readonly string[] GraphicsNames = { "Low", "Medium", "High" };

    /// <summary>0 Low, 1 Medium, 2 High: anti-aliasing, shadow softness and terrain detail.</summary>
    public static int Quality { get { Load(); return quality; } set => Set(ref quality, Mathf.Clamp(value, 0, GraphicsNames.Length - 1)); }
    public static bool Fullscreen { get { Load(); return fullscreen; } set => Set(ref fullscreen, value); }
    /// <summary>Master volume from 0 to 1.</summary>
    public static float Volume { get { Load(); return volume; } set => Set(ref volume, Mathf.Clamp01(value)); }

    private static void Set<T>(ref T field, T value)
    {
        Load();
        if (Equals(field, value))
            return;
        field = value;
        Save();
        Apply();
        Changed?.Invoke();
    }

    private static void Load()
    {
        if (loaded)
            return;
        loaded = true;
        sensitivity = PlayerPrefs.GetFloat(Prefix + "Sensitivity", 1f);
        invertY = PlayerPrefs.GetInt(Prefix + "InvertY", 0) == 1;
        fieldOfView = PlayerPrefs.GetFloat(Prefix + "FieldOfView", 70f);
        quality = PlayerPrefs.GetInt(Prefix + "Graphics", 2);
        fullscreen = PlayerPrefs.GetInt(Prefix + "Fullscreen", Screen.fullScreen ? 1 : 0) == 1;
        volume = PlayerPrefs.GetFloat(Prefix + "Volume", 0.8f);
    }

    private static void Save()
    {
        PlayerPrefs.SetFloat(Prefix + "Sensitivity", sensitivity);
        PlayerPrefs.SetInt(Prefix + "InvertY", invertY ? 1 : 0);
        PlayerPrefs.SetFloat(Prefix + "FieldOfView", fieldOfView);
        PlayerPrefs.SetInt(Prefix + "Graphics", quality);
        PlayerPrefs.SetInt(Prefix + "Fullscreen", fullscreen ? 1 : 0);
        PlayerPrefs.SetFloat(Prefix + "Volume", volume);
        PlayerPrefs.Save();
    }

    /// <summary>Pushes the engine-wide values (quality, window, volume) into Unity.</summary>
    private static void Apply()
    {
        AudioListener.volume = volume;
        ApplyGraphics();
#if !UNITY_EDITOR
        if (Screen.fullScreen != fullscreen)
            Screen.fullScreen = fullscreen;
#endif
    }

    /// <summary>Scene-level quality: camera anti-aliasing, sun shadow softness, terrain detail.</summary>
    private static void ApplyGraphics()
    {
        quality = Mathf.Clamp(quality, 0, GraphicsNames.Length - 1);

        Camera cam = Camera.main;
        if (cam != null && cam.TryGetComponent(out UniversalAdditionalCameraData data))
        {
            data.antialiasing = quality switch
            {
                0 => AntialiasingMode.None,
                1 => AntialiasingMode.FastApproximateAntialiasing,
                _ => AntialiasingMode.SubpixelMorphologicalAntiAliasing,
            };
            data.antialiasingQuality = AntialiasingQuality.High;
        }

        foreach (Light light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (light.type == LightType.Directional && light.shadows != LightShadows.None)
                light.shadows = quality == 0 ? LightShadows.Hard : LightShadows.Soft;

        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            terrain.heightmapPixelError = quality switch { 0 => 12f, 1 => 6f, _ => 2f };
            terrain.basemapDistance = quality switch { 0 => 300f, 1 => 700f, _ => 1500f };
            // The jungle: how far the ground plants reach, how thick they grow, and how soon
            // trees swap to their far-off cards.
            terrain.detailObjectDistance = quality switch { 0 => 30f, 1 => 45f, _ => 60f };
            terrain.detailObjectDensity = quality switch { 0 => 0.5f, 1 => 0.8f, _ => 1f };
            terrain.treeLODBiasMultiplier = quality switch { 0 => 0.6f, 1 => 0.85f, _ => 1f };
        }
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => ApplyGraphics();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        loaded = false;
        Changed = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplyOnBoot()
    {
        Load();
        Apply();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }
}
