using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Base for full-screen moments that take over from play: story cards, Sunil's notes and the
/// puzzles. While one is open the player can't move or look, the HUD steps aside and Esc
/// belongs to the screen rather than the pause menu.
/// </summary>
public abstract class ModalScreen : MonoBehaviour
{
    private static ModalScreen open;
    private static int closedFrame = -1;

    private Behaviour[] gameplay;
    private bool[] wasEnabled;
    private CanvasGroup group;
    private float shown;
    private bool closing;

    /// <summary>True while any modal screen is up.</summary>
    public static bool IsOpen => open != null;

    /// <summary>True while open and on the frame one closed, so Esc doesn't also open the pause menu.</summary>
    public static bool EscapeTaken => IsOpen || closedFrame == Time.frameCount;

    protected RectTransform Root { get; private set; }

    /// <summary>Seconds since this screen opened.</summary>
    protected float Age { get; private set; }

    /// <summary>Finds or creates the one instance of a screen type.</summary>
    protected static T Get<T>() where T : ModalScreen
    {
        T screen = FindAnyObjectByType<T>(FindObjectsInactive.Include);
        if (screen == null)
        {
            var go = new GameObject(typeof(T).Name);
            screen = go.AddComponent<T>();
        }
        return screen;
    }

    private void Awake()
    {
        Root = UIKit.Canvas(gameObject, 35);
        gameObject.AddComponent<GraphicRaycaster>();
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        Build(Root);
        gameObject.SetActive(false);
    }

    /// <summary>Builds the screen's UI once, under <paramref name="root"/>.</summary>
    protected abstract void Build(RectTransform root);

    /// <summary>Runs each frame while open.</summary>
    protected abstract void Tick();

    protected void Open()
    {
        if (open != null && open != this)
            open.CloseNow();

        open = this;
        closing = false;
        Age = 0f;
        gameObject.SetActive(true);
        FreezeGameplay(true);
    }

    /// <summary>Fades out, then calls <see cref="OnClosed"/>.</summary>
    protected void Close()
    {
        if (closing)
            return;
        closing = true;
        closedFrame = Time.frameCount;
    }

    protected virtual void OnClosed() { }

    private void CloseNow()
    {
        closing = false;
        shown = 0f;
        group.alpha = 0f;
        FreezeGameplay(false);
        if (open == this)
            open = null;
        closedFrame = Time.frameCount;
        gameObject.SetActive(false);
        OnClosed();
    }

    private void Update()
    {
        Age += Time.unscaledDeltaTime;
        shown = Mathf.MoveTowards(shown, closing ? 0f : 1f, Time.unscaledDeltaTime / 0.25f);
        group.alpha = shown;

        if (closing)
        {
            if (shown <= 0f)
                CloseNow();
            return;
        }

        // A short grace period so the key that opened the screen doesn't also act inside it.
        if (Age > 0.15f && !PauseMenu.IsPaused)
            Tick();
    }

    private void OnDestroy()
    {
        if (open == this)
        {
            open = null;
            FreezeGameplay(false);
        }
    }

    private void FreezeGameplay(bool freeze)
    {
        if (freeze)
        {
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
            // The camera unlocks the cursor when switched off; keep it hidden for key-driven screens.
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else if (gameplay != null)
        {
            for (int i = 0; i < gameplay.Length; i++)
                if (gameplay[i] != null)
                    gameplay[i].enabled = wasEnabled[i];
            gameplay = null;
        }
    }

    // ---------- Input helpers (keyboard and pad) ----------

    protected static bool Confirm() =>
        (Keyboard.current != null && (Keyboard.current.eKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame
                                      || Keyboard.current.spaceKey.wasPressedThisFrame))
        || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);

    protected static bool Back() =>
        (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);

    protected static bool Pressed(Key a, Key b, Key c) =>
        Keyboard.current != null && (Keyboard.current[a].wasPressedThisFrame || Keyboard.current[b].wasPressedThisFrame
                                     || (c != Key.None && Keyboard.current[c].wasPressedThisFrame));

    protected static bool Left() => Pressed(Key.A, Key.LeftArrow, Key.None) || (Gamepad.current?.dpad.left.wasPressedThisFrame ?? false);
    protected static bool Right() => Pressed(Key.D, Key.RightArrow, Key.None) || (Gamepad.current?.dpad.right.wasPressedThisFrame ?? false);
    protected static bool Up() => Pressed(Key.W, Key.UpArrow, Key.None) || (Gamepad.current?.dpad.up.wasPressedThisFrame ?? false);
    protected static bool Down() => Pressed(Key.S, Key.DownArrow, Key.None) || (Gamepad.current?.dpad.down.wasPressedThisFrame ?? false);

    /// <summary>-1..1 while left/right is held, for continuous controls like the tuning dial.</summary>
    protected static float HorizontalHeld()
    {
        float v = 0f;
        if (Keyboard.current != null)
        {
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) v -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) v += 1f;
        }
        if (Gamepad.current != null)
            v += Gamepad.current.leftStick.x.ReadValue() + (Gamepad.current.dpad.right.isPressed ? 1f : 0f)
                 - (Gamepad.current.dpad.left.isPressed ? 1f : 0f);
        return Mathf.Clamp(v, -1f, 1f);
    }

    protected static bool FineHeld() =>
        (Keyboard.current != null && Keyboard.current.shiftKey.isPressed)
        || (Gamepad.current != null && Gamepad.current.leftShoulder.isPressed);
}
