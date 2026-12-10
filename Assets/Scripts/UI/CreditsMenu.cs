using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The credits, opened from the title screen. Like the settings screen, it takes the place of
/// the title's menu column and hands it back on Back / Esc.
/// </summary>
public class CreditsMenu : MonoBehaviour
{
    private static CreditsMenu instance;

    private GameObject[] hidden;
    private Action onClosed;
    private GameObject backButton;

    public static bool IsOpen => instance != null && instance.gameObject.activeSelf;

    // Each section: a heading and its lines.
    private static readonly (string heading, string[] lines)[] Left =
    {
        ("MADE BY", new[]
        {
            "Team OverClocked",
            "Dulnith Liyanage  ·  Suneth Vidurasa  ·  Thenul Sahansa",
            "for the GAMORA buildathon, 2026",
        }),
        ("GAMORA OFFICIAL ASSET PACK", new[]
        {
            "Military radio set  ·  Wooden crate  ·  Power cable",
            "Bridge  ·  Coconut palm",
        }),
        ("THE ISLAND", new[]
        {
            "Free Island Collection: terrain and ground textures",
            "Poly Haven (CC0): rocks, driftwood, roots, ferns, pachira,",
            "calathea, conch shell, army crate, jerry can, generator,",
            "barrel, lantern and pier",
            "Broadleaf trees: a third-party low-poly tree pack",
        }),
    };

    private static readonly (string heading, string[] lines)[] Right =
    {
        ("CHARACTERS", new[]
        {
            "The castaway: built with MakeHuman / MPFB (CC0) in Blender",
            "Sunil's echoes and movement animations: Mixamo",
        }),
        ("TYPE", new[]
        {
            "Barlow Condensed by The Barlow Project Authors",
            "SIL Open Font License 1.1",
        }),
        ("SOUND", new[]
        {
            "Every sound in the game is synthesised in code as it plays.",
        }),
        ("BUILT WITH", new[]
        {
            "Unity 6 (URP)  ·  Blender",
            "Code written with help from Claude (Anthropic)",
        }),
    };

    /// <param name="closed">Called after closing, to restore the caller's selection.</param>
    /// <param name="replace">The caller's menu column and hints, hidden while the credits are open.</param>
    public static void Open(Action closed, params GameObject[] replace)
    {
        if (instance == null)
        {
            var go = new GameObject("Credits Menu");
            instance = go.AddComponent<CreditsMenu>();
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
        EventSystem.current?.SetSelectedGameObject(backButton);
    }

    private void Close()
    {
        gameObject.SetActive(false);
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
                    || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
        if (back)
            Close();
    }

    // ---------- Building the screen ----------

    private void Build()
    {
        RectTransform root = UIKit.Canvas(gameObject, 40);
        gameObject.AddComponent<GraphicRaycaster>();

        // Two columns of small text need a darker backdrop than the title's fade: dim the whole
        // view, then fade in more on the left as the title does.
        RectTransform dim = UIKit.Box("Dim", root, new Color(0.02f, 0.02f, 0.02f, 0.62f));
        UIKit.Fill(dim);
        RectTransform shade = UIKit.Box("Shade", root, new Color(1f, 1f, 1f, 0.9f));
        shade.anchorMin = Vector2.zero;
        shade.anchorMax = new Vector2(0f, 1f);
        shade.pivot = new Vector2(0f, 0.5f);
        shade.sizeDelta = new Vector2(1900f, 0f);
        shade.GetComponent<Image>().sprite = UIKit.FadeSprite(true);

        RectTransform column = UIKit.Empty("Column", root);
        UIKit.Place(column, new Vector2(0f, 0.5f), new Vector2(130f, 30f), new Vector2(1600f, 820f));

        RectTransform mark = UIKit.Box("Mark", column, UIKit.Accent);
        UIKit.Place(mark, new Vector2(0f, 1f), new Vector2(0f, -9f), new Vector2(12f, 12f));
        Text kicker = UIKit.Label("Kicker", column, "LAST SIGNAL", UIKit.Bold, 26, UIKit.Accent);
        UIKit.Row(kicker.rectTransform, 24f, 0f, 0f, 30f);
        Text title = UIKit.Label("Title", column, "CREDITS", UIKit.Bold, 120, UIKit.Text);
        UIKit.Row(title.rectTransform, -4f, 30f, 0f, 120f);

        RectTransform rule = UIKit.Box("Rule", column, new Color(1f, 1f, 1f, 0.15f));
        UIKit.Row(rule, 0f, 166f, 1180f, 2f);

        Sections(column, "Left", Left, 0f);
        Sections(column, "Right", Right, 800f);

        RectTransform buttons = UIKit.Empty("Buttons", column);
        UIKit.Row(buttons, 0f, 740f, 1200f, 64f);
        var layout = buttons.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        backButton = MenuButton.Create(buttons, "Back", Close).gameObject;

        RectTransform hints = UIKit.KeyHints(root, ("ESC", "BACK"));
        UIKit.Place(hints, new Vector2(0f, 0f), new Vector2(130f, 64f), new Vector2(0f, 32f));
    }

    private static void Sections(RectTransform column, string name, (string heading, string[] lines)[] sections, float left)
    {
        RectTransform list = UIKit.Empty(name, column);
        list.anchorMin = list.anchorMax = new Vector2(0f, 1f);
        list.pivot = new Vector2(0f, 1f);
        list.anchoredPosition = new Vector2(left, -196f);
        list.sizeDelta = new Vector2(760f, 530f);
        var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 2f;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        bool first = true;
        foreach (var (heading, lines) in sections)
        {
            if (!first)
                Line(list, "", UIKit.Medium, 14, UIKit.TextDim);
            first = false;
            Line(list, heading, UIKit.Bold, 24, UIKit.Accent);
            foreach (string line in lines)
                Line(list, line, UIKit.Medium, 27, UIKit.Text);
        }
    }

    private static void Line(Transform parent, string text, Font font, int size, Color color)
    {
        Text label = UIKit.Label("Line", parent, text, font, size, color);
        var element = label.gameObject.AddComponent<LayoutElement>();
        element.preferredHeight = size + 6f;
        element.preferredWidth = 760f;
    }
}
