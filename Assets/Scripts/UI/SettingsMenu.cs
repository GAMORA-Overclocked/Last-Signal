using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The options screen, opened from the title screen or the pause menu. It takes the place
/// of the caller's menu column and hands it back on Back / Esc.
/// </summary>
public class SettingsMenu : MonoBehaviour
{
    private static SettingsMenu instance;
    private static int closedFrame = -1;

    private GameObject[] hidden;
    private Action onClosed;
    private OptionRow[] rows;
    private GameObject firstRow;

    public static bool IsOpen => instance != null && instance.gameObject.activeSelf;

    /// <summary>True while open and on the frame it closed, so Esc doesn't also close the menu behind it.</summary>
    public static bool HandlesEscape => IsOpen || closedFrame == Time.frameCount;

    /// <param name="closed">Called after closing, to restore the caller's selection.</param>
    /// <param name="replace">The caller's menu column and hints, hidden while settings are open.</param>
    public static void Open(Action closed, params GameObject[] replace)
    {
        if (instance == null)
        {
            var go = new GameObject("Settings Menu");
            instance = go.AddComponent<SettingsMenu>();
        }

        instance.Show(replace, closed);
    }

    private void Awake()
    {
        UIKit.EnsureEventSystem();
        Build();
        gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    private void Show(GameObject[] replace, Action closed)
    {
        hidden = replace;
        onClosed = closed;
        SetHidden(false);
        gameObject.SetActive(true);
        foreach (OptionRow row in rows)
            row.Refresh();
        EventSystem.current?.SetSelectedGameObject(firstRow);
    }

    private void Close()
    {
        gameObject.SetActive(false);
        closedFrame = Time.frameCount;
        SetHidden(true);
        onClosed?.Invoke();
    }

    private void SetHidden(bool visible)
    {
        if (hidden == null)
            return;
        foreach (GameObject go in hidden)
            if (go != null)
                go.SetActive(visible);
    }

    private void Update()
    {
        bool back = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                    || (Gamepad.current != null && (Gamepad.current.buttonEast.wasPressedThisFrame
                                                    || Gamepad.current.startButton.wasPressedThisFrame));
        if (back)
            Close();
    }

    // ---------- Building the screen ----------

    private void Build()
    {
        RectTransform root = UIKit.Canvas(gameObject, 40);
        gameObject.AddComponent<GraphicRaycaster>();

        // Over the title screen the backdrop is bright, so add a shade of its own.
        RectTransform shade = UIKit.Box("Shade", root, new Color(1f, 1f, 1f, 0.75f));
        shade.anchorMin = Vector2.zero;
        shade.anchorMax = new Vector2(0f, 1f);
        shade.pivot = new Vector2(0f, 0.5f);
        shade.sizeDelta = new Vector2(1300f, 0f);
        shade.GetComponent<Image>().sprite = UIKit.FadeSprite(true);

        RectTransform column = UIKit.Empty("Column", root);
        UIKit.Place(column, new Vector2(0f, 0.5f), new Vector2(130f, 30f), new Vector2(900f, 720f));

        RectTransform mark = UIKit.Box("Mark", column, UIKit.Accent);
        UIKit.Place(mark, new Vector2(0f, 1f), new Vector2(0f, -9f), new Vector2(12f, 12f));
        Text kicker = UIKit.Label("Kicker", column, "OPTIONS", UIKit.Bold, 26, UIKit.Accent);
        UIKit.Row(kicker.rectTransform, 24f, 0f, 0f, 30f);
        Text title = UIKit.Label("Title", column, "SETTINGS", UIKit.Bold, 120, UIKit.Text);
        UIKit.Row(title.rectTransform, -4f, 30f, 0f, 120f);

        RectTransform rule = UIKit.Box("Rule", column, new Color(1f, 1f, 1f, 0.15f));
        UIKit.Row(rule, 0f, 166f, 380f, 2f);

        RectTransform list = UIKit.Empty("Rows", column);
        UIKit.Row(list, 0f, 190f, 0f, 520f);
        var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 4f;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        rows = new[]
        {
            OptionRow.Create(list, "Look sensitivity",
                () => Settings.Sensitivity.ToString("0.0") + "x",
                d => Settings.Sensitivity = Mathf.Round((Settings.Sensitivity + d * 0.1f) * 10f) / 10f,
                () => Mathf.InverseLerp(Settings.MinSensitivity, Settings.MaxSensitivity, Settings.Sensitivity)),
            OptionRow.Create(list, "Invert look",
                () => Settings.InvertY ? "On" : "Off",
                _ => Settings.InvertY = !Settings.InvertY),
            OptionRow.Create(list, "Field of view",
                () => Mathf.RoundToInt(Settings.FieldOfView).ToString(),
                d => Settings.FieldOfView += d * 5f,
                () => Mathf.InverseLerp(Settings.MinFieldOfView, Settings.MaxFieldOfView, Settings.FieldOfView)),
            OptionRow.Create(list, "Graphics",
                () => Settings.GraphicsNames[Settings.Quality],
                d => Settings.Quality += d),
            OptionRow.Create(list, "Fullscreen",
                () => Settings.Fullscreen ? "On" : "Off",
                _ => Settings.Fullscreen = !Settings.Fullscreen),
            OptionRow.Create(list, "Master volume",
                () => Mathf.RoundToInt(Settings.Volume * 100f) + "%",
                d => Settings.Volume = Mathf.Round(Settings.Volume * 10f + d) / 10f,
                () => Settings.Volume),
        };
        firstRow = rows[0].gameObject;

        MenuButton back = MenuButton.Create(list, "Back", Close);
        var spacer = back.gameObject.GetComponent<LayoutElement>();
        spacer.minHeight = 58f;

        RectTransform hints = UIKit.KeyHints(root, ("A / D", "CHANGE"), ("W / S", "SELECT"), ("ESC", "BACK"));
        UIKit.Place(hints, new Vector2(0f, 0f), new Vector2(130f, 64f), new Vector2(0f, 32f));
    }
}
