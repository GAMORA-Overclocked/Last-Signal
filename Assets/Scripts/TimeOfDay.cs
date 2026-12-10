using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The island's clock. Each step of the rescue moves the day on: a hot afternoon, golden
/// hour, sunset, then night for the final transmission. Drives the sun (or moon), the
/// procedural sky, ambient light, fog, the sea's sky reflection and a colour grade.
/// </summary>
public class TimeOfDay : MonoBehaviour
{
    [Serializable]
    public struct Preset
    {
        public string name;
        [Tooltip("Degrees above the horizon.")] public float elevation;
        [Tooltip("Compass direction the light comes from.")] public float azimuth;
        public Color lightColor;
        public float lightIntensity;
        public Color zenith;
        public Color horizon;
        public Color ground;
        public Color sunGlow;
        public Color cloudLit;
        public Color cloudShade;
        [Range(0f, 1f)] public float cloudCover;
        public Color ambientSky;
        public Color ambientEquator;
        public Color ambientGround;
        public float fogDensity;
        [Range(0f, 1f)] public float stars;
        public float exposure;
        public float saturation;
        public Color colorFilter;
        [Tooltip("1 when the light is the moon rather than the sun.")] [Range(0f, 1f)] public float moon;
    }

    [SerializeField] private Light sun;
    [SerializeField] private Material skyMaterial;
    [Tooltip("Seconds to blend from one time of day to the next.")]
    [SerializeField, Min(0.1f)] private float transitionTime = 25f;
    [SerializeField] private Preset[] presets = DefaultPresets();

    private static readonly int SunDir = Shader.PropertyToID("_LS_SunDir");
    private static readonly int MoonDir = Shader.PropertyToID("_LS_MoonDir");
    private static readonly int Zenith = Shader.PropertyToID("_LS_Zenith");
    private static readonly int Horizon = Shader.PropertyToID("_LS_Horizon");
    private static readonly int Ground = Shader.PropertyToID("_LS_Ground");
    private static readonly int SunColor = Shader.PropertyToID("_LS_SunColor");
    private static readonly int SunGlow = Shader.PropertyToID("_LS_SunGlow");
    private static readonly int CloudLit = Shader.PropertyToID("_LS_CloudLit");
    private static readonly int CloudShade = Shader.PropertyToID("_LS_CloudShade");
    private static readonly int CloudCover = Shader.PropertyToID("_LS_CloudCover");
    private static readonly int Stars = Shader.PropertyToID("_LS_Stars");
    private static readonly int Moon = Shader.PropertyToID("_LS_Moon");
    private static readonly int Glow = Shader.PropertyToID("_LS_Glow");
    private static readonly int OceanHorizon = Shader.PropertyToID("_HorizonColor");
    private static readonly int OceanFoam = Shader.PropertyToID("_FoamColor");
    private static readonly int OceanReflection = Shader.PropertyToID("_ReflectionStrength");

    private float position;
    private float target;
    private Renderer[] oceans;
    private MaterialPropertyBlock block;
    private ColorAdjustments grade;
    private SplitToning tone;
    private Color oceanHorizonBase;
    private Color oceanFoamBase;
    private float oceanReflectionBase = 0.7f;

    public static TimeOfDay Instance { get; private set; }

    /// <summary>0 afternoon, 1 golden hour, 2 sunset, 3 night (fractions while blending).</summary>
    public float Position => position;

    public bool IsNight => position > presets.Length - 1.5f;

    private void Awake()
    {
        Instance = this;
        if (sun == null)
            sun = RenderSettings.sun;
        if (skyMaterial != null)
            RenderSettings.skybox = skyMaterial;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;

        block = new MaterialPropertyBlock();
        var found = new System.Collections.Generic.List<Renderer>();
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r.sharedMaterial != null && r.sharedMaterial.shader.name == "Last Signal/Ocean")
            {
                found.Add(r);
                oceanHorizonBase = r.sharedMaterial.GetColor(OceanHorizon);
                oceanFoamBase = r.sharedMaterial.GetColor(OceanFoam);
                oceanReflectionBase = r.sharedMaterial.GetFloat(OceanReflection);
            }
        }
        oceans = found.ToArray();

        // A colour grade of our own on top of the level's profile, created at runtime so no
        // asset changes while playing.
        var volume = gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 5f;
        volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
        volume.profile.name = "Time Of Day Grade";
        grade = volume.profile.Add<ColorAdjustments>(true);
        tone = volume.profile.Add<SplitToning>(true);

        position = target = TargetFor(QuestManager.Instance);
        Apply();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        target = TargetFor(QuestManager.Instance);
        if (!Mathf.Approximately(position, target))
            position = Mathf.MoveTowards(position, target, Time.deltaTime / transitionTime);
        Apply();
    }

    private static float TargetFor(QuestManager quest)
    {
        if (quest == null)
            return 0f;
        return quest.Current switch
        {
            QuestManager.Stage.FindParts => 0f,
            // Sunset while you repair the radio; night falls as you set out for the fuel, so the
            // walk to the oruwa wreck and everything after it happens in the dark.
            QuestManager.Stage.RepairRadio => 1.6f,
            _ => 3f,
        };
    }

    /// <summary>Jumps straight to a time of day (used by the setup tool and testing).</summary>
    public void JumpTo(float value)
    {
        position = target = Mathf.Clamp(value, 0f, presets.Length - 1);
        Apply();
    }

    private void Apply()
    {
        if (presets == null || presets.Length == 0)
            return;

        int a = Mathf.Clamp(Mathf.FloorToInt(position), 0, presets.Length - 1);
        int b = Mathf.Min(a + 1, presets.Length - 1);
        float t = Mathf.SmoothStep(0f, 1f, position - a);
        Preset p = Blend(presets[a], presets[b], t);

        // The light: the sun by day, the moon at night, so shadows still read.
        Quaternion rotation = Quaternion.Euler(p.elevation, p.azimuth, 0f);
        if (sun != null)
        {
            sun.transform.rotation = rotation;
            sun.color = p.lightColor;
            sun.intensity = p.lightIntensity;
        }

        Vector3 toLight = -(rotation * Vector3.forward);
        // By day the light is the sun. As night falls the sun sinks below the horizon while
        // the light swings round to become the moon.
        Vector3 sunDir = -(Quaternion.Euler(Mathf.Lerp(p.elevation, -25f, p.moon), p.azimuth, 0f) * Vector3.forward);
        Vector3 moonDir = Vector3.Lerp(-sunDir, toLight, p.moon).normalized;
        Shader.SetGlobalVector(SunDir, sunDir);
        Shader.SetGlobalVector(MoonDir, moonDir);
        Shader.SetGlobalColor(Zenith, p.zenith);
        Shader.SetGlobalColor(Horizon, p.horizon);
        Shader.SetGlobalColor(Ground, p.ground);
        Shader.SetGlobalColor(SunColor, p.lightColor * (1f - p.moon));
        Shader.SetGlobalColor(SunGlow, p.sunGlow);
        Shader.SetGlobalColor(CloudLit, p.cloudLit);
        Shader.SetGlobalColor(CloudShade, p.cloudShade);
        Shader.SetGlobalFloat(CloudCover, p.cloudCover);
        Shader.SetGlobalFloat(Stars, p.stars);
        Shader.SetGlobalFloat(Moon, p.moon);
        // The shore only starts to glow once it is properly dark.
        Shader.SetGlobalFloat(Glow, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.4f, 3f, position)));

        RenderSettings.ambientSkyColor = p.ambientSky;
        RenderSettings.ambientEquatorColor = p.ambientEquator;
        RenderSettings.ambientGroundColor = p.ambientGround;
        // Fog leans toward the sky's colour so warm horizons don't tint the whole island.
        RenderSettings.fogColor = Color.Lerp(p.horizon, p.ambientSky, 0.35f);
        RenderSettings.fogDensity = p.fogDensity;

        if (oceans != null && oceans.Length > 0)
        {
            // Reflect the sky's horizon, and keep the foam from glowing white at night.
            // With the sun low, the water body goes dark, so let it mirror more of the sky.
            float lowSun = (1f - Mathf.Clamp01(p.elevation / 30f)) * (1f - p.moon);
            Color reflect = Color.Lerp(oceanHorizonBase, Color.Lerp(p.horizon, p.zenith, 0.35f + 0.25f * lowSun), 0.7f);
            float reflection = Mathf.Lerp(oceanReflectionBase, 1f, lowSun);
            float light = Mathf.Clamp01(p.lightIntensity * 0.7f + 0.15f);
            Color foam = new Color(oceanFoamBase.r * light, oceanFoamBase.g * light, oceanFoamBase.b * light, oceanFoamBase.a);
            foreach (Renderer r in oceans)
            {
                if (r == null)
                    continue;
                r.GetPropertyBlock(block);
                block.SetColor(OceanHorizon, reflect);
                block.SetColor(OceanFoam, foam);
                block.SetFloat(OceanReflection, reflection);
                r.SetPropertyBlock(block);
            }
        }

        if (grade != null)
        {
            // + the lift the level's profile gives ACES tone mapping, which this overrides.
            grade.postExposure.Override(p.exposure + 0.35f);
            grade.saturation.Override(p.saturation);
            grade.colorFilter.Override(p.colorFilter);
            grade.contrast.Override(8f);
        }

        if (tone != null)
        {
            // Teal in the shadows, warm in the light: subtle at noon, strong as the sun
            // sinks, and cold moonlight at night.
            float lowSun = (1f - Mathf.Clamp01(p.elevation / 40f)) * (1f - p.moon);
            Color grey = new Color(0.5f, 0.5f, 0.5f);
            Color shadows = Color.Lerp(Hex("#3E7C8C"), Hex("#304C86"), p.moon);
            Color highlights = Color.Lerp(Hex("#FFC48A"), Hex("#B8C8FF"), p.moon);
            float amount = Mathf.Lerp(0.25f, 0.6f, Mathf.Max(lowSun, p.moon * 0.8f));
            tone.shadows.Override(Color.Lerp(grey, shadows, amount));
            tone.highlights.Override(Color.Lerp(grey, highlights, amount * 0.8f));
            tone.balance.Override(Mathf.Lerp(10f, -15f, p.moon));
        }
    }

    private static Preset Blend(Preset a, Preset b, float t)
    {
        return new Preset
        {
            elevation = Mathf.Lerp(a.elevation, b.elevation, t),
            azimuth = Mathf.LerpAngle(a.azimuth, b.azimuth, t),
            lightColor = Color.Lerp(a.lightColor, b.lightColor, t),
            lightIntensity = Mathf.Lerp(a.lightIntensity, b.lightIntensity, t),
            zenith = Color.Lerp(a.zenith, b.zenith, t),
            horizon = Color.Lerp(a.horizon, b.horizon, t),
            ground = Color.Lerp(a.ground, b.ground, t),
            sunGlow = Color.Lerp(a.sunGlow, b.sunGlow, t),
            cloudLit = Color.Lerp(a.cloudLit, b.cloudLit, t),
            cloudShade = Color.Lerp(a.cloudShade, b.cloudShade, t),
            cloudCover = Mathf.Lerp(a.cloudCover, b.cloudCover, t),
            ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, t),
            ambientEquator = Color.Lerp(a.ambientEquator, b.ambientEquator, t),
            ambientGround = Color.Lerp(a.ambientGround, b.ambientGround, t),
            fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, t),
            stars = Mathf.Lerp(a.stars, b.stars, t),
            exposure = Mathf.Lerp(a.exposure, b.exposure, t),
            saturation = Mathf.Lerp(a.saturation, b.saturation, t),
            colorFilter = Color.Lerp(a.colorFilter, b.colorFilter, t),
            moon = Mathf.Lerp(a.moon, b.moon, t),
        };
    }

    private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;

    public static Preset[] DefaultPresets() => new[]
    {
        new Preset
        {
            name = "Afternoon", elevation = 42f, azimuth = 215f,
            lightColor = Hex("#FFF1DC"), lightIntensity = 1.6f,
            zenith = Hex("#2F6FB8"), horizon = Hex("#B9D6E6"), ground = Hex("#5D8A99"),
            sunGlow = Hex("#5A4A30"), cloudLit = Hex("#FFFFFF"), cloudShade = Hex("#9AA9B8"), cloudCover = 0.42f,
            ambientSky = Hex("#8FB3D6"), ambientEquator = Hex("#A9B8B0"), ambientGround = Hex("#6B6450"),
            fogDensity = 0.0011f, stars = 0f, exposure = 0f, saturation = 8f, colorFilter = Hex("#FFFBF4"), moon = 0f,
        },
        new Preset
        {
            name = "Golden hour", elevation = 16f, azimuth = 240f,
            lightColor = Hex("#FFC98A"), lightIntensity = 1.45f,
            zenith = Hex("#3B6AA8"), horizon = Hex("#F0C9A0"), ground = Hex("#6E7F86"),
            sunGlow = Hex("#B0702E"), cloudLit = Hex("#FFE2BE"), cloudShade = Hex("#8E8796"), cloudCover = 0.48f,
            ambientSky = Hex("#8BA4C4"), ambientEquator = Hex("#C9A98A"), ambientGround = Hex("#6A5844"),
            fogDensity = 0.0014f, stars = 0f, exposure = 0.05f, saturation = 12f, colorFilter = Hex("#FFF2E2"), moon = 0f,
        },
        new Preset
        {
            name = "Sunset", elevation = 3f, azimuth = 255f,
            lightColor = Hex("#FF9A5C"), lightIntensity = 1.2f,
            zenith = Hex("#2E4682"), horizon = Hex("#E9A07A"), ground = Hex("#4A4E63"),
            sunGlow = Hex("#E0602A"), cloudLit = Hex("#FFB08A"), cloudShade = Hex("#5E4A66"), cloudCover = 0.5f,
            ambientSky = Hex("#5C6A9A"), ambientEquator = Hex("#B07A66"), ambientGround = Hex("#43363A"),
            fogDensity = 0.0013f, stars = 0.05f, exposure = 0.1f, saturation = 6f, colorFilter = Hex("#FFF0EA"), moon = 0f,
        },
        new Preset
        {
            name = "Night", elevation = 38f, azimuth = 60f,
            lightColor = Hex("#9DB4FF"), lightIntensity = 0.38f,
            zenith = Hex("#050A1A"), horizon = Hex("#1A2742"), ground = Hex("#0A1020"),
            sunGlow = Hex("#000000"), cloudLit = Hex("#3A4766"), cloudShade = Hex("#0D1324"), cloudCover = 0.3f,
            ambientSky = Hex("#2A3A66"), ambientEquator = Hex("#1F2A44"), ambientGround = Hex("#0E1220"),
            fogDensity = 0.0016f, stars = 1f, exposure = 0.35f, saturation = -10f, colorFilter = Hex("#DDE6FF"), moon = 1f,
        },
    };
}
