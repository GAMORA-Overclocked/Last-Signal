using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The first minute on the beach: key hints fade in one at a time at the bottom of the screen
/// (look, move, sprint, jump and crouch, interact, pause), and each one fades out once the player
/// has actually done it. The first time the player is in the sea, a swim hint (rise / dive) shows.
/// Added at runtime, like <see cref="Survival"/>, so it needs no scene setup.
/// </summary>
public class ControlHints : MonoBehaviour
{
    private const float FadeTime = 0.35f;
    private const float Gap = 0.8f;          // Pause between one hint leaving and the next arriving.
    private const float GiveUpAfter = 30f;   // A hint the player ignores leaves on its own.

    private class Hint
    {
        public (string key, string caption)[] Keys;
        public string Text;
        public Func<bool> Done;
        public float MinShow = 2f;
        public float GiveUp = GiveUpAfter;
    }

    private readonly Queue<Hint> queue = new Queue<Hint>();
    private Hint current;
    private float shownFor;
    private float wait;
    private bool leaving;
    private bool doneSeen;
    private bool started;
    private bool swimTaught;

    private ThirdPersonController player;
    private PlayerInteractor interactor;
    private CanvasGroup group;
    private RectTransform card;
    private Text cardText;
    private RectTransform keyRow;

    // Progress the player has made towards each hint.
    private float lookAmount;
    private float moved;
    private float sprinted;
    private Vector3 lastPosition;

    // ---------- Installing ----------

    private static bool installed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => installed = false;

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
        var p = FindAnyObjectByType<ThirdPersonController>();
        if (p != null && p.GetComponent<ControlHints>() == null)
            p.gameObject.AddComponent<ControlHints>();
    }

    // ---------- Setup ----------

    private void Awake()
    {
        player = GetComponent<ThirdPersonController>();
        interactor = FindAnyObjectByType<PlayerInteractor>();
        Build();
        lastPosition = transform.position;

        queue.Enqueue(new Hint
        {
            Keys = new[] { ("MOUSE", "") },
            Text = "LOOK AROUND",
            Done = () => lookAmount > 400f,
        });
        queue.Enqueue(new Hint
        {
            Keys = new[] { ("W A S D", "") },
            Text = "MOVE",
            Done = () => moved > 4f,
        });
        queue.Enqueue(new Hint
        {
            Keys = new[] { ("SHIFT", "") },
            Text = "HOLD TO SPRINT  -  IT USES STAMINA",
            Done = () => sprinted > 1.2f,
        });
        queue.Enqueue(new Hint
        {
            Keys = new[] { ("SPACE", "JUMP"), ("C", "CROUCH") },
            Text = "",
            Done = () => Pressed(Key.Space, Key.C) || PadPressed(g => g.buttonSouth, g => g.buttonEast),
        });
        queue.Enqueue(new Hint
        {
            Keys = new[] { ("E", "") },
            Text = "WALK UP TO THINGS AND PRESS E TO USE OR PICK THEM UP",
            Done = () => interactor != null && interactor.Current != null && Pressed(Key.E),
            MinShow = 3f,
        });
        queue.Enqueue(new Hint
        {
            Keys = new[] { ("ESC", "") },
            Text = "PAUSE AND SETTINGS",
            Done = () => false,
            GiveUp = 5f,
        });
    }

    private bool Playing => !GameState.InTitle && !PauseMenu.IsPaused && !ModalScreen.IsOpen && !Blackout.IsRunning
                            && (QuestManager.Instance == null || QuestManager.Instance.Current != QuestManager.Stage.Rescued);

    // ---------- Running ----------

    private void Update()
    {
        bool playing = Playing;
        if (playing)
            Track();

        if (!started)
        {
            // Wait until the intro story has been read, then give the player a moment.
            if (playing)
            {
                wait += Time.deltaTime;
                if (wait > 2.5f)
                {
                    started = true;
                    wait = Gap;
                }
            }
            group.alpha = 0f;
            return;
        }

        if (!swimTaught && player != null && player.IsSwimming)
        {
            swimTaught = true;
            // Swimming jumps the queue: it matters right now.
            var swim = new Hint
            {
                Keys = new[] { ("SPACE", "RISE"), ("C", "DIVE") },
                Text = "",
                Done = () => player.IsDiving || !player.IsSwimming,
            };
            var rest = new List<Hint>(queue);
            queue.Clear();
            queue.Enqueue(swim);
            if (current != null && !leaving)
                queue.Enqueue(current);
            foreach (Hint h in rest)
                queue.Enqueue(h);
            if (current != null)
                leaving = true;
        }

        if (current == null)
        {
            if (!playing || queue.Count == 0)
            {
                group.alpha = 0f;
                if (queue.Count == 0 && swimTaught)
                    enabled = false; // Nothing left to teach.
                return;
            }
            wait -= Time.deltaTime;
            if (wait > 0f)
                return;
            Hint next = queue.Dequeue();
            if (next.Done())
                return; // Already done before it came up: no need to teach it.
            Show(next);
        }

        if (playing)
            shownFor += Time.deltaTime;
        if (playing && current.Done())
            doneSeen = true; // Remember a key press that came before the hint had been read.
        if (!leaving && shownFor > current.MinShow && (doneSeen || shownFor > current.GiveUp))
            leaving = true;

        float target = playing && !leaving ? 1f : 0f;
        group.alpha = Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime / FadeTime);
        card.anchoredPosition = new Vector2(0f, 150f - 12f * (1f - group.alpha));

        if (leaving && group.alpha <= 0f)
        {
            current = null;
            leaving = false;
            wait = Gap;
        }
    }

    private void Track()
    {
        if (Mouse.current != null)
            lookAmount += Mouse.current.delta.ReadValue().magnitude;
        if (Gamepad.current != null)
            lookAmount += Gamepad.current.rightStick.ReadValue().magnitude * Time.deltaTime * 300f;

        Vector3 p = transform.position;
        Vector3 step = p - lastPosition;
        step.y = 0f;
        // Ignore teleports (blackouts, respawns).
        if (step.magnitude < 2f)
            moved += step.magnitude;
        lastPosition = p;

        if (player != null && player.IsSprinting)
            sprinted += Time.deltaTime;
    }

    private static bool Pressed(params Key[] keys)
    {
        if (Keyboard.current == null)
            return false;
        foreach (Key k in keys)
            if (Keyboard.current[k].wasPressedThisFrame)
                return true;
        return false;
    }

    private static bool PadPressed(params Func<Gamepad, UnityEngine.InputSystem.Controls.ButtonControl>[] buttons)
    {
        if (Gamepad.current == null)
            return false;
        foreach (var b in buttons)
            if (b(Gamepad.current).wasPressedThisFrame)
                return true;
        return false;
    }

    // ---------- Display ----------

    private void Show(Hint hint)
    {
        current = hint;
        shownFor = 0f;
        leaving = false;
        doneSeen = false;

        for (int i = keyRow.childCount - 1; i >= 0; i--)
            Destroy(keyRow.GetChild(i).gameObject);

        foreach ((string key, string caption) in hint.Keys)
        {
            RectTransform cap = UIKit.KeyCap(keyRow, key, 34f);
            var size = cap.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = cap.sizeDelta.x;
            size.preferredHeight = 34f;
            if (!string.IsNullOrEmpty(caption))
            {
                Text label = UIKit.Label(caption, keyRow, caption, UIKit.Bold, 26, UIKit.Text);
                label.gameObject.AddComponent<LayoutElement>();
                var gap = UIKit.Empty("Gap", keyRow).gameObject.AddComponent<LayoutElement>();
                gap.preferredWidth = 18f;
            }
        }

        cardText.text = hint.Text;
        cardText.gameObject.SetActive(!string.IsNullOrEmpty(hint.Text));
    }

    private void Build()
    {
        var go = new GameObject("Control Hints");
        go.transform.SetParent(transform, false);
        RectTransform root = UIKit.Canvas(go, 11);
        group = go.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        group.alpha = 0f;

        card = UIKit.Empty("Card", root);
        UIKit.Place(card, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(0f, 56f));
        var layout = card.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 16f;
        layout.padding = new RectOffset(20, 26, 10, 10);
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        card.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        card.gameObject.AddComponent<Image>().color = UIKit.Slab;

        // An orange edge on the left, as on the objective slab.
        RectTransform edge = UIKit.Box("Edge", card, UIKit.Accent);
        edge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        edge.anchorMin = Vector2.zero;
        edge.anchorMax = new Vector2(0f, 1f);
        edge.pivot = new Vector2(0f, 0.5f);
        edge.sizeDelta = new Vector2(5f, 0f);

        keyRow = UIKit.Empty("Keys", card);
        var keys = keyRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        keys.spacing = 10f;
        keys.childAlignment = TextAnchor.MiddleCenter;
        keys.childControlWidth = keys.childControlHeight = true;
        keys.childForceExpandWidth = keys.childForceExpandHeight = false;

        cardText = UIKit.Label("Text", card, "", UIKit.Bold, 26, UIKit.TextDim);
        cardText.gameObject.AddComponent<LayoutElement>();
    }
}
