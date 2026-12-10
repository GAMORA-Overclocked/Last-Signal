using UnityEngine;

/// <summary>
/// The island's soundscape, synthesised on the fly so no audio files are needed: rolling surf,
/// wind that gusts on high ground, and crickets after dark.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class AmbientAudio : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float oceanVolume = 0.5f;
    [SerializeField, Range(0f, 1f)] private float windVolume = 0.22f;
    [SerializeField, Range(0f, 1f)] private float cricketVolume = 0.05f;
    [Tooltip("Above this height over the sea the surf fades and the wind picks up.")]
    [SerializeField, Min(1f)] private float highGround = 40f;

    private AudioSource source;

    // How far the island is pushed down this frame, so a voice can be heard (0 none, 1 most).
    private static float duckTarget;
    private static float duck;

    /// <summary>Quietens the surf, wind and fire this frame (call every frame while needed).</summary>
    public static void Duck(float amount) => duckTarget = Mathf.Max(duckTarget, Mathf.Clamp01(amount));

    /// <summary>How much the island's sounds are pushed down right now, 0..1.</summary>
    public static float Ducking => duck;
    private Transform listener;
    private float seaLevel;
    private int sampleRate;

    // Written on the main thread, read on the audio thread.
    private volatile float oceanGain;
    private volatile float windGain;
    private volatile float cricketGain;

    // Audio-thread state.
    private uint rng = 0x9E3779B9u;
    private float brownL, brownR, washL, washR, windLo, windBand;
    private double time;
    private double swellPhase, swellRate = 0.11;
    private double gustPhase;
    private double chirpClock, nextChirp = 0.6;
    private float chirpPitch = 4600f;
    private double sinePhase;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        sampleRate = AudioSettings.outputSampleRate;
        source.clip = AudioClip.Create("Island Ambience", sampleRate * 2, 2, sampleRate, true, Read);
        source.loop = true;
        source.spatialBlend = 0f;
        source.playOnAwake = true;
        source.volume = 1f;

        WaterVolume.TryGetSurface(transform.position, out seaLevel);
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            if (r.sharedMaterial != null && r.sharedMaterial.shader.name == "Last Signal/Ocean")
                seaLevel = r.bounds.center.y;
    }

    private void Start()
    {
        if (!source.isPlaying)
            source.Play();
    }

    private void Update()
    {
        if (listener == null)
        {
            var l = FindAnyObjectByType<AudioListener>();
            listener = l != null ? l.transform : transform;
        }

        float height = Mathf.Clamp01((listener.position.y - seaLevel) / highGround);
        TimeOfDay clock = TimeOfDay.Instance;
        float night = clock != null ? Mathf.Clamp01(clock.Position - 2f) : 0f;

        // Ease down under a voice, and back up after it.
        duck = Mathf.MoveTowards(duck, duckTarget, Time.unscaledDeltaTime * (duckTarget > duck ? 2.5f : 0.8f));
        duckTarget = 0f;
        float keep = 1f - 0.85f * duck;

        oceanGain = oceanVolume * Mathf.Lerp(1f, 0.35f, height) * keep;
        windGain = windVolume * Mathf.Lerp(0.5f, 1.3f, height) * Mathf.Lerp(1f, 0.7f, night) * keep;
        cricketGain = cricketVolume * night * Mathf.Lerp(0.6f, 1f, height) * keep;
    }

    private float Noise()
    {
        rng ^= rng << 13;
        rng ^= rng >> 17;
        rng ^= rng << 5;
        return (rng / (float)uint.MaxValue) * 2f - 1f;
    }

    private void Read(float[] data)
    {
        float dt = 1f / sampleRate;
        float ocean = oceanGain, wind = windGain, crickets = cricketGain;

        for (int i = 0; i + 1 < data.Length; i += 2)
        {
            time += dt;

            // Surf: deep rumble plus a hiss that rises as each wave breaks.
            swellPhase += swellRate * dt;
            if (swellPhase >= 1.0)
            {
                swellPhase -= 1.0;
                swellRate = 0.08 + (Noise() * 0.5 + 0.5) * 0.07;
            }
            float s = (float)swellPhase;
            float breakEnv = Mathf.Pow(Mathf.Sin(s * Mathf.PI), 3f) * (s < 0.55f ? 1f : Mathf.Lerp(1f, 0.4f, (s - 0.55f) / 0.45f));

            float nL = Noise(), nR = Noise();
            brownL += (nL - brownL) * 0.02f;
            brownR += (nR - brownR) * 0.02f;
            washL += (nL - washL) * 0.25f;
            washR += (nR - washR) * 0.25f;
            float surfL = brownL * (0.9f + breakEnv * 1.4f) * 3f + washL * breakEnv * 0.35f;
            float surfR = brownR * (0.9f + breakEnv * 1.4f) * 3f + washR * breakEnv * 0.35f;

            // Wind: band-passed noise swelling in slow gusts.
            gustPhase += dt * 0.07;
            float gust = 0.55f + 0.45f * Mathf.Sin((float)(gustPhase * 6.2831853)) * Mathf.Sin((float)(gustPhase * 2.3 * 6.2831853) + 1f);
            float w = Noise();
            windLo += (w - windLo) * 0.08f;
            windBand += ((w - windLo) - windBand) * 0.05f;
            float windS = windBand * gust * 2.2f;

            // Crickets: short trains of high pulses.
            float chirp = 0f;
            if (crickets > 0.0001f)
            {
                chirpClock += dt;
                if (chirpClock > nextChirp)
                {
                    chirpClock = 0.0;
                    nextChirp = 0.55 + (Noise() * 0.5 + 0.5) * 0.6;
                    chirpPitch = 4300f + Noise() * 300f;
                }
                double c = chirpClock;
                if (c < 0.12)
                {
                    float pulse = Mathf.Repeat((float)c, 0.04f) < 0.022f ? 1f : 0f;
                    sinePhase += chirpPitch * dt;
                    chirp = Mathf.Sin((float)(sinePhase * 6.2831853)) * pulse;
                }
            }

            data[i] = surfL * ocean + windS * wind + chirp * crickets;
            data[i + 1] = surfR * ocean + windS * wind * 0.9f + chirp * crickets * 0.6f;
        }
    }
}
