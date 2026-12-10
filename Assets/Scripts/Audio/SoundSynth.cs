using System;
using UnityEngine;

/// <summary>
/// Builds the player's sound effects in code: footsteps on sand, grass and rock, wading,
/// jumps and landings, splashes, swim strokes, bubbles, a gasp for air, a heartbeat and the
/// hush of the sea underwater. Each sound comes in a few random variations so repeats
/// don't sound mechanical. No audio files are needed.
/// </summary>
public static class SoundSynth
{
    public const int Rate = 44100;

    // ---------- the sounds ----------

    /// <summary>A foot in dry sand: a soft thud and a fine granular crunch.</summary>
    public static AudioClip SandStep(int seed) => Make("Step Sand", 0.26f, seed, (buffer, rng) =>
    {
        Thump(buffer, 0f, 70f, 0.05f, 0.35f);
        Grains(buffer, rng, 0.004f, 0.16f, 900, 2600f, 0.55f, 0.002f);
        Noise(buffer, rng, 0f, 0.14f, 0.004f, 0.08f, 0.12f, 1200f, 4000f);
    });

    /// <summary>A foot in grass and leaves: a brushing swish over a soft thud.</summary>
    public static AudioClip GrassStep(int seed) => Make("Step Grass", 0.3f, seed, (buffer, rng) =>
    {
        Thump(buffer, 0f, 60f, 0.05f, 0.25f);
        Noise(buffer, rng, 0f, 0.24f, 0.03f, 0.12f, 0.28f, 2500f, 7500f);
        Grains(buffer, rng, 0.01f, 0.18f, 160, 4500f, 0.25f, 0.003f);
    });

    /// <summary>A foot on rock or wood: a short knock with a little grit.</summary>
    public static AudioClip RockStep(int seed) => Make("Step Rock", 0.22f, seed, (buffer, rng) =>
    {
        Thump(buffer, 0f, 95f, 0.035f, 0.45f);
        Noise(buffer, rng, 0f, 0.05f, 0.001f, 0.025f, 0.35f, 900f, 3500f);
        Grains(buffer, rng, 0.002f, 0.07f, 140, 3200f, 0.3f, 0.0015f);
    });

    /// <summary>A foot in shallow water: a slosh and a few bubbles.</summary>
    public static AudioClip WadeStep(int seed) => Make("Step Wade", 0.45f, seed, (buffer, rng) =>
    {
        Noise(buffer, rng, 0f, 0.35f, 0.02f, 0.18f, 0.4f, 250f, 1800f);
        Noise(buffer, rng, 0.02f, 0.2f, 0.005f, 0.06f, 0.15f, 2500f, 6000f);
        for (int i = 0; i < 4; i++)
            Bubble(buffer, rng, Range(rng, 0.03f, 0.3f), Range(rng, 350f, 900f), 0.22f);
    });

    /// <summary>Clothes and air as the body springs up.</summary>
    public static AudioClip Jump(int seed) => Make("Jump", 0.35f, seed, (buffer, rng) =>
    {
        Noise(buffer, rng, 0f, 0.3f, 0.06f, 0.15f, 0.3f, 900f, 3800f);
        Thump(buffer, 0f, 80f, 0.04f, 0.25f);
    });

    /// <summary>Feet hitting the ground after a fall.</summary>
    public static AudioClip Land(int seed) => Make("Land", 0.4f, seed, (buffer, rng) =>
    {
        Thump(buffer, 0f, 52f, 0.12f, 0.8f);
        Thump(buffer, 0.012f, 85f, 0.06f, 0.4f);
        Grains(buffer, rng, 0.004f, 0.22f, 1400, 2400f, 0.6f, 0.002f);
        Noise(buffer, rng, 0f, 0.2f, 0.003f, 0.09f, 0.25f, 700f, 3200f);
    });

    /// <summary>A body hitting the water: a slap, a rushing spray and bubbles.</summary>
    public static AudioClip Splash(int seed) => Make("Splash", 1.3f, seed, (buffer, rng) =>
    {
        Thump(buffer, 0f, 60f, 0.1f, 0.6f);
        Noise(buffer, rng, 0f, 0.08f, 0.002f, 0.04f, 0.6f, 1500f, 7000f);
        Sweep(buffer, rng, 0.01f, 0.9f, 7000f, 600f, 0.55f);
        for (int i = 0; i < 16; i++)
            Bubble(buffer, rng, Range(rng, 0.05f, 1.0f), Range(rng, 300f, 1300f), Range(rng, 0.08f, 0.25f));
    });

    /// <summary>An arm pulling through the water at the surface.</summary>
    public static AudioClip Stroke(int seed) => Make("Swim Stroke", 0.7f, seed, (buffer, rng) =>
    {
        Noise(buffer, rng, 0f, 0.55f, 0.12f, 0.3f, 0.35f, 300f, 1500f);
        Noise(buffer, rng, 0.05f, 0.25f, 0.01f, 0.08f, 0.18f, 1800f, 5000f);
        for (int i = 0; i < 5; i++)
            Bubble(buffer, rng, Range(rng, 0.08f, 0.5f), Range(rng, 400f, 1100f), 0.12f);
    });

    /// <summary>A muffled stroke heard from under the water.</summary>
    public static AudioClip UnderStroke(int seed) => Make("Under Stroke", 0.8f, seed, (buffer, rng) =>
    {
        Noise(buffer, rng, 0f, 0.7f, 0.2f, 0.35f, 0.5f, 80f, 450f);
        for (int i = 0; i < 3; i++)
            Bubble(buffer, rng, Range(rng, 0.1f, 0.6f), Range(rng, 250f, 600f), 0.15f);
    });

    /// <summary>The head going under: a deep plunge and a rush of bubbles.</summary>
    public static AudioClip Plunge(int seed) => Make("Plunge", 1.1f, seed, (buffer, rng) =>
    {
        Thump(buffer, 0f, 45f, 0.2f, 0.6f);
        Noise(buffer, rng, 0f, 0.8f, 0.01f, 0.3f, 0.6f, 60f, 600f);
        for (int i = 0; i < 22; i++)
            Bubble(buffer, rng, Range(rng, 0.02f, 0.8f), Range(rng, 200f, 800f), Range(rng, 0.08f, 0.22f));
    });

    /// <summary>Breaking the surface: water streaming off, and a sharp intake of breath.</summary>
    public static AudioClip Surface(int seed) => Make("Surface", 1.2f, seed, (buffer, rng) =>
    {
        Noise(buffer, rng, 0f, 0.5f, 0.01f, 0.25f, 0.35f, 600f, 4500f);
        for (int i = 0; i < 6; i++)
            Bubble(buffer, rng, Range(rng, 0.0f, 0.3f), Range(rng, 500f, 1400f), 0.12f);
        Breath(buffer, rng, 0.18f, 0.55f, 0.55f, true);
    });

    /// <summary>A short breath out, the bubbles a diver lets go.</summary>
    public static AudioClip Exhale(int seed) => Make("Exhale Bubbles", 1.0f, seed, (buffer, rng) =>
    {
        float t = 0f;
        while (t < 0.85f)
        {
            Bubble(buffer, rng, t, Range(rng, 250f, 700f), Range(rng, 0.12f, 0.3f));
            t += Range(rng, 0.015f, 0.06f);
        }
    });

    /// <summary>A heartbeat, lub-dub, for when the air is running out.</summary>
    public static AudioClip Heartbeat(int seed) => Make("Heartbeat", 0.7f, seed, (buffer, rng) =>
    {
        Thump(buffer, 0f, 48f, 0.09f, 0.9f);
        Thump(buffer, 0.2f, 42f, 0.11f, 0.6f);
    });

    /// <summary>
    /// A long drink: a few gulps and a satisfied breath out. With <paramref name="crack"/>, a
    /// coconut being knocked open first.
    /// </summary>
    public static AudioClip Drink(int seed, bool crack) => Make("Drink", crack ? 2.1f : 1.7f, seed, (buffer, rng) =>
    {
        float t = 0f;
        if (crack)
        {
            Thump(buffer, 0f, 140f, 0.05f, 0.7f);
            Noise(buffer, rng, 0f, 0.08f, 0.001f, 0.03f, 0.45f, 700f, 3000f);
            Thump(buffer, 0.22f, 120f, 0.06f, 0.8f);
            Noise(buffer, rng, 0.22f, 0.12f, 0.001f, 0.04f, 0.5f, 600f, 2600f);
            t = 0.45f;
        }
        int gulps = 3 + rng.Next(2);
        for (int i = 0; i < gulps; i++)
        {
            Thump(buffer, t, Range(rng, 90f, 120f), 0.045f, 0.55f);
            Bubble(buffer, rng, t + 0.03f, Range(rng, 260f, 380f), 0.22f);
            Noise(buffer, rng, t, 0.12f, 0.01f, 0.05f, 0.08f, 300f, 1400f);
            t += Range(rng, 0.24f, 0.32f);
        }
        Breath(buffer, rng, t + 0.1f, 0.5f, 0.45f, false);
    });

    /// <summary>The stiff switch of an old torch.</summary>
    public static AudioClip Click() => Make("Click", 0.12f, 7, (buffer, rng) =>
    {
        Noise(buffer, rng, 0f, 0.02f, 0.0005f, 0.004f, 0.7f, 1800f, 7000f);
        Thump(buffer, 0f, 900f, 0.008f, 0.35f);
        Noise(buffer, rng, 0.035f, 0.015f, 0.0005f, 0.003f, 0.4f, 2500f, 8000f);
    });

    /// <summary>Hard breathing after running out of puff: in, out, in, out.</summary>
    public static AudioClip Pant(int seed) => Make("Pant", 2.4f, seed, (buffer, rng) =>
    {
        float t = 0f;
        for (int i = 0; i < 3; i++)
        {
            Breath(buffer, rng, t, Range(rng, 0.26f, 0.32f), 0.5f, true);
            t += Range(rng, 0.34f, 0.4f);
            Breath(buffer, rng, t, Range(rng, 0.3f, 0.36f), 0.42f, false);
            t += Range(rng, 0.38f, 0.44f);
        }
    });

    /// <summary>The underwater hush: a deep, slowly moving rumble with distant bubbles, looping.</summary>
    public static AudioClip UnderwaterLoop()
    {
        const float length = 8f;
        var rng = new System.Random(91);
        var buffer = new float[(int)(Rate * (length + 1f))];
        float low = 0f, lower = 0f;
        for (int i = 0; i < buffer.Length; i++)
        {
            float t = i / (float)Rate;
            float white = (float)rng.NextDouble() * 2f - 1f;
            low += (white - low) * 0.02f;
            lower += (low - lower) * 0.05f;
            float swell = 0.7f + 0.3f * Mathf.Sin(t * 2f * Mathf.PI / length * 2f);
            buffer[i] = lower * 6f * swell;
        }
        for (int i = 0; i < 30; i++)
            Bubble(buffer, rng, Range(rng, 0f, length), Range(rng, 150f, 450f), Range(rng, 0.02f, 0.06f));
        return Loop("Underwater", buffer, length);
    }

    /// <summary>
    /// A wood fire, looping: the soft roar of the flames, a steady fizz of small crackles
    /// and now and then a sharp pop as a pocket of sap bursts.
    /// </summary>
    public static AudioClip FireLoop()
    {
        const float length = 7f;
        var rng = new System.Random(4021);
        var buffer = new float[(int)(Rate * (length + 1f))];
        // The roar: low, breathing noise.
        float low = 0f, lower = 0f;
        for (int i = 0; i < buffer.Length; i++)
        {
            float t = i / (float)Rate;
            float white = (float)rng.NextDouble() * 2f - 1f;
            low += (white - low) * 0.06f;
            lower += (low - lower) * 0.12f;
            float breathe = 0.6f + 0.25f * Mathf.Sin(t * 1.7f) + 0.15f * Mathf.Sin(t * 4.3f + 1f);
            buffer[i] = lower * 2.2f * breathe;
        }
        // Small crackles all the time.
        for (int i = 0; i < 260; i++)
        {
            float at = Range(rng, 0f, length + 0.8f);
            Noise(buffer, rng, at, 0.012f, 0.0005f, Range(rng, 0.002f, 0.006f), Range(rng, 0.08f, 0.3f), 1500f, 9000f);
        }
        // Bursts of crackling.
        for (int i = 0; i < 9; i++)
            Grains(buffer, rng, Range(rng, 0f, length), Range(rng, 0.15f, 0.5f), 40, 3500f, 0.35f, 0.0015f);
        // Pops.
        for (int i = 0; i < 6; i++)
        {
            float at = Range(rng, 0f, length);
            Noise(buffer, rng, at, 0.05f, 0.0003f, 0.012f, 0.9f, 600f, 7000f);
            Thump(buffer, at, Range(rng, 180f, 320f), 0.012f, 0.4f);
        }
        return Loop("Camp Fire", buffer, length);
    }

    // ---------- building blocks ----------

    private static AudioClip Make(string name, float length, int seed, Action<float[], System.Random> build)
    {
        var rng = new System.Random(seed * 7919 + name.GetHashCode());
        var buffer = new float[(int)(Rate * length)];
        build(buffer, rng);
        Normalize(buffer, 0.9f);
        var clip = AudioClip.Create(name + " " + seed, buffer.Length, 1, Rate, false);
        clip.SetData(buffer, 0);
        return clip;
    }

    // Crossfades the tail into the head, so the loop has no click.
    private static AudioClip Loop(string name, float[] buffer, float length)
    {
        int n = (int)(Rate * length);
        int fade = buffer.Length - n;
        var loop = new float[n];
        Array.Copy(buffer, loop, n);
        for (int i = 0; i < fade; i++)
        {
            float w = i / (float)fade;
            loop[i] = loop[i] * w + buffer[n + i] * (1f - w);
        }
        Normalize(loop, 0.7f);
        var clip = AudioClip.Create(name, n, 1, Rate, false);
        clip.SetData(loop, 0);
        return clip;
    }

    private static float Range(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

    private static void Normalize(float[] buffer, float peak)
    {
        float max = 0.0001f;
        foreach (float s in buffer)
            max = Mathf.Max(max, Mathf.Abs(s));
        float gain = peak / max;
        for (int i = 0; i < buffer.Length; i++)
            buffer[i] *= gain;
    }

    /// <summary>A low sine thump that drops in pitch as it dies away.</summary>
    private static void Thump(float[] buffer, float start, float frequency, float decay, float gain)
    {
        int from = (int)(start * Rate);
        float phase = 0f;
        for (int i = from; i < buffer.Length; i++)
        {
            float t = (i - from) / (float)Rate;
            float env = Mathf.Exp(-t / decay) * Mathf.Min(1f, t / 0.002f);
            if (env < 0.0005f && t > 0.01f)
                break;
            phase += 2f * Mathf.PI * frequency * (1f + 0.6f * Mathf.Exp(-t / 0.015f)) / Rate;
            buffer[i] += Mathf.Sin(phase) * env * gain;
        }
    }

    /// <summary>Band-limited noise with an attack and decay.</summary>
    private static void Noise(float[] buffer, System.Random rng, float start, float length,
        float attack, float decay, float gain, float lowCut, float highCut)
    {
        int from = (int)(start * Rate);
        int to = Mathf.Min(buffer.Length, from + (int)(length * Rate));
        var band = new Band(lowCut, highCut);
        for (int i = from; i < to; i++)
        {
            float t = (i - from) / (float)Rate;
            float env = Mathf.Min(1f, t / Mathf.Max(attack, 0.0005f)) * Mathf.Exp(-Mathf.Max(0f, t - attack) / decay);
            float tail = Mathf.Clamp01((to - i) / (Rate * 0.01f));
            buffer[i] += band.Next((float)rng.NextDouble() * 2f - 1f) * env * tail * gain;
        }
    }

    /// <summary>Noise whose brightness sweeps from one frequency to another, like spray settling.</summary>
    private static void Sweep(float[] buffer, System.Random rng, float start, float length, float fromHz, float toHz, float gain)
    {
        int from = (int)(start * Rate);
        int to = Mathf.Min(buffer.Length, from + (int)(length * Rate));
        float low = 0f;
        for (int i = from; i < to; i++)
        {
            float t = (i - from) / (float)(to - from);
            float cutoff = Mathf.Lerp(fromHz, toHz, Mathf.Sqrt(t));
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate);
            low += (((float)rng.NextDouble() * 2f - 1f) - low) * a;
            float env = Mathf.Min(1f, t * 40f) * Mathf.Pow(1f - t, 2f);
            buffer[i] += low * env * gain;
        }
    }

    /// <summary>Many tiny clicks: the crunch of sand grains or leaves.</summary>
    private static void Grains(float[] buffer, System.Random rng, float start, float length, int count,
        float frequency, float gain, float grainLength)
    {
        int grainSamples = Mathf.Max(8, (int)(grainLength * Rate));
        for (int g = 0; g < count; g++)
        {
            // Denser at the start of the step, thinning out as the foot settles.
            float u = (float)rng.NextDouble();
            float t = start + length * u * u;
            int from = (int)(t * Rate);
            float amp = gain * Range(rng, 0.2f, 1f) * (1f - u * 0.8f);
            float f = frequency * Range(rng, 0.6f, 1.5f);
            float phase = Range(rng, 0f, 6.28f);
            for (int i = 0; i < grainSamples && from + i < buffer.Length; i++)
            {
                float k = i / (float)grainSamples;
                float env = Mathf.Sin(k * Mathf.PI) * (1f - k);
                buffer[from + i] += Mathf.Sin(phase + 2f * Mathf.PI * f * i / Rate) * env * amp * ((float)rng.NextDouble() * 0.6f + 0.4f);
            }
        }
    }

    /// <summary>A single bubble: a short sine whose pitch rises as it closes (a Minnaert bubble).</summary>
    private static void Bubble(float[] buffer, System.Random rng, float start, float frequency, float gain)
    {
        int from = (int)(start * Rate);
        float decay = Range(rng, 0.012f, 0.035f) * (600f / frequency);
        float phase = 0f;
        for (int i = from; i < buffer.Length; i++)
        {
            float t = (i - from) / (float)Rate;
            float env = Mathf.Exp(-t / decay) * Mathf.Min(1f, t / 0.0015f);
            if (env < 0.001f && t > 0.005f)
                break;
            float f = frequency * (1f + 1.2f * t / (decay * 3f));
            phase += 2f * Mathf.PI * f / Rate;
            buffer[i] += Mathf.Sin(phase) * env * gain;
        }
    }

    /// <summary>A breath through the mouth, shaped by two vowel resonances ("hah").</summary>
    private static void Breath(float[] buffer, System.Random rng, float start, float length, float gain, bool inhale)
    {
        int from = (int)(start * Rate);
        int to = Mathf.Min(buffer.Length, from + (int)(length * Rate));
        var f1 = new Resonance(inhale ? 850f : 650f, 6f);
        var f2 = new Resonance(inhale ? 1350f : 1100f, 7f);
        var air = new Band(500f, 6000f);
        for (int i = from; i < to; i++)
        {
            float t = (i - from) / (float)(to - from);
            // A gasp is sudden and loud, then tails off.
            float env = inhale ? Mathf.Min(1f, t * 14f) * Mathf.Pow(1f - t, 1.5f) : Mathf.Sin(t * Mathf.PI);
            float n = (float)rng.NextDouble() * 2f - 1f;
            float voiced = f1.Next(n) * 0.6f + f2.Next(n) * 0.4f;
            buffer[i] += (voiced * 2.2f + air.Next(n) * 0.35f) * env * gain;
        }
    }

    /// <summary>A simple band-pass: a high-pass then a low-pass, one pole each.</summary>
    private struct Band
    {
        private readonly float highA, lowA;
        private float lastIn, high, low;

        public Band(float lowCut, float highCut)
        {
            highA = Mathf.Exp(-2f * Mathf.PI * lowCut / Rate);
            lowA = 1f - Mathf.Exp(-2f * Mathf.PI * highCut / Rate);
            lastIn = high = low = 0f;
        }

        public float Next(float x)
        {
            high = highA * (high + x - lastIn);
            lastIn = x;
            low += (high - low) * lowA;
            return low;
        }
    }

    /// <summary>A two-pole resonant filter, for vowel-like breath.</summary>
    private struct Resonance
    {
        private readonly float a1, a2, gain;
        private float y1, y2;

        public Resonance(float frequency, float q)
        {
            float w = 2f * Mathf.PI * frequency / Rate;
            float r = 1f - w / (2f * q);
            a1 = 2f * r * Mathf.Cos(w);
            a2 = -r * r;
            gain = 1f - r;
            y1 = y2 = 0f;
        }

        public float Next(float x)
        {
            float y = x * gain + a1 * y1 + a2 * y2;
            y2 = y1;
            y1 = y;
            return y;
        }
    }
}
