using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// A small plate in the bottom-left corner while you crouch. At night it adds that you are
/// quiet: crouched, the Listener hears you less and keeps further off.
/// </summary>
public class CrouchIndicator : MonoBehaviour
{
    private ThirdPersonController player;
    private CanvasGroup group;
    private Text note;
    private RectTransform plate;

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
        if (FindFirstObjectByType<ThirdPersonController>() != null && FindFirstObjectByType<CrouchIndicator>() == null)
            new GameObject("Crouch Indicator").AddComponent<CrouchIndicator>();
    }

    private void Awake()
    {
        player = FindFirstObjectByType<ThirdPersonController>();
        RectTransform root = UIKit.Canvas(gameObject, 11);
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        plate = UIKit.Box("Plate", root, UIKit.Slab);
        UIKit.Place(plate, new Vector2(0f, 0f), new Vector2(44f, 48f), new Vector2(250f, 46f));
        RectTransform mark = UIKit.Box("Mark", plate, UIKit.Accent);
        mark.anchorMin = Vector2.zero;
        mark.anchorMax = new Vector2(0f, 1f);
        mark.pivot = new Vector2(0f, 0.5f);
        mark.sizeDelta = new Vector2(5f, 0f);
        RectTransform key = UIKit.KeyCap(plate, "C", 26f);
        UIKit.Place(key, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(26f, 26f));
        Text label = UIKit.Label("Label", plate, "CROUCHING", UIKit.Bold, 24, UIKit.Text);
        UIKit.Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(58f, 0f), new Vector2(160f, 30f));
        note = UIKit.Label("Quiet", plate, "· QUIET", UIKit.Bold, 20, UIKit.Accent);
        UIKit.Place(note.rectTransform, new Vector2(0f, 0.5f), new Vector2(176f, 0f), new Vector2(80f, 30f));
    }

    private void Update()
    {
        bool show = player != null && player.IsCrouching && !player.IsSwimming
                    && !GameState.InTitle && !PauseMenu.IsPaused && !ModalScreen.IsOpen;
        group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, Time.unscaledDeltaTime * 6f);
        bool night = TimeOfDay.Instance != null && TimeOfDay.Instance.Position >= 2.45f;
        note.gameObject.SetActive(night);
        plate.sizeDelta = new Vector2(night ? 270f : 200f, 46f);
    }
}
