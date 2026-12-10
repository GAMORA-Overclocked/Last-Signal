using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tuning Sunil's radio. A/D sweeps the dial (Shift for fine), the static thins and a voice
/// surfaces near the right frequency. Hold it there to lock on.
/// </summary>
public class TuningScreen : ModalScreen
{
    private const float MinFrequency = 150f;
    private const float MaxFrequency = 165f;
    private const float LockWindow = 0.05f;
    private const float HearRange = 0.7f;
    private const float LockTime = 1.4f;
    private const float ScaleWidth = 1000f;

    private static readonly string[] Fragments =
    {
        "...anyone... ...receiving...",
        "...this is... ...the island...",
        "...channel sixteen... ...please...",
        "...I can see your fire from here...",
        "...don't stop... ...keep talking...",
        "...how long have I been...",
    };

    private Text readout;
    private RectTransform needle;
    private RectTransform strengthFill;
    private Text strengthLabel;
    private Text voiceLine;
    private Text status;
    private RectTransform staticNoise;
    private Image[] bars;

    private float target;
    private float frequency = 151.4f;
    private float held;
    private float lockedAt = -1f;
    private float fragmentClock;
    private int fragment;
    private Action locked;

    public static void Show(float targetFrequency, Action onLocked)
    {
        TuningScreen screen = Get<TuningScreen>();
        screen.target = targetFrequency;
        screen.locked = onLocked;
        screen.held = 0f;
        screen.lockedAt = -1f;
        screen.status.text = "";
        screen.Open();
    }

    protected override void Build(RectTransform root)
    {
        RectTransform dim = UIKit.Box("Dim", root, new Color(0f, 0f, 0f, 0.65f), raycast: true);
        UIKit.Fill(dim);

        Text kicker = UIKit.Label("Kicker", root, "MARINE VHF", UIKit.Bold, 26, UIKit.Accent, TextAnchor.MiddleCenter);
        UIKit.Place(kicker.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(900f, 34f));

        readout = UIKit.Label("Readout", root, "", UIKit.Bold, 130, UIKit.Text, TextAnchor.MiddleCenter);
        UIKit.Place(readout.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(1200f, 140f));

        // The dial scale with a tick every 0.5 MHz.
        RectTransform scale = UIKit.Box("Scale", root, new Color(0.08f, 0.08f, 0.07f, 0.92f));
        UIKit.Place(scale, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(ScaleWidth, 90f));
        for (float f = MinFrequency; f <= MaxFrequency + 0.01f; f += 0.5f)
        {
            bool major = Mathf.Abs(f - Mathf.Round(f)) < 0.01f;
            RectTransform tick = UIKit.Box("Tick", scale, new Color(1f, 1f, 1f, major ? 0.55f : 0.25f));
            tick.anchorMin = tick.anchorMax = new Vector2((f - MinFrequency) / (MaxFrequency - MinFrequency), 0f);
            tick.pivot = new Vector2(0.5f, 0f);
            tick.anchoredPosition = new Vector2(0f, 8f);
            tick.sizeDelta = new Vector2(2f, major ? 30f : 16f);
            if (major && Mathf.RoundToInt(f) % 5 == 0)
            {
                Text label = UIKit.Label("Label", scale, f.ToString("0"), UIKit.SemiBold, 22, UIKit.TextFaint, TextAnchor.MiddleCenter);
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = tick.anchorMin;
                label.rectTransform.anchoredPosition = new Vector2(0f, 58f);
                label.rectTransform.sizeDelta = new Vector2(60f, 24f);
            }
        }
        needle = UIKit.Box("Needle", scale, UIKit.Accent);
        needle.anchorMin = needle.anchorMax = new Vector2(0f, 0.5f);
        needle.pivot = new Vector2(0.5f, 0.5f);
        needle.sizeDelta = new Vector2(5f, 110f);

        // Signal strength meter.
        Text meterLabel = UIKit.Label("Meter Label", root, "SIGNAL", UIKit.SemiBold, 22, UIKit.TextFaint);
        UIKit.Place(meterLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-500f, -40f), new Vector2(200f, 26f));
        meterLabel.rectTransform.pivot = new Vector2(0f, 0.5f);
        RectTransform meter = UIKit.Empty("Meter", root);
        UIKit.Place(meter, new Vector2(0.5f, 0.5f), new Vector2(0f, -78f), new Vector2(ScaleWidth, 26f));
        bars = new Image[20];
        for (int i = 0; i < bars.Length; i++)
        {
            RectTransform bar = UIKit.Box("Bar", meter, new Color(1f, 1f, 1f, 0.12f));
            bar.anchorMin = bar.anchorMax = new Vector2(i / (float)bars.Length, 0.5f);
            bar.pivot = new Vector2(0f, 0.5f);
            bar.sizeDelta = new Vector2(ScaleWidth / bars.Length - 6f, 26f);
            bars[i] = bar.GetComponent<Image>();
        }

        voiceLine = UIKit.Label("Voice", root, "", UIKit.Medium, 34, UIKit.Text, TextAnchor.MiddleCenter);
        UIKit.Place(voiceLine.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -170f), new Vector2(1400f, 44f));
        status = UIKit.Label("Status", root, "", UIKit.Bold, 34, UIKit.Good, TextAnchor.MiddleCenter);
        UIKit.Place(status.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -240f), new Vector2(1200f, 40f));

        RectTransform hints = UIKit.KeyHints(root, ("A / D", "TUNE"), ("SHIFT", "FINE"), ("ESC", "LEAVE"));
        UIKit.Place(hints, new Vector2(0.5f, 0f), new Vector2(-200f, 48f), new Vector2(0f, 32f));
    }

    protected override void Tick()
    {
        float dt = Time.unscaledDeltaTime;
        float distance = Mathf.Abs(frequency - target);
        float strength = Mathf.Clamp01(1f - distance / HearRange);
        strength *= strength;

        if (lockedAt >= 0f)
        {
            SignalAudio.Instance.Set(0.05f, 1f);
            voiceLine.text = "\"...I hear you. Stay on this channel.\"";
            if (Age - lockedAt > 2.4f)
                Close();
            return;
        }

        if (Back())
        {
            Close();
            return;
        }

        float input = HorizontalHeld();
        float rate = FineHeld() ? 0.12f : 1.4f;
        frequency = Mathf.Clamp(frequency + input * rate * dt, MinFrequency, MaxFrequency);

        // Holding still on the channel locks it.
        held = distance <= LockWindow && Mathf.Abs(input) < 0.01f ? held + dt : 0f;
        if (held >= LockTime)
        {
            lockedAt = Age;
            status.text = "SIGNAL LOCKED";
            frequency = target;
            Action callback = locked;
            locked = null;
            callback?.Invoke();
        }
        else if (distance <= LockWindow)
        {
            status.text = "HOLD STEADY...";
            status.color = UIKit.Text;
        }
        else
        {
            status.text = "";
        }

        SignalAudio.Instance.Set(1f - strength * 0.85f, strength);

        // Fragments of a voice drift in as the signal clears.
        fragmentClock += dt;
        if (fragmentClock > 2.6f)
        {
            fragmentClock = 0f;
            fragment = (fragment + 1) % Fragments.Length;
        }
        voiceLine.text = strength > 0.35f ? $"\"{Garble(Fragments[fragment], strength)}\"" : "";
        Color vc = UIKit.Text;
        vc.a = Mathf.InverseLerp(0.35f, 0.9f, strength);
        voiceLine.color = vc;

        readout.text = frequency.ToString("0.00") + "<size=50> MHz</size>";
        needle.anchoredPosition = new Vector2((frequency - MinFrequency) / (MaxFrequency - MinFrequency) * ScaleWidth, 0f);
        float flicker = strength * (0.85f + 0.15f * Mathf.PerlinNoise(Age * 9f, 0f));
        for (int i = 0; i < bars.Length; i++)
        {
            bool on = i < Mathf.RoundToInt(flicker * bars.Length);
            bars[i].color = on ? Color.Lerp(UIKit.Accent, UIKit.Good, i / (float)bars.Length) : new Color(1f, 1f, 1f, 0.12f);
        }
    }

    /// <summary>Drops letters from a line the weaker the signal is.</summary>
    private string Garble(string text, float strength)
    {
        var chars = text.ToCharArray();
        int seed = Mathf.FloorToInt(Age * 6f);
        for (int i = 0; i < chars.Length; i++)
        {
            if (chars[i] == ' ' || chars[i] == '.')
                continue;
            float roll = Mathf.Abs(Mathf.Sin((i + 1) * 12.9898f + seed * 78.233f) * 43758.55f) % 1f;
            if (roll > strength + 0.1f)
                chars[i] = '-';
        }
        return new string(chars);
    }

    protected override void OnClosed()
    {
        held = 0f;
    }
}
