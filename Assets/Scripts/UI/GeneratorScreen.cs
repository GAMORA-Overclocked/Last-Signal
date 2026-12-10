using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pull-starting the generator: a needle swings across a gauge and E pulls the cord. Three
/// clean pulls in the green start it; a bad pull floods the engine and it has to rest.
/// Each good pull makes the next one faster.
/// </summary>
public class GeneratorScreen : ModalScreen
{
    private const int PullsNeeded = 3;
    private const float TrackWidth = 900f;
    private const float FloodTime = 2.6f;

    private RectTransform zone;
    private RectTransform needle;
    private Text status;
    private readonly Image[] lamps = new Image[PullsNeeded];

    private Action started;
    private int pulls;
    private float position;
    private float direction = 1f;
    private float speed;
    private float zoneCentre;
    private float zoneWidth;
    private float flooded;
    private float doneAt = -1f;
    private readonly System.Random random = new System.Random();

    public static void Show(Action onStarted)
    {
        GeneratorScreen screen = Get<GeneratorScreen>();
        screen.started = onStarted;
        screen.pulls = 0;
        screen.flooded = 0f;
        screen.doneAt = -1f;
        screen.position = 0f;
        screen.direction = 1f;
        screen.NewZone();
        screen.status.text = "PULL WHEN THE NEEDLE IS IN THE GREEN";
        screen.status.color = UIKit.TextDim;
        screen.Open();
    }

    protected override void Build(RectTransform root)
    {
        RectTransform dim = UIKit.Box("Dim", root, new Color(0f, 0f, 0f, 0.6f), raycast: true);
        UIKit.Fill(dim);

        Text kicker = UIKit.Label("Kicker", root, "SUNIL'S GENERATOR", UIKit.Bold, 26, UIKit.Accent, TextAnchor.MiddleCenter);
        UIKit.Place(kicker.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(900f, 34f));
        Text title = UIKit.Label("Title", root, "PULL START", UIKit.Bold, 84, UIKit.Text, TextAnchor.MiddleCenter);
        UIKit.Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 160f), new Vector2(1200f, 90f));

        RectTransform track = UIKit.Box("Track", root, new Color(0.08f, 0.08f, 0.07f, 0.92f));
        UIKit.Place(track, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(TrackWidth, 70f));
        zone = UIKit.Box("Zone", track, new Color(UIKit.Good.r, UIKit.Good.g, UIKit.Good.b, 0.75f));
        zone.anchorMin = zone.anchorMax = new Vector2(0f, 0.5f);
        zone.pivot = new Vector2(0.5f, 0.5f);
        needle = UIKit.Box("Needle", track, Color.white);
        needle.anchorMin = needle.anchorMax = new Vector2(0f, 0.5f);
        needle.pivot = new Vector2(0.5f, 0.5f);
        needle.sizeDelta = new Vector2(8f, 96f);

        RectTransform lampRow = UIKit.Empty("Pulls", root);
        UIKit.Place(lampRow, new Vector2(0.5f, 0.5f), new Vector2(0f, -70f), new Vector2(200f, 26f));
        for (int i = 0; i < PullsNeeded; i++)
        {
            RectTransform lamp = UIKit.Box("Pull " + i, lampRow, new Color(1f, 1f, 1f, 0.15f));
            UIKit.Place(lamp, new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 46f, 0f), new Vector2(30f, 14f));
            lamps[i] = lamp.GetComponent<Image>();
        }

        status = UIKit.Label("Status", root, "", UIKit.Bold, 34, UIKit.TextDim, TextAnchor.MiddleCenter);
        UIKit.Place(status.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -130f), new Vector2(1400f, 40f));

        RectTransform hints = UIKit.KeyHints(root, ("E", "PULL"), ("ESC", "LEAVE"));
        UIKit.Place(hints, new Vector2(0.5f, 0f), new Vector2(-120f, 48f), new Vector2(0f, 32f));
    }

    private void NewZone()
    {
        zoneWidth = Mathf.Lerp(0.2f, 0.16f, pulls / (float)(PullsNeeded - 1));
        zoneCentre = 0.15f + (float)random.NextDouble() * 0.7f;
        speed = 0.75f + pulls * 0.22f;
    }

    protected override void Tick()
    {
        float dt = Time.unscaledDeltaTime;

        if (doneAt >= 0f)
        {
            if (Age - doneAt > 1.4f)
                Close();
            return;
        }

        if (Back())
        {
            Close();
            return;
        }

        if (flooded > 0f)
        {
            flooded -= dt;
            status.text = $"FLOODED. LET IT REST... {Mathf.CeilToInt(flooded)}";
            if (flooded <= 0f)
            {
                status.text = "TRY AGAIN";
                status.color = UIKit.TextDim;
                NewZone();
            }
        }
        else
        {
            position += direction * speed * dt;
            if (position > 1f) { position = 1f; direction = -1f; }
            if (position < 0f) { position = 0f; direction = 1f; }

            if (Confirm())
            {
                if (Mathf.Abs(position - zoneCentre) <= zoneWidth * 0.5f)
                {
                    pulls++;
                    if (pulls >= PullsNeeded)
                    {
                        status.text = "THE ENGINE CATCHES AND ROARS.";
                        status.color = UIKit.Good;
                        doneAt = Age;
                        Action callback = started;
                        started = null;
                        callback?.Invoke();
                    }
                    else
                    {
                        status.text = pulls == 1 ? "IT COUGHS..." : "ALMOST...";
                        status.color = UIKit.Text;
                        NewZone();
                    }
                }
                else
                {
                    pulls = 0;
                    flooded = FloodTime;
                    status.color = UIKit.Accent;
                }
            }
        }

        zone.anchoredPosition = new Vector2(zoneCentre * TrackWidth, 0f);
        zone.sizeDelta = new Vector2(zoneWidth * TrackWidth, 70f);
        needle.anchoredPosition = new Vector2(position * TrackWidth, 0f);
        for (int i = 0; i < PullsNeeded; i++)
            lamps[i].color = i < pulls ? UIKit.Good : new Color(1f, 1f, 1f, 0.15f);
    }
}
