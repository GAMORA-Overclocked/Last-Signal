using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The game's rugged survival look in one place: condensed fonts, colours, flat slabs,
/// and small builders, so every screen (HUD, title, pause, settings) matches.
/// </summary>
public static class UIKit
{
    // ---------- Palette ----------
    public static readonly Color Slab = new Color(0.07f, 0.07f, 0.065f, 0.82f);
    public static readonly Color SlabLight = new Color(0.16f, 0.155f, 0.145f, 0.9f);
    public static readonly Color Accent = new Color(0.86f, 0.4f, 0.16f);
    public static readonly Color Good = new Color(0.52f, 0.68f, 0.26f);
    public static readonly Color Text = new Color(0.92f, 0.9f, 0.86f);
    public static readonly Color TextDim = new Color(0.66f, 0.64f, 0.6f);
    public static readonly Color TextFaint = new Color(0.66f, 0.64f, 0.6f, 0.55f);

    // ---------- Fonts ----------
    private static Font bold;
    private static Font semiBold;
    private static Font medium;

    public static Font Bold => bold != null ? bold : bold = LoadFont("BarlowCondensed-Bold");
    public static Font SemiBold => semiBold != null ? semiBold : semiBold = LoadFont("BarlowCondensed-SemiBold");
    public static Font Medium => medium != null ? medium : medium = LoadFont("BarlowCondensed-Medium");

    private static Font LoadFont(string name)
    {
        var font = Resources.Load<Font>("Fonts/" + name);
        return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    // ---------- Builders ----------

    /// <summary>A screen-space canvas that scales from a 1920x1080 layout.</summary>
    public static RectTransform Canvas(GameObject host, int order)
    {
        var canvas = host.AddComponent<UnityEngine.Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = host.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        return (RectTransform)host.transform;
    }

    /// <summary>A flat, square-cornered rectangle.</summary>
    public static RectTransform Box(string name, Transform parent, Color color, bool raycast = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        return (RectTransform)go.transform;
    }

    public static RectTransform Empty(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static Text Label(string name, Transform parent, string text, Font font, int size, Color color,
        TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var label = go.GetComponent<Text>();
        label.font = font;
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.alignment = alignment;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        return label;
    }

    /// <summary>A key cap such as [E]: a light key with the key name in dark type.</summary>
    public static RectTransform KeyCap(Transform parent, string key, float size = 40f)
    {
        RectTransform cap = Box("Key " + key, parent, new Color(Text.r, Text.g, Text.b, 0.92f));
        cap.sizeDelta = new Vector2(Mathf.Max(size, 18f + key.Length * size * 0.32f), size);
        Text label = Label("Text", cap, key, Bold, Mathf.RoundToInt(size * 0.62f), new Color(0.08f, 0.08f, 0.07f),
            TextAnchor.MiddleCenter);
        Fill(label.rectTransform);
        return cap;
    }

    /// <summary>A soft horizontal fade from dark to clear, used behind menus.</summary>
    public static Sprite FadeSprite(bool leftToRight)
    {
        const int width = 256;
        var texture = new Texture2D(width, 1, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            name = "UI Fade",
        };
        var pixels = new Color32[width];
        for (int x = 0; x < width; x++)
        {
            float t = x / (width - 1f);
            if (!leftToRight)
                t = 1f - t;
            float alpha = Mathf.Pow(1f - t, 1.15f);
            pixels[x] = new Color32(0, 0, 0, (byte)(alpha * 255f));
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, width, 1f), new Vector2(0.5f, 0.5f));
    }

    /// <summary>Makes sure menus can be clicked and navigated with keys or a pad.</summary>
    public static void EnsureEventSystem()
    {
        if (UnityEngine.EventSystems.EventSystem.current != null
            || Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() != null)
            return;

        var go = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem));
        var module = go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        module.AssignDefaultActions();
    }

    /// <summary>A row of key caps and captions, such as [E] INTERACT.</summary>
    public static RectTransform KeyHints(Transform parent, params (string key, string caption)[] hints)
    {
        RectTransform row = Empty("Key Hints", parent);
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 10f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        row.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

        foreach ((string key, string caption) in hints)
        {
            RectTransform cap = KeyCap(row, key, 30f);
            var size = cap.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = cap.sizeDelta.x;
            size.preferredHeight = 30f;
            Text label = Label(caption, row, caption, SemiBold, 22, TextDim);
            label.gameObject.AddComponent<LayoutElement>().minWidth = 0f;
            // A wider gap before the next key.
            var spacer = Empty("Gap", row).gameObject.AddComponent<LayoutElement>();
            spacer.preferredWidth = 14f;
        }

        return row;
    }

    // ---------- Layout ----------

    public static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    public static void Fill(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    /// <summary>Anchors a line to the top of its parent, inset from the sides.</summary>
    public static void Row(RectTransform rect, float left, float top, float right, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(left, -top - height);
        rect.offsetMax = new Vector2(-right, -top);
    }
}
