using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Esc (or Start on a pad) freezes the game and opens Resume / Restart / Quit to Title.
/// Player input is switched off while paused so the camera and E don't react behind the menu.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    [SerializeField, Min(0.05f)] private float fadeTime = 0.15f;

    private Behaviour[] gameplay;
    private bool[] wasEnabled;
    private CanvasGroup group;
    private Text objectiveText;
    private GameObject firstButton;
    private GameObject column;
    private GameObject settingsButton;
    private GameObject hintRow;
    private float shown;

    public static bool IsPaused { get; private set; }

    private void Awake()
    {
        UIKit.EnsureEventSystem();
        BuildCanvas();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
    }

    private void OnDestroy()
    {
        // Never leave the next scene frozen.
        if (IsPaused)
            Time.timeScale = 1f;
        IsPaused = false;
    }

    private void Update()
    {
        // Esc inside the settings screen only closes that screen.
        if (PausePressed() && CanPause() && !SettingsMenu.HandlesEscape && !ModalScreen.EscapeTaken)
            SetPaused(!IsPaused);

        shown = Mathf.MoveTowards(shown, IsPaused ? 1f : 0f, Time.unscaledDeltaTime / fadeTime);
        group.alpha = shown;
    }

    private static bool PausePressed()
    {
        return (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
               || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
    }

    private static bool CanPause()
    {
        if (GameState.InTitle)
            return false;
        QuestManager quest = QuestManager.Instance;
        return quest == null || quest.Current != QuestManager.Stage.Rescued;
    }

    public void SetPaused(bool paused)
    {
        if (paused == IsPaused)
            return;
        IsPaused = paused;
        Time.timeScale = paused ? 0f : 1f;

        if (paused)
        {
            // Remember what was running, so resuming restores exactly that.
            gameplay = new Behaviour[]
            {
                FindAnyObjectByType<ThirdPersonCamera>(),
                FindAnyObjectByType<ThirdPersonController>(),
                FindAnyObjectByType<PlayerInteractor>(),
            };
            wasEnabled = new bool[gameplay.Length];
            for (int i = 0; i < gameplay.Length; i++)
            {
                if (gameplay[i] == null)
                    continue;
                wasEnabled[i] = gameplay[i].enabled;
                gameplay[i].enabled = false;
            }

            QuestManager quest = QuestManager.Instance;
            objectiveText.text = quest != null ? quest.ObjectiveTitle.ToUpperInvariant() : "";
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            EventSystem.current?.SetSelectedGameObject(firstButton);
        }
        else
        {
            EventSystem.current?.SetSelectedGameObject(null);
            if (gameplay != null)
            {
                for (int i = 0; i < gameplay.Length; i++)
                    if (gameplay[i] != null)
                        gameplay[i].enabled = wasEnabled[i];
            }
        }

        group.interactable = paused;
        group.blocksRaycasts = paused;
    }

    // ---------- Actions ----------

    private void Resume() => SetPaused(false);

    private void OpenSettings() =>
        SettingsMenu.Open(() => EventSystem.current?.SetSelectedGameObject(settingsButton), column, hintRow);

    private static void Restart()
    {
        GameState.SkipTitle = true;
        Reload();
    }

    private static void QuitToTitle() => Reload();

    private static void Reload()
    {
        Time.timeScale = 1f;
        IsPaused = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // ---------- Building the screen ----------

    private void BuildCanvas()
    {
        RectTransform root = UIKit.Canvas(gameObject, 30);
        gameObject.AddComponent<GraphicRaycaster>();
        group = gameObject.AddComponent<CanvasGroup>();

        // Dim the whole game, heavier on the left behind the menu.
        RectTransform dim = UIKit.Box("Dim", root, new Color(0f, 0f, 0f, 0.45f), raycast: true);
        UIKit.Fill(dim);
        RectTransform shade = UIKit.Box("Shade", root, new Color(1f, 1f, 1f, 0.9f));
        shade.anchorMin = Vector2.zero;
        shade.anchorMax = new Vector2(0f, 1f);
        shade.pivot = new Vector2(0f, 0.5f);
        shade.sizeDelta = new Vector2(1100f, 0f);
        shade.GetComponent<Image>().sprite = UIKit.FadeSprite(true);

        RectTransform column = UIKit.Empty("Column", root);
        this.column = column.gameObject;
        UIKit.Place(column, new Vector2(0f, 0.5f), new Vector2(130f, 30f), new Vector2(800f, 560f));

        RectTransform mark = UIKit.Box("Mark", column, UIKit.Accent);
        UIKit.Place(mark, new Vector2(0f, 1f), new Vector2(0f, -9f), new Vector2(12f, 12f));
        Text kicker = UIKit.Label("Kicker", column, "GAME PAUSED", UIKit.Bold, 26, UIKit.Accent);
        UIKit.Row(kicker.rectTransform, 24f, 0f, 0f, 30f);

        Text title = UIKit.Label("Title", column, "PAUSED", UIKit.Bold, 120, UIKit.Text);
        UIKit.Row(title.rectTransform, -4f, 30f, 0f, 120f);

        Text label = UIKit.Label("Objective Label", column, "CURRENT OBJECTIVE", UIKit.SemiBold, 22, UIKit.TextFaint);
        UIKit.Row(label.rectTransform, 0f, 160f, 0f, 26f);
        objectiveText = UIKit.Label("Objective", column, "", UIKit.Bold, 30, UIKit.TextDim);
        UIKit.Row(objectiveText.rectTransform, 0f, 186f, 0f, 36f);

        RectTransform rule = UIKit.Box("Rule", column, new Color(1f, 1f, 1f, 0.15f));
        UIKit.Row(rule, 0f, 238f, 380f, 2f);

        RectTransform list = UIKit.Empty("Buttons", column);
        UIKit.Row(list, 0f, 262f, 0f, 260f);
        var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 4f;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        firstButton = MenuButton.Create(list, "Resume", Resume).gameObject;
        settingsButton = MenuButton.Create(list, "Settings", OpenSettings).gameObject;
        MenuButton.Create(list, "Restart", Restart);
        MenuButton.Create(list, "Quit to Title", QuitToTitle);

        RectTransform hints = UIKit.KeyHints(root, ("ESC", "RESUME"));
        hintRow = hints.gameObject;
        UIKit.Place(hints, new Vector2(0f, 0f), new Vector2(130f, 64f), new Vector2(0f, 32f));
    }
}
