using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Sunil's old torch, once you have found it in his army crate. F switches it on and off. The
/// batteries last a couple of minutes, flicker when they're nearly flat, and recover slowly
/// while it's switched off. Its beam drives the Listener back. Added to the player
/// automatically; it does nothing until <see cref="Give"/>.
/// </summary>
public class PlayerTorch : MonoBehaviour
{
    private const float BatteryTime = 150f;   // Seconds on a full charge.
    private const float RecoverTime = 240f;   // Seconds to recover fully while off.
    private const float Range = 30f;
    private const float Angle = 48f;

    public static PlayerTorch Instance { get; private set; }

    public bool Owned { get; private set; }
    public bool On { get; private set; }
    public float Battery01 { get; private set; } = 1f;

    private ThirdPersonController player;
    private Transform view;
    private Light beam;
    private AudioSource click;
    private float seed;

    private CanvasGroup rowGroup;
    private RectTransform fill;
    private Image fillImage;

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
        if (p != null && p.GetComponent<PlayerTorch>() == null)
            p.gameObject.AddComponent<PlayerTorch>();
    }

    // ---------- Setup ----------

    private void Awake()
    {
        Instance = this;
        player = GetComponent<ThirdPersonController>();
        seed = Random.value * 50f;

        var go = new GameObject("Torch Beam");
        go.transform.SetParent(transform, false);
        beam = go.AddComponent<Light>();
        beam.type = LightType.Spot;
        beam.color = new Color(1f, 0.93f, 0.8f);
        beam.range = Range;
        beam.spotAngle = Angle;
        beam.innerSpotAngle = Angle * 0.45f;
        beam.intensity = 0f;
        beam.shadows = LightShadows.Soft;
        beam.shadowStrength = 0.9f;
        beam.enabled = false;

        click = gameObject.AddComponent<AudioSource>();
        click.playOnAwake = false;
        click.spatialBlend = 0f;
        click.volume = 0.6f;

        BuildRow();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
        if (rowGroup != null)
            Destroy(rowGroup.gameObject);
    }

    private void BuildRow()
    {
        var go = new GameObject("Torch Meter");
        RectTransform root = UIKit.Canvas(go, 11);
        rowGroup = go.AddComponent<CanvasGroup>();
        rowGroup.blocksRaycasts = false;
        rowGroup.interactable = false;
        rowGroup.alpha = 0f;

        // Under the water and stamina bars.
        RectTransform row = UIKit.Empty("Torch", root);
        UIKit.Place(row, new Vector2(0f, 1f), new Vector2(44f, -240f), new Vector2(300f, 24f));
        Text label = UIKit.Label("Label", row, "TORCH", UIKit.Bold, 18, UIKit.TextDim);
        UIKit.Row(label.rectTransform, 0f, 0f, 220f, 22f);
        RectTransform key = UIKit.KeyCap(row, "F", 22f);
        UIKit.Place(key, new Vector2(0f, 1f), new Vector2(58f, 0f), new Vector2(22f, 22f));
        RectTransform track = UIKit.Box("Track", row, UIKit.Slab);
        UIKit.Row(track, 90f, 8f, 0f, 7f);
        fill = UIKit.Box("Fill", track, new Color(1f, 0.88f, 0.55f));
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        fillImage = fill.GetComponent<Image>();
    }

    // ---------- Using it ----------

    /// <summary>The player has picked up the torch.</summary>
    public void Give()
    {
        if (Owned)
            return;
        Owned = true;
        QuestManager.Instance?.Announce("Sunil's torch. Press F to switch it on.");
    }

    private bool Playing => !GameState.InTitle && !PauseMenu.IsPaused && !ModalScreen.IsOpen && !Blackout.IsRunning;

    private void Update()
    {
        if (Owned && Playing && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            Switch(!On);
        if (On && (player.IsHeadUnderwater || Blackout.IsRunning))
            Switch(false); // No torch in the sea, and it drops when you black out.

        float dt = Time.deltaTime;
        if (On)
        {
            Battery01 = Mathf.Max(0f, Battery01 - dt / BatteryTime);
            if (Battery01 <= 0f)
            {
                Switch(false);
                QuestManager.Instance?.Announce("The torch dies. Leave it off a while and the old batteries will come back a little.");
            }
        }
        else
            Battery01 = Mathf.Min(1f, Battery01 + dt / RecoverTime);

        // Nearly flat batteries stutter.
        float flicker = 1f;
        if (Battery01 < 0.15f)
        {
            float n = Mathf.PerlinNoise(seed, Time.time * 9f);
            flicker = n < 0.3f ? 0.15f : Mathf.Lerp(0.5f, 1f, Battery01 / 0.15f);
        }
        beam.enabled = On;
        beam.intensity = On ? 9f * flicker : 0f;

        UpdateRow();
    }

    private void LateUpdate()
    {
        if (view == null)
        {
            Camera cam = Camera.main;
            view = cam != null ? cam.transform : null;
            if (view == null)
                return;
        }
        // Held at the chest, pointing where you look.
        Vector3 chest = transform.position + Vector3.up * 1.35f + transform.right * 0.18f;
        beam.transform.SetPositionAndRotation(chest, Quaternion.LookRotation(view.forward));
    }

    private void Switch(bool on)
    {
        if (on == On || (on && Battery01 < 0.03f))
            return;
        On = on;
        if (click.clip == null)
            click.clip = SoundSynth.Click();
        click.Play();
    }

    /// <summary>True if the beam is on and lights <paramref name="point"/>.</summary>
    public bool Lights(Vector3 point)
    {
        if (!On || beam.intensity < 2f)
            return false;
        Vector3 d = point - beam.transform.position;
        return d.magnitude < Range && Vector3.Angle(beam.transform.forward, d) < Angle * 0.5f;
    }

    private void UpdateRow()
    {
        float target = Owned && !(GameState.InTitle || PauseMenu.IsPaused || ModalScreen.IsOpen) ? 1f : 0f;
        rowGroup.alpha = Mathf.MoveTowards(rowGroup.alpha, target, Time.unscaledDeltaTime * 2.5f);
        fill.anchorMax = new Vector2(Battery01, 1f);
        fillImage.color = Battery01 < 0.15f ? UIKit.Accent : new Color(1f, 0.88f, 0.55f, On ? 1f : 0.55f);
    }
}
