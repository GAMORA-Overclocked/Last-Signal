using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// The island's dread. A low mist hangs in the jungle, light by day and thick by night, and
/// thicker still as the Listener closes in. Out in the dark the radio whispers to itself; when
/// the Listener is near, your heart pounds and the edges of your sight close in.
/// </summary>
public class Dread : MonoBehaviour
{
    private const int MaxPuffs = 140;
    private const float Radius = 42f;

    private ThirdPersonController player;
    private ParticleSystem mist;
    private Volume volume;
    private Vignette vignette;
    private AudioSource heart;
    private float nextBeat;
    private float nextWhisper = 30f;
    private float whisper;
    private float mistLevel;

    // ---------- Installing ----------

    private static bool installed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => installed = false;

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
        if (FindFirstObjectByType<ThirdPersonController>() != null && FindFirstObjectByType<Dread>() == null)
            new GameObject("Dread").AddComponent<Dread>();
    }

    // ---------- Setup ----------

    private void Awake()
    {
        player = FindFirstObjectByType<ThirdPersonController>();
        BuildMist();

        volume = gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 20f;
        volume.weight = 0f;
        volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
        volume.profile.name = "Dread";
        vignette = volume.profile.Add<Vignette>(true);
        vignette.color.Override(Color.black);
        vignette.intensity.Override(0.5f);
        vignette.smoothness.Override(0.55f);

        heart = gameObject.AddComponent<AudioSource>();
        heart.clip = SoundSynth.Heartbeat(3);
        heart.playOnAwake = false;
        heart.spatialBlend = 0f;
    }

    private void OnDestroy()
    {
        if (volume != null && volume.profile != null)
            Destroy(volume.profile);
    }

    private void BuildMist()
    {
        var go = new GameObject("Ground Mist");
        go.transform.SetParent(transform, false);
        mist = go.AddComponent<ParticleSystem>();
        mist.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = mist.main;
        main.loop = true;
        main.playOnAwake = false;
        main.maxParticles = MaxPuffs;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = 14f;
        main.startSpeed = 0f;
        main.startSize = 8f;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var emission = mist.emission;
        emission.enabled = false; // Puffs are placed by hand, on the ground around the player.
        var shape = mist.shape;
        shape.enabled = false;

        // Fade in, hang, fade out; never pop.
        var colour = mist.colorOverLifetime;
        colour.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        colour.color = gradient;
        var size = mist.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.25f));

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = new Material(Shader.Find("LastSignal/Mist"));
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sortMode = ParticleSystemSortMode.Distance;
        renderer.maxParticleSize = 3f;
        mist.Play();
    }

    // ---------- Every frame ----------

    private void LateUpdate()
    {
        if (player == null)
            return;
        bool title = GameState.InTitle;
        float night = TimeOfDay.Instance != null ? Mathf.InverseLerp(2f, 3f, TimeOfDay.Instance.Position) : 0f;
        float threat = Listener.Threat;
        bool dark = night > 0.5f && !SafeLight.Covers(player.transform.position);

        // Mist: a light haze by day, a thick bank by night, closing in with the Listener.
        float target = title ? 0f : Mathf.Clamp01(0.3f + 0.55f * night + 0.15f * threat);
        mistLevel = Mathf.MoveTowards(mistLevel, target, Time.deltaTime * 0.25f);
        if (!title && !UnderwaterEffect.CameraUnderwater)
            RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, 0.018f + 0.014f * threat, night * 0.9f);
        SpawnMist(night);

        // Edges of sight close in as it comes.
        volume.weight = title ? 0f : Mathf.Clamp01(threat * 1.3f) * (0.4f + 0.6f * night);

        if (title || PauseMenu.IsPaused || ModalScreen.IsOpen)
            return;

        // The heart: from a slow thud to racing as it closes.
        if (threat > 0.3f && Time.time >= nextBeat)
        {
            float k = Mathf.InverseLerp(0.3f, 1f, threat);
            heart.pitch = Mathf.Lerp(0.95f, 1.12f, k);
            heart.PlayOneShot(heart.clip, Mathf.Lerp(0.25f, 0.85f, k));
            nextBeat = Time.time + Mathf.Lerp(1.15f, 0.5f, k);
        }

        // Whispers on the radio, out in the dark, now and then.
        if (dark && !player.IsSwimming)
        {
            nextWhisper -= Time.deltaTime;
            if (nextWhisper <= 0f)
            {
                whisper = Random.Range(1.6f, 3f);
                nextWhisper = Random.Range(22f, 45f) * (1f - 0.5f * threat);
            }
        }
        if (whisper > 0f)
        {
            whisper -= Time.deltaTime;
            float swell = Mathf.Sin(Mathf.Clamp01(whisper / 2f) * Mathf.PI);
            SignalAudio.Instance.Set(0.04f * swell, 0.32f * swell);
        }
    }

    // Keeps puffs spread over the ground around the player, sitting just above it.
    private void SpawnMist(float night)
    {
        int wanted = Mathf.RoundToInt(MaxPuffs * mistLevel);
        int have = mist.particleCount;
        if (have >= wanted)
            return;
        Terrain terrain = Terrain.activeTerrain;
        Vector3 centre = player.transform.position;
        float bright = Mathf.Lerp(0.95f, 0.8f, night);
        var colour = new Color(bright, bright * 1.02f, bright * 1.08f, Mathf.Lerp(0.2f, 0.45f, night));
        for (int n = 0; n < Mathf.Min(10, wanted - have); n++)
        {
            Vector2 offset = Random.insideUnitCircle * Radius;
            Vector3 p = centre + new Vector3(offset.x, 0f, offset.y);
            float ground = terrain != null ? terrain.SampleHeight(p) + terrain.transform.position.y : centre.y;
            if (WaterVolume.TryGetSurface(p, out float sea))
                ground = Mathf.Max(ground, sea);
            p.y = ground + Random.Range(0.3f, 1.6f);
            float size = Random.Range(6f, 11f);
            mist.Emit(new ParticleSystem.EmitParams
            {
                position = p,
                velocity = new Vector3(Random.Range(-0.25f, 0.25f), 0f, Random.Range(-0.25f, 0.25f)),
                startSize = size,
                startLifetime = Random.Range(10f, 18f),
                startColor = colour,
                applyShapeToPosition = false,
            }, 1);
        }
    }
}
