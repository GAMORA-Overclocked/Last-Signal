using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The GPS on Sunil's walkie-talkie: once the player carries it, a compass strip at the top
/// of the screen shows the headings and a marker for the current objective, with the
/// distance in metres. The marker slides to the edge, with an arrow, when the objective is
/// behind the player.
/// </summary>
public class GpsMarker : MonoBehaviour
{
    private const float StripWidth = 560f;
    private const float FieldOfView = 160f; // Degrees of heading shown across the strip.

    private static GpsMarker instance;

    private CanvasGroup group;
    private RectTransform strip;
    private RectTransform marker;
    private Text distance;
    private Text arrow;
    private readonly (string label, float heading)[] headings =
    {
        ("N", 0f), ("NE", 45f), ("E", 90f), ("SE", 135f), ("S", 180f), ("SW", 225f), ("W", 270f), ("NW", 315f),
    };
    private Text[] headingLabels;
    private Transform player;
    private Transform view;

    public static bool Active => instance != null;

    /// <summary>Switches the compass on. Called when the walkie-talkie is picked up.</summary>
    public static void Activate()
    {
        if (instance == null)
            instance = new GameObject("GPS Compass").AddComponent<GpsMarker>();
    }

    private void Awake()
    {
        RectTransform root = UIKit.Canvas(gameObject, 11);
        group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        strip = UIKit.Box("Strip", root, new Color(0.07f, 0.07f, 0.065f, 0.55f));
        UIKit.Place(strip, new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(StripWidth, 34f));
        var mask = strip.gameObject.AddComponent<RectMask2D>();
        mask.padding = Vector4.zero;

        RectTransform centre = UIKit.Box("Centre", strip, new Color(1f, 1f, 1f, 0.5f));
        UIKit.Place(centre, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(2f, 8f));

        headingLabels = new Text[headings.Length];
        for (int i = 0; i < headings.Length; i++)
        {
            bool cardinal = headings[i].label.Length == 1;
            headingLabels[i] = UIKit.Label(headings[i].label, strip, headings[i].label,
                cardinal ? UIKit.Bold : UIKit.Medium, cardinal ? 22 : 17, cardinal ? UIKit.Text : UIKit.TextDim, TextAnchor.MiddleCenter);
            UIKit.Place(headingLabels[i].rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 30f));
        }

        marker = UIKit.Box("Marker", strip, UIKit.Accent);
        UIKit.Place(marker, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 12f));
        marker.localRotation = Quaternion.Euler(0f, 0f, 45f);

        arrow = UIKit.Label("Arrow", strip, "", UIKit.Bold, 22, UIKit.Accent, TextAnchor.MiddleCenter);
        UIKit.Place(arrow.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));

        distance = UIKit.Label("Distance", root, "", UIKit.Bold, 20, UIKit.Accent, TextAnchor.MiddleCenter);
        UIKit.Place(distance.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(200f, 24f));
    }

    private void LateUpdate()
    {
        bool hidden = GameState.InTitle || ModalScreen.IsOpen || PauseMenu.IsPaused;
        group.alpha = Mathf.MoveTowards(group.alpha, hidden ? 0f : 1f, Time.unscaledDeltaTime * 4f);
        if (hidden)
            return;

        if (player == null)
        {
            var p = GameObject.FindWithTag("Player");
            player = p != null ? p.transform : null;
        }
        if (view == null)
        {
            var rig = FindFirstObjectByType<ThirdPersonCamera>();
            view = rig != null ? rig.transform : Camera.main != null ? Camera.main.transform : null;
        }
        if (player == null || view == null)
            return;

        float yaw = view.eulerAngles.y;
        float pixelsPerDegree = StripWidth / FieldOfView;
        for (int i = 0; i < headings.Length; i++)
        {
            float delta = Mathf.DeltaAngle(yaw, headings[i].heading);
            headingLabels[i].rectTransform.anchoredPosition = new Vector2(delta * pixelsPerDegree, 0f);
            headingLabels[i].enabled = Mathf.Abs(delta) < FieldOfView * 0.5f;
        }

        Transform target = Target();
        bool show = target != null;
        marker.gameObject.SetActive(show);
        distance.enabled = show;
        arrow.enabled = false;
        if (!show)
            return;

        Vector3 to = target.position - player.position;
        float bearing = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        float off = Mathf.DeltaAngle(yaw, bearing);
        float half = FieldOfView * 0.5f - 4f;
        float clamped = Mathf.Clamp(off, -half, half);
        marker.anchoredPosition = new Vector2(clamped * pixelsPerDegree, 0f);
        if (Mathf.Abs(off) > half)
        {
            arrow.enabled = true;
            arrow.text = off > 0f ? ">" : "<";
            arrow.rectTransform.anchoredPosition = new Vector2((clamped + (off > 0f ? -6f : 6f)) * pixelsPerDegree, 0f);
        }
        to.y = 0f;
        distance.text = $"{to.magnitude:0} m";
    }

    // Where the current objective is.
    private Transform Target()
    {
        QuestManager quest = QuestManager.Instance;
        if (quest == null)
            return null;

        switch (quest.Current)
        {
            case QuestManager.Stage.FindParts:
            {
                Transform best = null;
                float bestDistance = float.MaxValue;
                foreach (Interactable i in Interactable.All)
                {
                    bool wanted = (i is QuestItem item && item.ItemKind == QuestItem.Kind.RadioPart)
                                  || (i is PadlockCrate crate && crate.CanInteract);
                    if (!wanted)
                        continue;
                    float d = (i.transform.position - player.position).sqrMagnitude;
                    if (d < bestDistance)
                    {
                        bestDistance = d;
                        best = i.transform;
                    }
                }
                return best;
            }
            case QuestManager.Stage.FindFuel:
                foreach (Interactable i in Interactable.All)
                    if (i is QuestItem item && item.ItemKind == QuestItem.Kind.Fuel)
                        return i.transform;
                return null;
            case QuestManager.Stage.FuelGenerator:
            case QuestManager.Stage.StartGenerator:
                return Find<Generator>();
            case QuestManager.Stage.RaiseAerial:
                return Find<RadioMast>();
            case QuestManager.Stage.Rescued:
                return null;
            default:
                return Find<RadioStation>();
        }
    }

    private static Transform Find<T>() where T : Interactable
    {
        foreach (Interactable i in Interactable.All)
            if (i is T)
                return i.transform;
        return null;
    }
}
