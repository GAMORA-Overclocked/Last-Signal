using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// What the sea looks and sounds like from inside it. While the camera is below the water
/// surface: thick blue-green fog, a tinted and gently warped picture, muffled sound, rising
/// bubbles, shafts of light from the surface and caustics rippling over the sea floor.
/// Also shows the breath meter, and blacks the player out when it runs dry.
/// Added to the player's camera automatically when a level with a player loads.
/// </summary>
[RequireComponent(typeof(Camera))]
public class UnderwaterEffect : MonoBehaviour
{
    private static readonly Color WaterColor = new Color(0.03f, 0.23f, 0.33f);
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int CausticTimeId = Shader.PropertyToID("_CausticTime");

    // Unity's fog stays on underwater only to hand the water colour to the ocean's underside;
    // the real murk is UnderwaterFogPass. Exponential squared is the fog mode the scenes use,
    // so its shader variants are kept in builds.
    private const float FogDensity = 0.004f;
    // Light lost per metre (red first) and how thickly the water scatters, per metre.
    private static readonly Vector4 Absorb = new Vector4(0.2f, 0.055f, 0.035f, 0.085f);
    private const int ShaftCount = 9;
    private const float ShaftRange = 14f;

    private Camera cam;
    private ThirdPersonController player;
    private Light sun;
    private UniversalAdditionalLightData sunData;

    private Volume volume;
    private Material fogMaterial;
    private UnderwaterFogPass fogPass;
    private LensDistortion lens;
    private AudioLowPassFilter lowPass;
    private ParticleSystem specks;
    private ParticleSystem.EmissionModule speckEmission;
    private ParticleSystem breath;
    private float nextBreath;
    private Transform[] shafts;
    private Vector2[] shaftAnchors;
    private MeshRenderer[] shaftRenderers;
    private MaterialPropertyBlock shaftBlock;
    private Material causticMaterial;
    private RenderTexture caustics;

    private CanvasGroup breathGroup;
    private RectTransform breathFill;
    private Image breathImage;

    private float blend;
    private bool under;
    // 1 right as the eyes cross the surface, fading to 0: a ripple of the lens and the
    // last of the water running off it.
    private float splash;

    // What we change, saved on the way in so it can be put back on the way out.
    private bool savedFog;
    private FogMode savedFogMode;
    private float savedFogDensity;
    private Color savedFogColor;
    private CameraClearFlags savedClear;
    private Color savedBackground;
    private Texture savedCookie;
    private Vector2 savedCookieSize;

    public static bool CameraUnderwater { get; private set; }

    // ---------- Installing ----------

    private static bool installed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        installed = false;
        CameraUnderwater = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (!installed)
        {
            installed = true;
            SceneManager.sceneLoaded += (scene, mode) => Attach();
        }
        Attach();
    }

    private static void Attach()
    {
        if (FindFirstObjectByType<ThirdPersonController>() == null)
            return;
        var rig = FindFirstObjectByType<ThirdPersonCamera>();
        Camera camera = rig != null ? rig.GetComponent<Camera>() : Camera.main;
        if (camera != null && camera.GetComponent<UnderwaterEffect>() == null)
            camera.gameObject.AddComponent<UnderwaterEffect>();
    }

    // ---------- Setup ----------

    private void Awake()
    {
        cam = GetComponent<Camera>();
        player = FindFirstObjectByType<ThirdPersonController>();
        sun = RenderSettings.sun;
        if (sun != null)
            sunData = sun.GetComponent<UniversalAdditionalLightData>();

        BuildVolume();
        var fogShader = Resources.Load<Shader>("UnderwaterFog");
        if (fogShader != null)
        {
            fogMaterial = CoreUtils.CreateEngineMaterial(fogShader);
            fogPass = new UnderwaterFogPass(fogMaterial);
            RenderPipelineManager.beginCameraRendering += QueueFog;
        }
        var listener = FindFirstObjectByType<AudioListener>();
        if (listener != null)
        {
            lowPass = listener.GetComponent<AudioLowPassFilter>();
            if (lowPass == null)
                lowPass = listener.gameObject.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = 22000f;
        }
        BuildBubbles();
        BuildShafts();
        BuildCaustics();
        BuildBreathMeter();
    }

    private void OnEnable()
    {
        if (player != null)
            player.OutOfBreath += OnOutOfBreath;
    }

    private void OnDisable()
    {
        if (player != null)
            player.OutOfBreath -= OnOutOfBreath;
        if (under)
            Leave();
    }

    private void OnDestroy()
    {
        RenderPipelineManager.beginCameraRendering -= QueueFog;
        CoreUtils.Destroy(fogMaterial);
        if (caustics != null)
            caustics.Release();
        if (breathGroup != null)
            Destroy(breathGroup.gameObject);
    }

    private void QueueFog(ScriptableRenderContext context, Camera rendering)
    {
        if (!under || rendering != cam || fogPass == null)
            return;
        var data = rendering.GetUniversalAdditionalCameraData();
        if (data != null && data.scriptableRenderer != null)
            data.scriptableRenderer.EnqueuePass(fogPass);
    }

    private static void OnOutOfBreath()
    {
        Blackout.AtCamp("Your lungs give out. The tide carries you back to the camp.");
    }

    private void BuildVolume()
    {
        volume = gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 20f;
        volume.weight = 0f;
        volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
        volume.profile.name = "Underwater";

        var grade = volume.profile.Add<ColorAdjustments>(true);
        // Red light is the first to go underwater: everything turns blue-cyan.
        grade.colorFilter.Override(new Color(0.7f, 0.93f, 1f));
        grade.saturation.Override(-8f);
        grade.contrast.Override(8f);

        lens = volume.profile.Add<LensDistortion>(true);
        lens.intensity.Override(-0.12f);

        var vignette = volume.profile.Add<Vignette>(true);
        vignette.color.Override(new Color(0f, 0.05f, 0.07f));
        vignette.intensity.Override(0.42f);
        vignette.smoothness.Override(0.6f);

        var aberration = volume.profile.Add<ChromaticAberration>(true);
        aberration.intensity.Override(0.15f);
    }

    private void BuildBubbles()
    {
        var shader = Resources.Load<Shader>("Bubble");
        Material material = shader != null ? new Material(shader) { name = "Bubble" } : null;

        // Specks of sand and plankton hanging in the water, the cue that you are inside it.
        specks = NewParticles("Marine Snow", new Vector3(0f, 0f, 3f), material);
        var main = specks.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.05f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.025f);
        main.startColor = new Color(0.7f, 0.9f, 0.95f, 0.35f);
        main.gravityModifier = 0.002f;
        main.maxParticles = 600;
        var shape = specks.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 6f;
        var noise = specks.noise;
        noise.enabled = true;
        noise.strength = 0.06f;
        noise.frequency = 0.4f;
        speckEmission = specks.emission;
        speckEmission.rateOverTime = 0f;
        specks.Play();

        // Breath let out every few seconds, rising past the face.
        breath = NewParticles("Breath Bubbles", new Vector3(0f, -0.15f, 0.25f), material);
        main = breath.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.05f);
        main.startColor = new Color(0.8f, 0.95f, 1f, 0.7f);
        main.gravityModifier = -0.25f;
        main.maxParticles = 120;
        shape = breath.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.06f;
        noise = breath.noise;
        noise.enabled = true;
        noise.strength = 0.4f;
        noise.frequency = 2f;
        var emission = breath.emission;
        emission.rateOverTime = 0f;
        breath.Play();
    }

    private ParticleSystem NewParticles(string name, Vector3 localPosition, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPosition;
        var system = go.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.playOnAwake = false;
        if (material != null)
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        return system;
    }

    private void BuildShafts()
    {
        var shader = Resources.Load<Shader>("Beam");
        shafts = new Transform[ShaftCount];
        shaftAnchors = new Vector2[ShaftCount];
        shaftRenderers = new MeshRenderer[ShaftCount];
        shaftBlock = new MaterialPropertyBlock();
        if (shader == null)
            return;

        var material = new Material(shader) { name = "Light Shaft" };
        var root = new GameObject("Underwater Light Shafts").transform;
        var random = new System.Random(7);
        for (int i = 0; i < ShaftCount; i++)
        {
            float length = 14f + (float)random.NextDouble() * 10f;
            float width = 0.5f + (float)random.NextDouble() * 0.9f;
            var shaft = new GameObject("Shaft");
            shaft.transform.SetParent(root, false);
            shaft.AddComponent<MeshFilter>().sharedMesh = RescueLight.Cone(length, width, 0.04f);
            var renderer = shaft.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            shafts[i] = shaft.transform;
            shaftRenderers[i] = renderer;
            shaftAnchors[i] = new Vector2((float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f) * ShaftRange;
        }
    }

    private void BuildCaustics()
    {
        var shader = Resources.Load<Shader>("Caustics");
        if (shader == null || sun == null)
            return;
        causticMaterial = new Material(shader) { name = "Caustics" };
        caustics = new RenderTexture(256, 256, 0, RenderTextureFormat.ARGB32)
        {
            name = "Caustics",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear,
        };
        caustics.Create();
    }

    private void BuildBreathMeter()
    {
        var go = new GameObject("Breath Meter");
        RectTransform root = UIKit.Canvas(go, 12);
        breathGroup = go.AddComponent<CanvasGroup>();
        breathGroup.alpha = 0f;
        breathGroup.blocksRaycasts = false;
        breathGroup.interactable = false;

        RectTransform block = UIKit.Empty("Breath", root);
        // Above the control-hint card, which also sits at the bottom centre.
        UIKit.Place(block, new Vector2(0.5f, 0f), new Vector2(0f, 240f), new Vector2(360f, 40f));
        Text label = UIKit.Label("Label", block, "BREATH", UIKit.Bold, 20, UIKit.Text, TextAnchor.MiddleCenter);
        UIKit.Row(label.rectTransform, 0f, 0f, 0f, 22f);

        RectTransform track = UIKit.Box("Track", block, UIKit.Slab);
        UIKit.Row(track, 0f, 28f, 0f, 9f);
        breathFill = UIKit.Box("Fill", track, new Color(0.55f, 0.85f, 0.9f));
        breathFill.anchorMin = Vector2.zero;
        breathFill.anchorMax = Vector2.one;
        breathFill.offsetMin = breathFill.offsetMax = Vector2.zero;
        breathImage = breathFill.GetComponent<Image>();
    }

    // ---------- Every frame ----------

    // LateUpdate, so this wins over TimeOfDay, which sets the fog in Update.
    private void LateUpdate()
    {
        Vector3 eye = transform.position;
        bool hasWater = WaterVolume.TryGetSurface(eye, out float surface);
        // A thin dead band round the surface, so the view can't flicker in and out while
        // the eyes ride the swell right at the waterline.
        bool nowUnder = hasWater && eye.y < surface + (under ? 0.03f : -0.03f);
        if (nowUnder != under)
        {
            if (nowUnder)
                Enter();
            else
                Leave();
        }

        // Plunging in fills the view at once; coming up, the tint drains off over half a second
        // like water running off the eyes.
        blend = Mathf.MoveTowards(blend, under ? 1f : 0f, Time.deltaTime * (under ? 7f : 1.8f));
        splash = Mathf.MoveTowards(splash, 0f, Time.deltaTime * 1.6f);
        volume.weight = Mathf.Max(blend, splash * 0.6f);
        if (lowPass != null)
            lowPass.cutoffFrequency = Mathf.Lerp(22000f, 700f, Mathf.Sqrt(under ? blend : blend * blend));
        if (!under)
            lens.intensity.Override(-0.12f - 0.25f * splash * Mathf.Sin(splash * 9f));

        if (under)
            UpdateUnderwater(surface, surface - eye.y);

        UpdateBreathMeter();
    }

    private void Enter()
    {
        under = true;
        CameraUnderwater = true;
        nextBreath = Time.time + 0.9f;
        splash = 1f;
        // Fill the water around the view straight away, rather than letting it trickle in,
        // with a rush of air bubbles from the plunge.
        specks.Emit(250);
        breath.Emit(45);
        savedFog = RenderSettings.fog;
        savedFogMode = RenderSettings.fogMode;
        savedFogDensity = RenderSettings.fogDensity;
        savedFogColor = RenderSettings.fogColor;
        savedClear = cam.clearFlags;
        savedBackground = cam.backgroundColor;
        if (sun != null)
        {
            savedCookie = sun.cookie;
            if (sunData != null)
                savedCookieSize = sunData.lightCookieSize;
            if (caustics != null)
            {
                sun.cookie = caustics;
                if (sunData != null)
                    sunData.lightCookieSize = new Vector2(7f, 7f);
            }
        }

        foreach (MeshRenderer r in shaftRenderers)
            if (r != null)
                r.enabled = true;
    }

    private void Leave()
    {
        under = false;
        splash = 1f;
        CameraUnderwater = false;
        RenderSettings.fog = savedFog;
        RenderSettings.fogMode = savedFogMode;
        RenderSettings.fogDensity = savedFogDensity;
        RenderSettings.fogColor = savedFogColor;
        cam.clearFlags = savedClear;
        cam.backgroundColor = savedBackground;
        if (sun != null)
        {
            sun.cookie = savedCookie;
            if (sunData != null)
                sunData.lightCookieSize = savedCookieSize;
        }

        foreach (MeshRenderer r in shaftRenderers)
            if (r != null)
                r.enabled = false;
        speckEmission.rateOverTime = 0f;
    }

    private void UpdateUnderwater(float surface, float depthBelow)
    {
        // Light from above: full in the day, a faint moonlit glow at night, and darker the deeper you go.
        float daylight = sun != null ? Mathf.Clamp01(sun.intensity * 0.75f + 0.08f) : 1f;
        float deep = Mathf.Lerp(1f, 0.4f, Mathf.Clamp01(depthBelow / 18f));
        Color fog = WaterColor * daylight * deep;
        fog.a = 1f;

        if (fogPass != null)
            fogPass.Set(fog, Absorb, deep);

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = FogDensity;
        RenderSettings.fogColor = fog;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = fog;

        lens.intensity.Override(-0.12f - 0.3f * splash * Mathf.Sin(splash * 9f) + Mathf.Sin(Time.time * 1.3f) * 0.035f);

        speckEmission.rateOverTime = 60f;
        if (Time.time > nextBreath)
        {
            nextBreath = Time.time + Random.Range(2.8f, 4.5f);
            breath.Emit(Random.Range(6, 14));
        }

        // Caustics, re-drawn each frame while they are on the sun.
        if (caustics != null)
        {
            causticMaterial.SetFloat(CausticTimeId, Time.time);
            Graphics.Blit(null, caustics, causticMaterial);
            caustics.IncrementUpdateCount();
        }

        UpdateShafts(surface, daylight);
    }

    private void UpdateShafts(float surface, float daylight)
    {
        if (shafts == null || sun == null)
            return;

        // The sun's direction, bent steeper as it enters the water.
        Vector3 down = sun.transform.forward;
        down.y = -Mathf.Abs(down.y) - 1.4f;
        down.Normalize();
        Quaternion rotation = Quaternion.LookRotation(down);
        Vector3 eye = transform.position;

        for (int i = 0; i < shafts.Length; i++)
        {
            if (shafts[i] == null)
                continue;
            // Each shaft keeps its own spot in the world and wraps round the camera when left behind.
            float x = eye.x + Mathf.Repeat(shaftAnchors[i].x - eye.x + ShaftRange, ShaftRange * 2f) - ShaftRange;
            float z = eye.z + Mathf.Repeat(shaftAnchors[i].y - eye.z + ShaftRange, ShaftRange * 2f) - ShaftRange;
            shafts[i].SetPositionAndRotation(new Vector3(x, surface - 0.1f, z), rotation);

            float flicker = 0.6f + 0.4f * Mathf.Sin(Time.time * (0.5f + i * 0.13f) + i * 1.7f);
            shaftBlock.SetColor(ColorId, new Color(0.45f, 0.85f, 0.9f, 0.09f * flicker * daylight));
            shaftRenderers[i].SetPropertyBlock(shaftBlock);
        }
    }

    private void UpdateBreathMeter()
    {
        if (player == null || breathGroup == null)
            return;

        float breath = player.Breath01;
        bool show = player.IsHeadUnderwater || breath < 0.995f;
        breathGroup.alpha = Mathf.MoveTowards(breathGroup.alpha, show ? 1f : 0f, Time.deltaTime * 3f);
        breathFill.anchorMax = new Vector2(breath, 1f);

        Color calm = new Color(0.55f, 0.85f, 0.9f);
        if (breath < 0.3f)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
            breathImage.color = Color.Lerp(UIKit.Accent, Color.white, pulse * 0.4f);
        }
        else
            breathImage.color = calm;
    }
}
