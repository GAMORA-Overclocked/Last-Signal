using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The start screen. The camera circles the island while the menu is up; Play glides it
/// down behind the player and hands over control. Lives in the level itself, so there is
/// no loading between the menu and the game.
/// </summary>
public class TitleScreen : MonoBehaviour
{
    [Header("Fly-over")]
    [SerializeField, Min(5f)] private float orbitRadius = 40f;
    [SerializeField, Min(2f)] private float orbitHeight = 9f;
    [Tooltip("Degrees per second.")]
    [SerializeField] private float orbitSpeed = 2.5f;
    [Tooltip("The camera never flies lower than this above the ground or sea.")]
    [SerializeField, Min(1f)] private float minClearance = 6f;

    [Header("Transition")]
    [SerializeField, Min(0.1f)] private float fadeInTime = 1.8f;
    [SerializeField, Min(0.1f)] private float blendTime = 2.4f;

    private enum Phase { Menu, Leaving, Done }

    private Phase phase = Phase.Menu;
    private Transform cam;
    private Transform player;
    private ThirdPersonCamera rig;
    private ThirdPersonController controller;
    private PlayerInteractor interactor;

    private Vector3 center;
    private float angle;
    private float time;
    private Vector3 leaveFrom;
    private Quaternion leaveFromRotation;
    private float leaveTime;

    private CanvasGroup menuGroup;
    private Image blackout;
    private Image signalDot;
    private GameObject firstButton;
    private GameObject column;
    private GameObject settingsButton;
    private GameObject creditsButton;
    private GameObject hintRow;

    private void Awake()
    {
        if (GameState.SkipTitle)
        {
            // Restarting: go straight back into play.
            GameState.SkipTitle = false;
            phase = Phase.Done;
            gameObject.SetActive(false);
            return;
        }

        GameState.EnterTitle();

        rig = FindAnyObjectByType<ThirdPersonCamera>();
        controller = FindAnyObjectByType<ThirdPersonController>();
        interactor = FindAnyObjectByType<PlayerInteractor>();
        cam = rig != null ? rig.transform : Camera.main.transform;
        player = controller != null ? controller.transform : null;

        SetGameplay(false);

        center = player != null ? player.position : cam.position;
        angle = SeawardAngle();

        UIKit.EnsureEventSystem();
        BuildCanvas();
    }

    private void Start()
    {
        if (phase != Phase.Menu)
            return;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        EventSystem.current?.SetSelectedGameObject(firstButton);
        PlaceOrbitCamera();
    }

    private void LateUpdate()
    {
        time += Time.unscaledDeltaTime;
        blackout.color = new Color(0f, 0f, 0f, 1f - Mathf.SmoothStep(0f, 1f, time / fadeInTime));
        // "No signal" indicator blinks like a dead radio light.
        signalDot.color = new Color(UIKit.Accent.r, UIKit.Accent.g, UIKit.Accent.b,
            Mathf.Repeat(time, 1.2f) < 0.7f ? 1f : 0.15f);

        switch (phase)
        {
            case Phase.Menu:
                angle += orbitSpeed * Time.deltaTime;
                PlaceOrbitCamera();
                break;
            case Phase.Leaving:
                UpdateLeaving();
                break;
        }
    }

    // ---------- Menu actions ----------

    private void Play()
    {
        if (phase != Phase.Menu)
            return;
        phase = Phase.Leaving;
        leaveFrom = cam.position;
        leaveFromRotation = cam.rotation;
        leaveTime = 0f;
        menuGroup.interactable = false;
        menuGroup.blocksRaycasts = false;
        EventSystem.current?.SetSelectedGameObject(null);
        if (rig != null)
            rig.FaceBehindTarget();
    }

    private void OpenSettings()
    {
        if (phase != Phase.Menu)
            return;
        SettingsMenu.Open(() => EventSystem.current?.SetSelectedGameObject(settingsButton), column, hintRow);
    }

    private void OpenCredits()
    {
        if (phase != Phase.Menu)
            return;
        CreditsMenu.Open(() => EventSystem.current?.SetSelectedGameObject(creditsButton), column, hintRow);
    }

    private static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------- Camera ----------

    private void PlaceOrbitCamera()
    {
        Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * orbitRadius;
        Vector3 position = center + offset;
        position.y = Mathf.Max(center.y + orbitHeight, FloorAt(position) + minClearance);

        // Aim above the player for a low, cinematic angle with sky in the frame.
        Vector3 focus = center + Vector3.up * 7f;
        cam.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
    }

    private void UpdateLeaving()
    {
        leaveTime += Time.deltaTime;
        float t = Mathf.Clamp01(leaveTime / blendTime);
        float ease = t * t * (3f - 2f * t);
        menuGroup.alpha = 1f - Mathf.Clamp01(leaveTime / 0.5f);

        Vector3 goal;
        Quaternion goalRotation;
        if (rig != null)
            rig.GetPose(out goal, out goalRotation);
        else
        {
            goal = cam.position;
            goalRotation = cam.rotation;
        }

        // Glide in on an arc so the path clears hills between the orbit and the player.
        Vector3 position = Vector3.Lerp(leaveFrom, goal, ease);
        position.y += Mathf.Sin(ease * Mathf.PI) * 6f;
        position.y = Mathf.Max(position.y, FloorAt(position) + Mathf.Lerp(minClearance, 0.5f, ease));
        if (t >= 1f)
            position = goal;
        cam.SetPositionAndRotation(position, Quaternion.Slerp(leaveFromRotation, goalRotation, ease));

        if (t >= 1f)
        {
            phase = Phase.Done;
            SetGameplay(true);
            GameState.Begin();
            gameObject.SetActive(false);
        }
    }

    /// <summary>The highest of the ground and the sea under a point.</summary>
    private static float FloorAt(Vector3 position)
    {
        float floor = float.MinValue;
        if (Physics.Raycast(position + Vector3.up * 500f, Vector3.down, out RaycastHit hit, 2000f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            floor = hit.point.y;
        if (WaterVolume.TryGetSurface(position, out float sea))
            floor = Mathf.Max(floor, sea);
        return floor == float.MinValue ? position.y : floor;
    }

    /// <summary>Starts the orbit out over the water, looking back at the island.</summary>
    private float SeawardAngle()
    {
        float best = 0f;
        float lowest = float.MaxValue;
        for (int i = 0; i < 24; i++)
        {
            float a = i * 15f;
            Vector3 point = center + Quaternion.Euler(0f, a, 0f) * Vector3.forward * orbitRadius;
            float ground = Physics.Raycast(point + Vector3.up * 500f, Vector3.down, out RaycastHit hit, 2000f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point.y : float.MinValue;
            if (ground < lowest)
            {
                lowest = ground;
                best = a;
            }
        }

        return best;
    }

    private void SetGameplay(bool on)
    {
        if (rig != null)
            rig.enabled = on;
        if (controller != null)
            controller.enabled = on;
        if (interactor != null)
            interactor.enabled = on;
    }

    // ---------- Building the screen ----------

    private void BuildCanvas()
    {
        RectTransform root = UIKit.Canvas(gameObject, 20);
        gameObject.AddComponent<GraphicRaycaster>();

        RectTransform menu = UIKit.Empty("Menu", root);
        UIKit.Fill(menu);
        menuGroup = menu.gameObject.AddComponent<CanvasGroup>();

        // Darken the left side so the text reads over a bright beach.
        RectTransform shade = UIKit.Box("Shade", menu, Color.white);
        shade.anchorMin = Vector2.zero;
        shade.anchorMax = new Vector2(0f, 1f);
        shade.pivot = new Vector2(0f, 0.5f);
        shade.sizeDelta = new Vector2(1250f, 0f);
        shade.GetComponent<Image>().sprite = UIKit.FadeSprite(true);
        shade.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.92f);

        RectTransform column = UIKit.Empty("Column", menu);
        this.column = column.gameObject;
        UIKit.Place(column, new Vector2(0f, 0.5f), new Vector2(130f, 40f), new Vector2(900f, 620f));

        RectTransform mark = UIKit.Box("Mark", column, UIKit.Accent);
        UIKit.Place(mark, new Vector2(0f, 1f), new Vector2(0f, -9f), new Vector2(12f, 12f));
        Text kicker = UIKit.Label("Kicker", column, "ISLAND SURVIVAL", UIKit.Bold, 26, UIKit.Accent);
        UIKit.Row(kicker.rectTransform, 24f, 0f, 0f, 30f);

        Text title = UIKit.Label("Title", column, "LAST SIGNAL", UIKit.Bold, 176, UIKit.Text);
        UIKit.Row(title.rectTransform, -6f, 30f, 0f, 170f);
        var shadow = title.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.5f);
        shadow.effectDistance = new Vector2(3f, -3f);

        Text tagline = UIKit.Label("Tagline", column,
            "The radio is dead. Find the parts, restore power and call for rescue.",
            UIKit.Medium, 30, UIKit.TextDim);
        UIKit.Row(tagline.rectTransform, 0f, 206f, 0f, 36f);

        RectTransform rule = UIKit.Box("Rule", column, new Color(1f, 1f, 1f, 0.15f));
        UIKit.Row(rule, 0f, 270f, 420f, 2f);

        RectTransform list = UIKit.Empty("Buttons", column);
        UIKit.Row(list, 0f, 296f, 0f, 330f);
        var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 4f;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        MenuButton play = MenuButton.Create(list, "Play", Play);
        settingsButton = MenuButton.Create(list, "Settings", OpenSettings).gameObject;
        creditsButton = MenuButton.Create(list, "Credits", OpenCredits).gameObject;
        MenuButton.Create(list, "Quit", Quit);
        firstButton = play.gameObject;

        RectTransform hints = UIKit.KeyHints(menu,
            ("W A S D", "MOVE"), ("SHIFT", "SPRINT"), ("SPACE", "JUMP"), ("C", "CROUCH"), ("E", "INTERACT"));
        hintRow = hints.gameObject;
        UIKit.Place(hints, new Vector2(0f, 0f), new Vector2(130f, 64f), new Vector2(0f, 32f));

        // Top-right status: a blinking light and "NO SIGNAL".
        RectTransform status = UIKit.Empty("Status", menu);
        UIKit.Place(status, new Vector2(1f, 1f), new Vector2(-60f, -50f), new Vector2(220f, 30f));
        RectTransform dot = UIKit.Box("Dot", status, UIKit.Accent);
        UIKit.Place(dot, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(12f, 12f));
        signalDot = dot.GetComponent<Image>();
        Text statusText = UIKit.Label("Text", status, "NO SIGNAL", UIKit.Bold, 24, UIKit.TextDim);
        UIKit.Fill(statusText.rectTransform);
        statusText.rectTransform.offsetMin = new Vector2(24f, 0f);

        RectTransform black = UIKit.Box("Fade", root, Color.black);
        UIKit.Fill(black);
        blackout = black.GetComponent<Image>();
    }
}
