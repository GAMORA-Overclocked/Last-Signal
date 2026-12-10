using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Fireflies (kanamadiriya) in the jungle after sunset: small green-gold lights that drift
/// and blink round the player, over the land only. Added automatically.
/// </summary>
public class Fireflies : MonoBehaviour
{
    private const float Radius = 22f;

    private ParticleSystem system;
    private ParticleSystem.EmissionModule emission;
    private Transform player;
    private ParticleSystem.Particle[] buffer;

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
        if (FindFirstObjectByType<ThirdPersonController>() != null && FindFirstObjectByType<Fireflies>() == null)
            new GameObject("Fireflies").AddComponent<Fireflies>();
    }

    // ---------- Setup ----------

    private void Awake()
    {
        system = gameObject.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = system.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.12f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(2.2f, 3.2f, 0.6f, 1f), new Color(3.2f, 3f, 0.7f, 1f));
        main.maxParticles = 160;
        main.gravityModifier = 0f;

        emission = system.emission;
        emission.rateOverTime = 0f;

        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(Radius * 2f, 3f, Radius * 2f);
        shape.position = new Vector3(0f, 1.6f, 0f);

        var noise = system.noise;
        noise.enabled = true;
        noise.strength = 0.5f;
        noise.frequency = 0.25f;
        noise.scrollSpeed = 0.2f;
        noise.octaveCount = 2;

        // Each one fades in, blinks a few times, and fades away.
        var colour = system.colorOverLifetime;
        colour.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) });
        colour.color = fade;

        var size = system.sizeOverLifetime;
        size.enabled = true;
        var blink = new AnimationCurve();
        for (int i = 0; i <= 24; i++)
        {
            float t = i / 24f;
            float on = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * Mathf.PI * 7f)), 3f);
            blink.AddKey(t, 0.15f + 0.85f * on);
        }
        size.size = new ParticleSystem.MinMaxCurve(1f, blink);

        var renderer = GetComponent<ParticleSystemRenderer>();
        renderer.material = new Material(Shader.Find("LastSignal/Glow"));
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        buffer = new ParticleSystem.Particle[main.maxParticles];
        system.Play();
    }

    private void LateUpdate()
    {
        if (player == null)
        {
            var p = FindFirstObjectByType<ThirdPersonController>();
            player = p != null ? p.transform : null;
            if (player == null)
                return;
        }
        transform.position = player.position;

        // Out after sunset, thickest in full dark; never underwater.
        float dusk = TimeOfDay.Instance != null ? Mathf.InverseLerp(2.1f, 2.9f, TimeOfDay.Instance.Position) : 0f;
        bool land = WaterVolume.TryGetSurface(player.position, out float sea) ? player.position.y > sea + 1.5f : true;
        emission.rateOverTime = UnderwaterEffect.CameraUnderwater ? 0f : 16f * dusk * (land ? 1f : 0.2f);

        // Keep them over dry ground, and gently lift any that sink into it.
        int count = system.GetParticles(buffer);
        bool changed = false;
        Terrain terrain = Terrain.activeTerrain;
        for (int i = 0; i < count; i++)
        {
            Vector3 pos = buffer[i].position;
            float ground = terrain != null ? terrain.SampleHeight(pos) + terrain.transform.position.y : pos.y - 1f;
            bool overSea = WaterVolume.TryGetSurface(pos, out float surface) && ground < surface + 0.3f;
            if (overSea)
            {
                buffer[i].remainingLifetime = Mathf.Min(buffer[i].remainingLifetime, 0.4f);
                changed = true;
            }
            else if (pos.y < ground + 0.3f)
            {
                pos.y = ground + 0.3f;
                buffer[i].position = pos;
                changed = true;
            }
        }
        if (changed)
            system.SetParticles(buffer, count);
    }
}
