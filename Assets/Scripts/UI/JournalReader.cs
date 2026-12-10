using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shows one of Sunil's notes as a weathered page. E or Esc puts it down.</summary>
public class JournalReader : ModalScreen
{
    private static readonly Color Paper = new Color(0.86f, 0.82f, 0.72f, 0.97f);
    private static readonly Color Ink = new Color(0.16f, 0.14f, 0.12f);

    private Text heading;
    private Text date;
    private Text body;
    private Text signature;
    private Action closed;

    public static void Show(string title, string when, string text, string signedBy, Action onClosed = null)
    {
        JournalReader reader = Get<JournalReader>();
        reader.heading.text = title.ToUpperInvariant();
        reader.date.text = when;
        reader.body.text = text;
        reader.signature.text = signedBy;
        reader.closed = onClosed;
        reader.Open();
    }

    protected override void Build(RectTransform root)
    {
        RectTransform dim = UIKit.Box("Dim", root, new Color(0f, 0f, 0f, 0.6f), raycast: true);
        UIKit.Fill(dim);

        RectTransform page = UIKit.Box("Page", root, Paper);
        UIKit.Place(page, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(860f, 860f));
        page.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
        var shadow = page.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.5f);
        shadow.effectDistance = new Vector2(10f, -10f);

        // A water stain and a torn edge so it reads as something that survived the weather.
        RectTransform stain = UIKit.Box("Stain", page, new Color(0.55f, 0.45f, 0.3f, 0.12f));
        UIKit.Place(stain, new Vector2(1f, 0f), new Vector2(-60f, 70f), new Vector2(260f, 200f));
        stain.localRotation = Quaternion.Euler(0f, 0f, 24f);
        RectTransform tape = UIKit.Box("Tape", page, new Color(0.95f, 0.92f, 0.8f, 0.55f));
        UIKit.Place(tape, new Vector2(0.5f, 1f), new Vector2(0f, 14f), new Vector2(180f, 40f));
        tape.localRotation = Quaternion.Euler(0f, 0f, 3f);

        heading = UIKit.Label("Heading", page, "", UIKit.Bold, 46, Ink);
        UIKit.Row(heading.rectTransform, 70f, 64f, 70f, 54f);
        date = UIKit.Label("Date", page, "", UIKit.SemiBold, 24, new Color(Ink.r, Ink.g, Ink.b, 0.6f));
        UIKit.Row(date.rectTransform, 70f, 120f, 70f, 30f);

        RectTransform rule = UIKit.Box("Rule", page, new Color(Ink.r, Ink.g, Ink.b, 0.25f));
        UIKit.Row(rule, 70f, 162f, 70f, 2f);

        body = UIKit.Label("Body", page, "", UIKit.Medium, 31, Ink, TextAnchor.UpperLeft);
        body.horizontalOverflow = HorizontalWrapMode.Wrap;
        body.verticalOverflow = VerticalWrapMode.Truncate;
        body.lineSpacing = 1.12f;
        UIKit.Row(body.rectTransform, 70f, 186f, 70f, 560f);

        signature = UIKit.Label("Signature", page, "", UIKit.SemiBold, 30, new Color(Ink.r, Ink.g, Ink.b, 0.8f), TextAnchor.MiddleRight);
        UIKit.Row(signature.rectTransform, 70f, 770f, 70f, 40f);

        RectTransform hints = UIKit.KeyHints(root, ("E", "PUT DOWN"));
        UIKit.Place(hints, new Vector2(0.5f, 0f), new Vector2(-80f, 40f), new Vector2(0f, 32f));
    }

    protected override void Tick()
    {
        if (Confirm() || Back())
            Close();
    }

    protected override void OnClosed()
    {
        Action callback = closed;
        closed = null;
        callback?.Invoke();
    }
}
