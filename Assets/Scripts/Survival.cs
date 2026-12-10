using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Gentle survival: water and stamina. The heat slowly dries you out (about six minutes from
/// full to empty, slower at night, faster when running). Running and swimming hard use up
/// stamina, and out of puff you can't sprint until you get your breath back. A dry throat
/// drains the colour from the world and shortens your sprint; at empty you black out and wake
/// at the camp. Drink from king coconuts under the palms or Sunil's rain drum. Added to the
/// player automatically, with two thin bars under the objective.
/// </summary>
public class Survival : MonoBehaviour
{
    private const float ThirstTime = 360f;        // Seconds from full to empty, walking by day.
    private const float StartThirst = 0.85f;
    private const float SprintTime = 14f;         // Seconds of sprinting on a full stamina bar.
    private const float SwimSprintTime = 7f;
    private const float SwimTime = 45f;           // Plain swimming tires you slowly.
    private const float RecoverTime = 5f;         // Seconds to get it all back, resting.
    private const float RecoverDelay = 0.8f;
    private const float JumpCost = 0.06f;
    private const float WindedUntil = 0.2f;       // Out of puff: no sprint until it's back to this.

    public static Survival Instance { get; private set; }

    /// <summary>Water in the body, 1 (fine) to 0 (black out).</summary>
    public float Water01 { get; private set; } = StartThirst;

    /// <summary>Stamina, 1 (fresh) to 0 (out of puff).</summary>
    public float Stamina01 { get; private set; } = 1f;

    /// <summary>The most stamina you can have: a dry throat lowers it.</summary>
    public float StaminaCap => Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(0f, 0.25f, Water01));

    public bool IsWinded { get; private set; }

    private bool toldWinded;

    private ThirdPersonController player;
    private float sinceTired;
    private bool warnedDry, warnedFaint;

    private Volume volume;
    private AudioSource voice;
    private int soundSeed;

    private CanvasGroup barsGroup;
    private RectTransform waterFill, staminaFill;
    private Image waterImage, staminaImage;
    private CanvasGroup staminaRow;

    private static readonly Color WaterColour = new Color(0.45f, 0.76f, 0.9f);

    // ---------- Installing ----------

    private static bool installed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        installed = false;
        Instance = null;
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
        var p = FindFirstObjectByType<ThirdPersonController>();
        if (p != null && p.GetComponent<Survival>() == null)
            p.gameObject.AddComponent<Survival>();
    }

    // ---------- Setup ----------

    private void Awake()
    {
        Instance = this;
        player = GetComponent<ThirdPersonController>();
        BuildVolume();
        BuildBars();

        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0f;
        voice.volume = 0.8f;
    }

    private void OnEnable()
    {
        if (player != null)
            player.Jumped += OnJumped;
    }

    private void OnDisable()
    {
        if (player != null)
        {
            player.Jumped -= OnJumped;
            player.SprintAllowed = true;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
        if (barsGroup != null)
            Destroy(barsGroup.gameObject);
        if (volume != null)
            Destroy(volume.gameObject);
    }

    private void BuildVolume()
    {
        var go = new GameObject("Thirst Grade");
        volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 15f;
        volume.weight = 0f;
        volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
        volume.profile.name = "Thirst";
        var grade = volume.profile.Add<ColorAdjustments>(true);
        grade.saturation.Override(-60f);
        grade.contrast.Override(12f);
        grade.colorFilter.Override(new Color(1f, 0.93f, 0.82f));
        var vignette = volume.profile.Add<Vignette>(true);
        vignette.color.Override(new Color(0.12f, 0.03f, 0f));
        vignette.intensity.Override(0.42f);
        vignette.smoothness.Override(0.55f);
    }

    private void BuildBars()
    {
        var go = new GameObject("Survival Bars");
        RectTransform root = UIKit.Canvas(go, 11);
        barsGroup = go.AddComponent<CanvasGroup>();
        barsGroup.blocksRaycasts = false;
        barsGroup.interactable = false;
        barsGroup.alpha = 0f;

        // Under the objective panel, in the same column.
        RectTransform block = UIKit.Empty("Meters", root);
        UIKit.Place(block, new Vector2(0f, 1f), new Vector2(44f, -184f), new Vector2(300f, 52f));
        waterFill = Bar(block, "WATER", 0f, WaterColour, out waterImage, out _);
        staminaFill = Bar(block, "STAMINA", 28f, UIKit.Good, out staminaImage, out staminaRow);
    }

    private static RectTransform Bar(RectTransform parent, string caption, float top, Color colour, out Image image, out CanvasGroup group)
    {
        RectTransform row = UIKit.Empty(caption, parent);
        UIKit.Row(row, 0f, top, 0f, 22f);
        group = row.gameObject.AddComponent<CanvasGroup>();
        Text label = UIKit.Label("Label", row, caption, UIKit.Bold, 18, UIKit.TextDim);
        UIKit.Row(label.rectTransform, 0f, 0f, 220f, 22f);
        RectTransform track = UIKit.Box("Track", row, UIKit.Slab);
        UIKit.Row(track, 90f, 8f, 0f, 7f);
        RectTransform fill = UIKit.Box("Fill", track, colour);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        image = fill.GetComponent<Image>();
        return fill;
    }

    // ---------- Every frame ----------

    private bool Playing => !GameState.InTitle && !PauseMenu.IsPaused && !ModalScreen.IsOpen && !Blackout.IsRunning;

    private void Update()
    {
        if (Playing && Time.deltaTime > 0f)
        {
            UpdateWater(Time.deltaTime);
            UpdateStamina(Time.deltaTime);
        }
        player.SprintAllowed = !IsWinded;

        // The world greys out as you dry out.
        float dry = Mathf.InverseLerp(0.3f, 0.02f, Water01);
        volume.weight = Mathf.MoveTowards(volume.weight, dry, Time.deltaTime * 0.5f);

        UpdateBars();
    }

    private void UpdateWater(float dt)
    {
        float night = TimeOfDay.Instance != null ? Mathf.InverseLerp(1.5f, 3f, TimeOfDay.Instance.Position) : 0f;
        float rate = Mathf.Lerp(1f, 0.65f, night) * (player.IsSprinting ? 1.6f : 1f);
        Water01 = Mathf.Max(0f, Water01 - dt * rate / ThirstTime);

        if (Water01 < 0.3f && !warnedDry)
        {
            warnedDry = true;
            QuestManager.Instance?.Announce("Your mouth is dry. Look for king coconuts under the palms, or Sunil's rain drum at the camp.");
        }
        if (Water01 < 0.1f && !warnedFaint)
        {
            warnedFaint = true;
            QuestManager.Instance?.Announce("Your head swims with the heat. Drink something, now.");
        }
        if (Water01 <= 0f)
        {
            Blackout.AtCamp("The heat takes you. You come round by the camp, lips cracked.");
            Water01 = 0.45f;
            Stamina01 = StaminaCap;
            IsWinded = false;
            warnedDry = warnedFaint = false;
        }
    }

    private void UpdateStamina(float dt)
    {
        float use = 0f;
        if (player.IsSprinting)
            use = 1f / (player.IsSwimming ? SwimSprintTime : SprintTime);
        else if (player.IsSwimming && player.PlanarSpeed > 0.1f)
            use = 1f / SwimTime;

        if (use > 0f)
        {
            Stamina01 -= use * dt;
            sinceTired = 0f;
        }
        else
        {
            sinceTired += dt;
            if (sinceTired > RecoverDelay)
                Stamina01 += dt / RecoverTime * (player.IsSwimming ? 0.4f : 1f);
        }
        Stamina01 = Mathf.Clamp(Stamina01, 0f, StaminaCap);

        if (Stamina01 <= 0f && !IsWinded)
        {
            IsWinded = true;
            if (!toldWinded)
            {
                toldWinded = true;
                QuestManager.Instance?.Announce("Out of breath. Walk a moment and you can run again.");
            }
            if (!player.IsHeadUnderwater)
                Say(SoundSynth.Pant(soundSeed++), 0.7f);
        }
        else if (IsWinded && Stamina01 >= Mathf.Min(WindedUntil, StaminaCap * 0.9f))
            IsWinded = false;
    }

    private void OnJumped()
    {
        Stamina01 = Mathf.Max(0f, Stamina01 - JumpCost);
        sinceTired = 0f;
    }

    private void UpdateBars()
    {
        float target = GameState.InTitle || PauseMenu.IsPaused || ModalScreen.IsOpen ? 0f : 1f;
        barsGroup.alpha = Mathf.MoveTowards(barsGroup.alpha, target, Time.unscaledDeltaTime * 2.5f);

        waterFill.anchorMax = new Vector2(Water01, 1f);
        staminaFill.anchorMax = new Vector2(Stamina01, 1f);
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f);
        waterImage.color = Water01 < 0.3f ? Color.Lerp(UIKit.Accent, Color.white, pulse * 0.35f) : WaterColour;
        staminaImage.color = IsWinded ? Color.Lerp(UIKit.Accent, UIKit.Good, 0.3f) : UIKit.Good;

        // Stamina only needs to be seen while it is being used.
        bool resting = Stamina01 >= StaminaCap - 0.001f && !IsWinded;
        staminaRow.alpha = Mathf.MoveTowards(staminaRow.alpha, resting ? 0.35f : 1f, Time.unscaledDeltaTime * 2f);
    }

    // ---------- Drinking ----------

    /// <summary>Drinks <paramref name="amount"/> of a full bar of water.</summary>
    public void Drink(float amount, bool coconut)
    {
        Water01 = Mathf.Min(1f, Water01 + amount);
        if (Water01 > 0.35f)
            warnedDry = false;
        if (Water01 > 0.15f)
            warnedFaint = false;
        Say(SoundSynth.Drink(soundSeed++, coconut), 0.85f);
    }

    public bool IsThirsty => Water01 < 0.97f;

    private void Say(AudioClip clip, float volumeScale)
    {
        if (voice == null || clip == null)
            return;
        voice.Stop();
        if (voice.clip != null)
            Destroy(voice.clip); // Each sound is made fresh, so let the last one go.
        voice.clip = clip;
        voice.volume = volumeScale;
        voice.Play();
    }
}
