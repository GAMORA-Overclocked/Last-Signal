using UnityEngine;

/// <summary>
/// The radio's voice, synthesised: hissing static, and under it a garbled human-like murmur
/// that comes through as a signal gets stronger. Other code sets the two levels.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class SignalAudio : MonoBehaviour
{
    private static SignalAudio instance;

    private volatile float staticLevel;
    private volatile float voiceLevel;
    private float staticTarget;
    private float voiceTarget;

    private int sampleRate;
    private uint rng = 0x1234567u;
    private float hp, lp, band1, band1b, band2, band2b;
    private double syllable, syllableLength = 0.18;
    private float syllableGain, pitch = 140f, formant1 = 600f, formant2 = 1400f;
    private double voicePhase;
    private float crackle;

    /// <summary>The one radio sound source, created on first use.</summary>
    public static SignalAudio Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("Signal Audio");
                go.AddComponent<AudioSource>();
                instance = go.AddComponent<SignalAudio>();
            }
            return instance;
        }
    }

    /// <summary>Sets how loud the static and the voice are this frame (0..1 each).</summary>
    public void Set(float staticAmount, float voiceAmount)
    {
        staticTarget = Mathf.Max(staticTarget, Mathf.Clamp01(staticAmount));
        voiceTarget = Mathf.Max(voiceTarget, Mathf.Clamp01(voiceAmount));
    }

    private void Awake()
    {
        sampleRate = AudioSettings.outputSampleRate;
        var source = GetComponent<AudioSource>();
        source.clip = AudioClip.Create("Radio Signal", sampleRate * 2, 1, sampleRate, true, Read);
        source.loop = true;
        source.spatialBlend = 0f;
        source.volume = 1f;
        source.Play();
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    private void LateUpdate()
    {
        // Callers set levels every frame; anything not refreshed fades away.
        float dt = Time.unscaledDeltaTime;
        staticLevel = Mathf.MoveTowards(staticLevel, staticTarget, dt * 2f);
        voiceLevel = Mathf.MoveTowards(voiceLevel, voiceTarget, dt * 2f);
        staticTarget = 0f;
        voiceTarget = 0f;
    }

    private float Noise()
    {
        rng ^= rng << 13;
        rng ^= rng >> 17;
        rng ^= rng << 5;
        return (rng / (float)uint.MaxValue) * 2f - 1f;
    }

    private static float Coefficient(float hz, int rate) => 1f - Mathf.Exp(-2f * Mathf.PI * hz / rate);

    private void Read(float[] data)
    {
        float dt = 1f / sampleRate;
        float s = staticLevel, v = voiceLevel;
        float lpC = Coefficient(3200f, sampleRate);
        float hpC = Coefficient(300f, sampleRate);

        for (int i = 0; i < data.Length; i++)
        {
            // Static: band-limited hiss with the odd crackle.
            float n = Noise();
            lp += (n - lp) * lpC;
            hp += (lp - hp) * hpC;
            float hiss = (lp - hp) * 1.6f;
            if (crackle <= 0f && Noise() > 0.9996f)
                crackle = 0.02f;
            if (crackle > 0f)
            {
                crackle -= dt;
                hiss += Noise() * 0.8f;
            }

            // Voice: a buzzing source shaped by two moving formants, chopped into syllables.
            syllable += dt;
            if (syllable > syllableLength)
            {
                syllable = 0.0;
                syllableLength = 0.09 + (Noise() * 0.5 + 0.5) * 0.22;
                syllableGain = Noise() > -0.35f ? 0.6f + Noise() * 0.4f : 0f;
                pitch = 120f + Noise() * 25f;
                formant1 = 450f + (Noise() * 0.5f + 0.5f) * 450f;
                formant2 = 1100f + (Noise() * 0.5f + 0.5f) * 1100f;
            }
            float env = Mathf.Sin((float)(syllable / syllableLength) * Mathf.PI);
            voicePhase += pitch * dt;
            float buzz = (float)(voicePhase - System.Math.Floor(voicePhase)) * 2f - 1f;
            float c1 = Coefficient(formant1, sampleRate), c2 = Coefficient(formant2, sampleRate);
            band1 += (buzz - band1) * c1;
            band1b += (band1 - band1b) * c1 * 0.5f;
            band2 += (buzz - band2) * c2;
            band2b += (band2 - band2b) * c2 * 0.5f;
            float voice = ((band1 - band1b) + (band2 - band2b) * 0.6f) * env * syllableGain * 2.5f;

            data[i] = hiss * s * 0.35f + voice * v * 0.5f;
        }
    }
}
