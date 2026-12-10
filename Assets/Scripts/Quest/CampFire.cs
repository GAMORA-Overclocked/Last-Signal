using UnityEngine;

/// <summary>
/// Sunil's fire pit at the camp. Light it and it burns for the rest of the game: flames,
/// embers and smoke, a warm flickering light that throws shadows, and a crackle you can hear
/// from the beach. A safe, bright place when the night comes.
/// </summary>
public class CampFire : Interactable
{
    [Tooltip("Burning from the start, instead of waiting for the player to light it.")]
    [SerializeField] private bool litAtStart;

    private bool lit;

    public override string Prompt => "Light the camp fire";

    public override bool CanInteract => !lit;

    private void Start()
    {
        if (litAtStart)
            Ignite();
    }

    public override void Interact()
    {
        if (lit)
            return;
        Ignite();
        QuestManager.Instance?.Announce("The fire catches. Warmth, and light against the dark.");
    }

    private void Ignite()
    {
        lit = true;
        var flames = new GameObject("Fire");
        flames.transform.SetParent(transform, false);
        flames.AddComponent<FireBurning>();
        // Nothing more to do with it: take it off the list of things to use.
        enabled = false;
    }
}

/// <summary>The burning fire itself: particles, flickering light and crackle.</summary>
public class FireBurning : MonoBehaviour
{
    private Light glow;
    private AudioSource crackle;
    private float seed;
    private float age;

    private void Awake()
    {
        seed = Random.value * 100f;
        Material additive = new Material(Shader.Find("LastSignal/Glow"));
        Material smoke = new Material(Shader.Find("LastSignal/Smoke"));

        // Flames: quick, bright tongues licking upward and fading to red.
        ParticleSystem flame = Particles("Flames", additive, 70, 0.55f, 0.95f, 0.5f, 1.1f, 0.35f, 0.65f, 0.22f, 3f);
        var flameColour = flame.colorOverLifetime;
        flameColour.enabled = true;
        flameColour.color = Gradient(
            (new Color(3.2f, 2.3f, 1.1f), 0f), (new Color(3f, 1.2f, 0.3f), 0.35f), (new Color(1.2f, 0.25f, 0.05f), 0.8f),
            (0f, 0f), (0.9f, 0.1f), (0.7f, 0.6f), (0f, 1f));
        var flameSize = flame.sizeOverLifetime;
        flameSize.enabled = true;
        flameSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f));
        var flameNoise = flame.noise;
        flameNoise.enabled = true;
        flameNoise.strength = 0.35f;
        flameNoise.frequency = 1.6f;
        flameNoise.scrollSpeed = 1.2f;

        // Embers: sparks spiralling up into the dark.
        ParticleSystem embers = Particles("Embers", additive, 7, 1.8f, 3.5f, 0.8f, 2.4f, 0.025f, 0.05f, 0.25f, 4f);
        var emberColour = embers.colorOverLifetime;
        emberColour.enabled = true;
        emberColour.color = Gradient(
            (new Color(4f, 1.8f, 0.4f), 0f), (new Color(2.5f, 0.6f, 0.1f), 0.6f), (new Color(0.8f, 0.1f, 0f), 1f),
            (1f, 0f), (1f, 0.7f), (0f, 1f));
        var emberNoise = embers.noise;
        emberNoise.enabled = true;
        emberNoise.strength = 0.8f;
        emberNoise.frequency = 0.7f;

        // Smoke: a thin grey column bending off with the breeze.
        ParticleSystem plume = Particles("Smoke", smoke, 5, 4f, 6.5f, 0.6f, 1.1f, 0.5f, 0.9f, 0.2f);
        plume.transform.localPosition = new Vector3(0f, 0.7f, 0f);
        var plumeColour = plume.colorOverLifetime;
        plumeColour.enabled = true;
        plumeColour.color = Gradient(
            (new Color(0.45f, 0.43f, 0.42f), 0f), (new Color(0.6f, 0.6f, 0.6f), 1f),
            (0f, 0f), (0.35f, 0.15f), (0.2f, 0.6f), (0f, 1f));
        var plumeSize = plume.sizeOverLifetime;
        plumeSize.enabled = true;
        plumeSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 3.5f));
        var drift = plume.forceOverLifetime;
        drift.enabled = true;
        drift.space = ParticleSystemSimulationSpace.World;
        drift.x = 0.35f;
        drift.z = 0.22f;

        // The light, low over the flames so the stones and the camp catch it.
        var lightObject = new GameObject("Fire Light");
        lightObject.transform.SetParent(transform, false);
        lightObject.transform.localPosition = new Vector3(0f, 0.7f, 0f);
        glow = lightObject.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.56f, 0.24f);
        glow.range = 11f;
        glow.intensity = 0f;
        glow.shadows = LightShadows.Soft;
        glow.shadowStrength = 0.85f;

        crackle = gameObject.AddComponent<AudioSource>();
        crackle.clip = SoundSynth.FireLoop();
        crackle.loop = true;
        crackle.spatialBlend = 1f;
        crackle.rolloffMode = AudioRolloffMode.Linear;
        crackle.minDistance = 1.5f;
        crackle.maxDistance = 28f;
        crackle.volume = 0f;
        crackle.Play();

        // Nothing from the dark comes into the firelight.
        gameObject.AddComponent<SafeLight>().Radius = 10f;
    }

    private void Update()
    {
        age += Time.deltaTime;
        float catchUp = Mathf.Clamp01(age / 2.5f); // The fire takes a moment to catch.
        float t = Time.time * 7f + seed;
        float flicker = 0.75f + 0.25f * (Mathf.PerlinNoise(t, seed) * 0.7f + Mathf.PerlinNoise(t * 2.7f, seed + 3f) * 0.3f);
        // Brighter against the dark.
        float night = TimeOfDay.Instance != null ? Mathf.InverseLerp(1.5f, 3f, TimeOfDay.Instance.Position) : 0f;
        glow.intensity = Mathf.Lerp(1.6f, 3.2f, night) * flicker * catchUp;
        glow.transform.localPosition = new Vector3(Mathf.PerlinNoise(t * 0.5f, 7f) * 0.1f - 0.05f, 0.7f, Mathf.PerlinNoise(9f, t * 0.5f) * 0.1f - 0.05f);
        crackle.volume = 0.75f * catchUp * (1f - 0.7f * AmbientAudio.Ducking);
    }

    private ParticleSystem Particles(string name, Material material, float rate, float minLife, float maxLife,
        float minSpeed, float maxSpeed, float minSize, float maxSize, float radius, float brightness = 1f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
        main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.maxParticles = 300;
        // Gradients stop at white, so the glow above white comes in here.
        main.startColor = new Color(brightness, brightness, brightness, 1f);
        var emission = ps.emission;
        emission.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 8f;
        shape.radius = radius;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.material = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        ps.Play();
        return ps;
    }

    private static Gradient Gradient((Color c, float t) c0, (Color c, float t) c1, (Color c, float t) c2,
        params (float a, float t)[] alphas)
    {
        var g = new Gradient();
        g.SetKeys(new[] { Key(c0), Key(c1), Key(c2) }, System.Array.ConvertAll(alphas, a => new GradientAlphaKey(a.a, a.t)));
        return g;
    }

    private static Gradient Gradient((Color c, float t) c0, (Color c, float t) c1, params (float a, float t)[] alphas)
    {
        var g = new Gradient();
        g.SetKeys(new[] { Key(c0), Key(c1) }, System.Array.ConvertAll(alphas, a => new GradientAlphaKey(a.a, a.t)));
        return g;
    }

    private static GradientColorKey Key((Color c, float t) k)
    {
        float m = Mathf.Max(1f, k.c.maxColorComponent);
        return new GradientColorKey(new Color(k.c.r / m, k.c.g / m, k.c.b / m), k.t);
    }
}
