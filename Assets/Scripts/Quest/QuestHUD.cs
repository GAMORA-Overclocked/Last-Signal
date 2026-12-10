using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The in-game display in the survival style: objective slab with part pips, an interaction
/// prompt under the centre of the screen, pickup notifications stacking bottom-right, and the
/// rescue screen. Built in code from <see cref="UIKit"/>, so it needs no prefab.
/// </summary>
public class QuestHUD : MonoBehaviour
{
    [SerializeField] private PlayerInteractor interactor;
    [SerializeField] private InputActionReference interactAction;

    [Header("Timing")]
    [SerializeField, Min(0.5f)] private float messageDuration = 4.5f;
    [SerializeField, Min(0.1f)] private float rescueFadeTime = 2.5f;

    private const float ToastWidth = 440f;
    private const float ToastGap = 8f;
    private const int MaxToasts = 4;

    private CanvasGroup hudGroup;

    private RectTransform objectiveSlab;
    private Text objectiveTitle;
    private Text objectiveDetail;
    private GameObject pipRow;
    private readonly List<Image> pips = new List<Image>();
    private Text pipCount;
    private float objectiveFlash = 1f;
    private QuestManager.Stage shownStage = (QuestManager.Stage)(-1);

    private RectTransform prompt;
    private GameObject promptKey;
    private Text promptText;
    private GameObject holdBar;
    private RectTransform holdFill;

    private RectTransform toastRoot;
    private readonly List<Toast> toasts = new List<Toast>();
    private readonly Queue<string> pending = new Queue<string>();

    private CanvasGroup rescueGroup;
    private GameObject rescueButtons;
    private GameObject rescueFirstButton;
    private float rescueTime = -1f;
    private bool rescueStarted;
    private const float AnswerDelay = 6.5f;
    private float answerTime;

    private QuestManager quest;

    private class Toast
    {
        public RectTransform Root;
        public RectTransform Content;
        public CanvasGroup Group;
        public float Height;
        public float Age;
        public float Y;
    }

    private void Awake()
    {
        BuildCanvas();
    }

    private void Start()
    {
        quest = QuestManager.Instance;
        if (quest != null)
        {
            quest.Changed += RefreshObjective;
            quest.Announced += Enqueue;
        }

        hudGroup.alpha = GameState.InTitle ? 0f : 1f;
        RefreshObjective();
    }

    private void OnEnable() => interactAction?.action.Enable();

    private void OnDestroy()
    {
        if (quest != null)
        {
            quest.Changed -= RefreshObjective;
            quest.Announced -= Enqueue;
        }
    }

    private void Update()
    {
        // Stay out of the way while the title screen or pause menu is up.
        float target = GameState.InTitle || PauseMenu.IsPaused || ModalScreen.IsOpen ? 0f : 1f;
        hudGroup.alpha = Mathf.MoveTowards(hudGroup.alpha, target, Time.unscaledDeltaTime * 2.5f);

        UpdateObjective();
        UpdatePrompt();
        UpdateToasts();
        UpdateAnswer();
        UpdateRescue();
    }

    // ---------- Objective ----------

    private void RefreshObjective()
    {
        if (quest == null)
            return;

        objectiveTitle.text = quest.ObjectiveTitle.ToUpperInvariant();
        objectiveDetail.text = quest.ObjectiveDetail;

        bool counting = quest.Current == QuestManager.Stage.FindParts;
        pipRow.SetActive(counting);
        if (counting)
        {
            for (int i = 0; i < pips.Count; i++)
                pips[i].color = i < quest.PartsFound ? UIKit.Good : new Color(1f, 1f, 1f, 0.14f);
            pipCount.text = $"{quest.PartsFound}/{quest.PartsNeeded}";
        }

        // A new objective slides in so the change is noticed.
        if (quest.Current != shownStage)
        {
            shownStage = quest.Current;
            objectiveFlash = 0f;
        }

        if (quest.Current == QuestManager.Stage.Rescued && !rescueStarted)
        {
            rescueStarted = true;
            // First a light out on the water; the radio answers a few seconds later.
            RescueLight.Spawn();
            quest.Announce("A light, out on the water.");
            answerTime = AnswerDelay;
        }
    }

    private void UpdateAnswer()
    {
        if (answerTime <= 0f)
            return;
        answerTime -= Time.deltaTime;
        if (answerTime <= 0f)
        {
            objectiveSlab.parent.gameObject.SetActive(false);
            toastRoot.gameObject.SetActive(false);
            pending.Clear();
            // The answer comes over the radio before the end screen.
            var lines = new System.Collections.Generic.List<string>
            {
                "\"...vessel on channel sixteen, this is Colombo Coast Guard. We hear you.\"",
                "\"We've picked up a signal from that island every night for twenty years.\"",
                "\"Same voice. Same words. We never found anyone there.\"",
                "\"Stay by your fire. We're coming for you.\"",
            };
            // With Sunil's photograph in your pocket, the answer has one more thing to say.
            if (SunilsTin.Found)
                lines.Add("\"...and there's a woman here who has listened on sixteen every night since she was a girl. She says her name is Amaya.\"");
            StoryCard.Play(BeginRescue, lines.ToArray());
        }
    }

    private void UpdateObjective()
    {
        if (objectiveFlash >= 1f)
            return;
        objectiveFlash = Mathf.Min(1f, objectiveFlash + Time.deltaTime / 0.45f);
        float t = 1f - Mathf.Pow(1f - objectiveFlash, 3f);
        objectiveSlab.anchoredPosition = new Vector2(Mathf.Lerp(-40f, 0f, t), objectiveSlab.anchoredPosition.y);
        objectiveSlab.GetComponent<CanvasGroup>().alpha = t;
    }

    // ---------- Prompt ----------

    private void UpdatePrompt()
    {
        Interactable target = interactor != null && rescueTime < 0f ? interactor.Current : null;
        prompt.gameObject.SetActive(target != null);
        if (target == null)
            return;

        bool usable = target.CanInteract;
        promptKey.SetActive(usable);
        promptText.text = target.Prompt.ToUpperInvariant();
        promptText.color = usable ? UIKit.Text : UIKit.TextDim;

        bool holding = usable && target.HoldDuration > 0f;
        holdBar.SetActive(holding);
        if (holding)
            holdFill.anchorMax = new Vector2(Mathf.Max(0.001f, interactor.HoldProgress), 1f);
    }

    // ---------- Notifications ----------

    private void Enqueue(string message) => pending.Enqueue(message);

    private void UpdateToasts()
    {
        // Show waiting messages one after another rather than all in the same frame.
        bool lastSettled = toasts.Count == 0 || toasts[toasts.Count - 1].Age > 0.35f;
        if (pending.Count > 0 && lastSettled && toasts.Count < MaxToasts && !GameState.InTitle)
            toasts.Add(CreateToast(pending.Dequeue()));

        // The newest sits at the bottom; older ones are pushed up.
        float y = 0f;
        for (int i = toasts.Count - 1; i >= 0; i--)
        {
            Toast toast = toasts[i];
            toast.Age += Time.deltaTime;
            toast.Y = Mathf.Lerp(toast.Y, y, 1f - Mathf.Exp(-14f * Time.deltaTime));
            toast.Root.anchoredPosition = new Vector2(0f, toast.Y);

            float slide = Mathf.Clamp01(toast.Age / 0.3f);
            float slideEase = 1f - Mathf.Pow(1f - slide, 3f);
            toast.Content.anchoredPosition = new Vector2(Mathf.Lerp(60f, 0f, slideEase), 0f);
            toast.Group.alpha = Mathf.Min(slideEase, Mathf.Clamp01((messageDuration - toast.Age) / 0.5f));

            y += toast.Height + ToastGap;
        }

        for (int i = toasts.Count - 1; i >= 0; i--)
        {
            if (toasts[i].Age >= messageDuration)
            {
                Destroy(toasts[i].Root.gameObject);
                toasts.RemoveAt(i);
            }
        }
    }

    private Toast CreateToast(string message)
    {
        RectTransform root = UIKit.Empty("Toast", toastRoot);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(1f, 0f);

        RectTransform content = UIKit.Box("Content", root, UIKit.Slab);
        UIKit.Fill(content);
        var group = content.gameObject.AddComponent<CanvasGroup>();

        RectTransform bar = UIKit.Box("Bar", content, UIKit.Good);
        bar.anchorMin = Vector2.zero;
        bar.anchorMax = new Vector2(0f, 1f);
        bar.pivot = new Vector2(0f, 0.5f);
        bar.sizeDelta = new Vector2(5f, 0f);

        Text text = UIKit.Label("Text", content, message.ToUpperInvariant(), UIKit.SemiBold, 24, UIKit.Text);
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = new Vector2(22f, 0f);
        text.rectTransform.offsetMax = new Vector2(-16f, 0f);

        // Size the slab to the wrapped text.
        var settings = text.GetGenerationSettings(new Vector2(ToastWidth - 38f, 0f));
        float textHeight = text.cachedTextGeneratorForLayout.GetPreferredHeight(message.ToUpperInvariant(), settings)
                           / text.pixelsPerUnit;
        float height = Mathf.Max(52f, textHeight + 22f);
        root.sizeDelta = new Vector2(ToastWidth, height);

        return new Toast { Root = root, Content = content, Group = group, Height = height };
    }

    // ---------- Rescue ----------

    private void BeginRescue()
    {
        rescueTime = 0f;
        objectiveSlab.parent.gameObject.SetActive(false);
        toastRoot.gameObject.SetActive(false);
        pending.Clear();

        // Stop the player and free the mouse for the end screen.
        var controller = FindAnyObjectByType<ThirdPersonController>();
        if (controller != null)
            controller.enabled = false;
        if (interactor != null)
            interactor.enabled = false;
        var cameraRig = FindAnyObjectByType<ThirdPersonCamera>();
        if (cameraRig != null)
            cameraRig.enabled = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void UpdateRescue()
    {
        if (rescueTime < 0f)
            return;

        rescueTime += Time.deltaTime;
        rescueGroup.alpha = Mathf.SmoothStep(0f, 1f, rescueTime / rescueFadeTime);
        if (!rescueButtons.activeSelf && rescueTime > rescueFadeTime + 1f)
        {
            rescueButtons.SetActive(true);
            rescueGroup.interactable = true;
            rescueGroup.blocksRaycasts = true;
            EventSystem.current?.SetSelectedGameObject(rescueFirstButton);
        }
    }

    private static void RestartGame()
    {
        GameState.SkipTitle = true;
        ReloadScene();
    }

    private static void ReturnToMainMenu()
    {
        GameState.SkipTitle = false;
        ReloadScene();
    }

    private static void ReloadScene()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // ---------- Building the canvas ----------

    private void BuildCanvas()
    {
        RectTransform root = UIKit.Canvas(gameObject, 10);
        hudGroup = gameObject.AddComponent<CanvasGroup>();
        hudGroup.blocksRaycasts = false;
        hudGroup.interactable = false;

        BuildObjective(root);
        BuildPrompt(root);
        toastRoot = UIKit.Empty("Notifications", root);
        UIKit.Place(toastRoot, new Vector2(1f, 0f), new Vector2(-48f, 56f), new Vector2(ToastWidth, 400f));
        BuildRescue();
    }

    private void BuildObjective(RectTransform root)
    {
        RectTransform block = UIKit.Empty("Objective", root);
        UIKit.Place(block, new Vector2(0f, 1f), new Vector2(44f, -40f), new Vector2(500f, 140f));

        // Small header above the slab.
        RectTransform square = UIKit.Box("Mark", block, UIKit.Accent);
        UIKit.Place(square, new Vector2(0f, 1f), new Vector2(0f, -7f), new Vector2(10f, 10f));
        Text header = UIKit.Label("Header", block, "OBJECTIVE", UIKit.Bold, 20, UIKit.Accent);
        UIKit.Row(header.rectTransform, 18f, 0f, 0f, 24f);

        objectiveSlab = UIKit.Box("Slab", block, UIKit.Slab);
        objectiveSlab.anchorMin = new Vector2(0f, 1f);
        objectiveSlab.anchorMax = new Vector2(1f, 1f);
        objectiveSlab.pivot = new Vector2(0f, 1f);
        objectiveSlab.anchoredPosition = new Vector2(0f, -30f);
        objectiveSlab.sizeDelta = new Vector2(0f, 92f);
        objectiveSlab.gameObject.AddComponent<CanvasGroup>();

        RectTransform bar = UIKit.Box("Bar", objectiveSlab, UIKit.Accent);
        bar.anchorMin = Vector2.zero;
        bar.anchorMax = new Vector2(0f, 1f);
        bar.pivot = new Vector2(0f, 0.5f);
        bar.sizeDelta = new Vector2(5f, 0f);

        objectiveTitle = UIKit.Label("Title", objectiveSlab, "", UIKit.Bold, 36, UIKit.Text);
        UIKit.Row(objectiveTitle.rectTransform, 24f, 10f, 110f, 42f);

        objectiveDetail = UIKit.Label("Detail", objectiveSlab, "", UIKit.Medium, 23, UIKit.TextDim);
        UIKit.Row(objectiveDetail.rectTransform, 24f, 52f, 20f, 28f);

        // Part counter: three pips and a count, top-right of the slab.
        RectTransform row = UIKit.Empty("Pips", objectiveSlab);
        UIKit.Place(row, new Vector2(1f, 1f), new Vector2(-18f, -18f), new Vector2(120f, 26f));
        pipRow = row.gameObject;
        int needed = QuestManager.Instance != null ? QuestManager.Instance.PartsNeeded : 3;
        for (int i = 0; i < needed; i++)
        {
            RectTransform pip = UIKit.Box("Pip", row, Color.white);
            UIKit.Place(pip, new Vector2(1f, 0.5f), new Vector2(-46f - (needed - 1 - i) * 22f, 0f), new Vector2(18f, 8f));
            pips.Add(pip.GetComponent<Image>());
        }

        pipCount = UIKit.Label("Count", row, "", UIKit.Bold, 24, UIKit.Text, TextAnchor.MiddleRight);
        UIKit.Place(pipCount.rectTransform, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(40f, 26f));
    }

    private void BuildPrompt(RectTransform root)
    {
        prompt = UIKit.Empty("Prompt", root);
        UIKit.Place(prompt, new Vector2(0.5f, 0.5f), new Vector2(0f, -170f), new Vector2(0f, 46f));
        var layout = prompt.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 14f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        var fitter = prompt.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

        RectTransform key = UIKit.KeyCap(prompt, "E", 42f);
        var keySize = key.gameObject.AddComponent<LayoutElement>();
        keySize.preferredWidth = keySize.preferredHeight = 42f;
        promptKey = key.gameObject;

        promptText = UIKit.Label("Text", prompt, "", UIKit.Bold, 32, UIKit.Text);
        var shadow = promptText.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
        shadow.effectDistance = new Vector2(2f, -2f);

        // The hold bar hangs under the prompt, outside its row layout.
        RectTransform track = UIKit.Box("Hold", prompt, new Color(0f, 0f, 0f, 0.55f));
        track.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        track.anchorMin = track.anchorMax = new Vector2(0.5f, 0f);
        track.pivot = new Vector2(0.5f, 1f);
        track.anchoredPosition = new Vector2(0f, -12f);
        track.sizeDelta = new Vector2(320f, 8f);
        holdBar = track.gameObject;

        holdFill = UIKit.Box("Fill", track, UIKit.Good);
        holdFill.anchorMin = Vector2.zero;
        holdFill.anchorMax = new Vector2(0.001f, 1f);
        holdFill.offsetMin = holdFill.offsetMax = Vector2.zero;

        prompt.gameObject.SetActive(false);
    }

    private void BuildRescue()
    {
        // Its own canvas, above every other HUD (meters, GPS, torch), so nothing shows through.
        UIKit.EnsureEventSystem();
        var host = new GameObject("Rescue Screen");
        RectTransform root = UIKit.Canvas(host, 50);
        host.AddComponent<GraphicRaycaster>();
        rescueGroup = host.AddComponent<CanvasGroup>();
        rescueGroup.alpha = 0f;
        rescueGroup.interactable = false;
        rescueGroup.blocksRaycasts = false;

        RectTransform screen = UIKit.Box("Backdrop", root, new Color(0.02f, 0.02f, 0.02f, 0.94f), raycast: true);
        UIKit.Fill(screen);

        Text kicker = UIKit.Label("Kicker", screen, "TRANSMISSION CONFIRMED", UIKit.Bold, 26, UIKit.Accent, TextAnchor.MiddleCenter);
        UIKit.Place(kicker.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(1200f, 34f));

        Text title = UIKit.Label("Title", screen, "SIGNAL RECEIVED", UIKit.Bold, 150, UIKit.Text, TextAnchor.MiddleCenter);
        UIKit.Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 140f), new Vector2(1600f, 160f));

        RectTransform rule = UIKit.Box("Rule", screen, UIKit.Accent);
        UIKit.Place(rule, new Vector2(0.5f, 0.5f), new Vector2(0f, 48f), new Vector2(160f, 5f));

        Text subtitle = UIKit.Label("Subtitle", screen, "Sunil's signal has gone quiet. You made it off the island.",
            UIKit.Medium, 34, UIKit.TextDim, TextAnchor.MiddleCenter);
        UIKit.Place(subtitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(1600f, 44f));

        // Restart / Main Menu, as the official game flow asks. Shown once the fade has settled.
        RectTransform choices = UIKit.Empty("Choices", screen);
        UIKit.Fill(choices);
        rescueButtons = choices.gameObject;

        RectTransform list = UIKit.Empty("Buttons", choices);
        UIKit.Place(list, new Vector2(0.5f, 0.5f), new Vector2(0f, -170f), new Vector2(320f, 130f));
        var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 6f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        rescueFirstButton = MenuButton.Create(list, "Restart", RestartGame, 320f).gameObject;
        MenuButton.Create(list, "Main Menu", ReturnToMainMenu, 320f);

        RectTransform hints = UIKit.KeyHints(choices, ("ENTER", "SELECT"));
        UIKit.Place(hints, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(0f, 32f));

        rescueButtons.SetActive(false);
    }
}
