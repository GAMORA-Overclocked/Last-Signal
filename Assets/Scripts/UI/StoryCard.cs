using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Narration over black: a few lines that fade in one after another, used for the opening
/// and closing of the story. E, Space or Esc skips ahead.
/// </summary>
public class StoryCard : ModalScreen
{
    private const float LineTime = 3.4f;
    private const float FadeTime = 0.9f;

    private Text line;
    private string[] lines;
    private int index;
    private float lineAge;
    private Action done;

    /// <summary>Shows <paramref name="text"/> line by line, then calls <paramref name="onDone"/>.</summary>
    public static void Play(Action onDone, params string[] text)
    {
        StoryCard card = Get<StoryCard>();
        card.lines = text;
        card.index = 0;
        card.lineAge = 0f;
        card.done = onDone;
        card.Open();
    }

    protected override void Build(RectTransform root)
    {
        RectTransform back = UIKit.Box("Backdrop", root, new Color(0.01f, 0.012f, 0.02f, 0.88f), raycast: true);
        UIKit.Fill(back);

        line = UIKit.Label("Line", root, "", UIKit.Medium, 44, UIKit.Text, TextAnchor.MiddleCenter);
        line.horizontalOverflow = HorizontalWrapMode.Wrap;
        UIKit.Place(line.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300f, 300f));

        RectTransform hints = UIKit.KeyHints(root, ("E", "CONTINUE"));
        UIKit.Place(hints, new Vector2(1f, 0f), new Vector2(-64f, 56f), new Vector2(0f, 32f));
        hints.pivot = new Vector2(1f, 0.5f);
    }

    protected override void Tick()
    {
        lineAge += Time.unscaledDeltaTime;
        if (Confirm() || Back())
            lineAge = Mathf.Max(lineAge, LineTime - FadeTime * 0.5f);

        if (lineAge >= LineTime)
        {
            index++;
            lineAge = 0f;
            if (index >= lines.Length)
            {
                line.text = "";
                Close();
                return;
            }
        }

        line.text = lines[index];
        float fadeIn = Mathf.Clamp01(lineAge / FadeTime);
        float fadeOut = Mathf.Clamp01((LineTime - lineAge) / (FadeTime * 0.6f));
        Color c = UIKit.Text;
        c.a = Mathf.SmoothStep(0f, 1f, Mathf.Min(fadeIn, fadeOut));
        line.color = c;
    }

    protected override void OnClosed()
    {
        Action callback = done;
        done = null;
        callback?.Invoke();
    }
}
