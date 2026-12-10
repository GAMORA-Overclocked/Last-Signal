using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A three-dial combination lock. A/D picks a dial, W/S turns it, E tries the shackle.
/// After a couple of wrong tries a hint appears.
/// </summary>
public class PadlockScreen : ModalScreen
{
    private const int Dials = 3;

    private readonly Text[] digits = new Text[Dials];
    private readonly Text[] above = new Text[Dials];
    private readonly Text[] below = new Text[Dials];
    private readonly RectTransform[] frames = new RectTransform[Dials];
    private readonly int[] value = new int[Dials];
    private RectTransform body;
    private Text status;
    private Text hintText;

    private int[] code;
    private string hint;
    private Action opened;
    private int selected;
    private int failures;
    private float shake;
    private float openedAt = -1f;

    public static void Show(int[] combination, string hintAfterFailures, Action onOpened)
    {
        PadlockScreen screen = Get<PadlockScreen>();
        screen.code = combination;
        screen.hint = hintAfterFailures;
        screen.opened = onOpened;
        screen.selected = 0;
        screen.openedAt = -1f;
        screen.status.text = "";
        screen.hintText.text = screen.failures >= 2 ? screen.hint : "";
        screen.Refresh();
        screen.Open();
    }

    protected override void Build(RectTransform root)
    {
        RectTransform dim = UIKit.Box("Dim", root, new Color(0f, 0f, 0f, 0.65f), raycast: true);
        UIKit.Fill(dim);

        Text kicker = UIKit.Label("Kicker", root, "SUNIL'S ARMY CRATE", UIKit.Bold, 26, UIKit.Accent, TextAnchor.MiddleCenter);
        UIKit.Place(kicker.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(900f, 34f));
        Text title = UIKit.Label("Title", root, "COMBINATION LOCK", UIKit.Bold, 84, UIKit.Text, TextAnchor.MiddleCenter);
        UIKit.Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 262f), new Vector2(1200f, 90f));

        // The lock: a brass body with a steel shackle.
        body = UIKit.Empty("Lock", root);
        UIKit.Place(body, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(520f, 420f));
        RectTransform shackle = UIKit.Box("Shackle", body, new Color(0.62f, 0.64f, 0.66f));
        UIKit.Place(shackle, new Vector2(0.5f, 1f), new Vector2(0f, 40f), new Vector2(300f, 150f));
        RectTransform hole = UIKit.Box("Hole", shackle, new Color(0f, 0f, 0f, 0.65f));
        UIKit.Place(hole, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(220f, 110f));
        RectTransform brass = UIKit.Box("Brass", body, new Color(0.62f, 0.46f, 0.2f));
        UIKit.Place(brass, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(520f, 320f));

        for (int i = 0; i < Dials; i++)
        {
            float x = (i - 1) * 140f;
            RectTransform frame = UIKit.Box("Dial " + i, brass, new Color(0.08f, 0.07f, 0.06f, 0.9f));
            UIKit.Place(frame, new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(110f, 230f));
            frames[i] = frame;
            above[i] = UIKit.Label("Above", frame, "", UIKit.Bold, 44, UIKit.TextFaint, TextAnchor.MiddleCenter);
            UIKit.Place(above[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 72f), new Vector2(110f, 60f));
            digits[i] = UIKit.Label("Digit", frame, "0", UIKit.Bold, 88, UIKit.Text, TextAnchor.MiddleCenter);
            UIKit.Place(digits[i].rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110f, 100f));
            below[i] = UIKit.Label("Below", frame, "", UIKit.Bold, 44, UIKit.TextFaint, TextAnchor.MiddleCenter);
            UIKit.Place(below[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -72f), new Vector2(110f, 60f));
        }

        status = UIKit.Label("Status", root, "", UIKit.Bold, 34, UIKit.Accent, TextAnchor.MiddleCenter);
        UIKit.Place(status.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -270f), new Vector2(1200f, 40f));
        hintText = UIKit.Label("Hint", root, "", UIKit.Medium, 28, UIKit.TextDim, TextAnchor.MiddleCenter);
        UIKit.Place(hintText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -318f), new Vector2(1400f, 36f));

        RectTransform hints = UIKit.KeyHints(root, ("A / D", "DIAL"), ("W / S", "TURN"), ("E", "PULL"), ("ESC", "LEAVE"));
        UIKit.Place(hints, new Vector2(0.5f, 0f), new Vector2(-260f, 48f), new Vector2(0f, 32f));
    }

    protected override void Tick()
    {
        if (openedAt >= 0f)
        {
            // Let the click land before closing.
            if (Age - openedAt > 1.1f)
                Close();
            return;
        }

        if (Back())
        {
            Close();
            return;
        }

        if (Left()) selected = (selected + Dials - 1) % Dials;
        if (Right()) selected = (selected + 1) % Dials;
        if (Up()) value[selected] = (value[selected] + 1) % 10;
        if (Down()) value[selected] = (value[selected] + 9) % 10;

        if (Confirm())
        {
            bool right = true;
            for (int i = 0; i < Dials; i++)
                right &= value[i] == code[i];

            if (right)
            {
                status.text = "CLICK. THE SHACKLE SPRINGS OPEN.";
                status.color = UIKit.Good;
                openedAt = Age;
                Action callback = opened;
                opened = null;
                callback?.Invoke();
            }
            else
            {
                failures++;
                shake = 0.35f;
                status.color = UIKit.Accent;
                status.text = "IT WON'T BUDGE.";
                if (failures >= 2)
                    hintText.text = hint;
            }
        }

        shake = Mathf.Max(0f, shake - Time.unscaledDeltaTime);
        body.anchoredPosition = new Vector2(Mathf.Sin(Age * 70f) * 14f * (shake / 0.35f), -10f);
        Refresh();
    }

    private void Refresh()
    {
        for (int i = 0; i < Dials; i++)
        {
            digits[i].text = value[i].ToString();
            above[i].text = ((value[i] + 1) % 10).ToString();
            below[i].text = ((value[i] + 9) % 10).ToString();
            bool on = i == selected;
            frames[i].GetComponent<Image>().color = on ? new Color(0.14f, 0.11f, 0.08f, 0.95f) : new Color(0.08f, 0.07f, 0.06f, 0.9f);
            digits[i].color = on ? Color.white : UIKit.TextDim;
            frames[i].localScale = Vector3.one * (on ? 1.06f : 1f);
        }
    }
}
