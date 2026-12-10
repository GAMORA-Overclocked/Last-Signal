using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Keeps the player near the island. Past the edge of the island terrain a current
/// pushes back harder and harder, a banner says plainly that this is the edge of the
/// world, and at the hard limit the player can go no further. Sits on the Player.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class WorldBorder : MonoBehaviour
{
    [Tooltip("How far past the edge of the island terrain the hard limit sits, in metres.")]
    [SerializeField] private float outset = 18f;
    [Tooltip("Width of the zone before the hard limit where the current pushes back, in metres.")]
    [SerializeField, Min(1f)] private float softZone = 26f;
    [Tooltip("Push at the hard limit, in m/s. More than the sprint-swim speed, so nobody gets through.")]
    [SerializeField, Min(0f)] private float maxPush = 5f;

    private const string Title = "WORLD BORDER";
    private const string Message = "The current is too strong to swim any further. Turn back to the island.";

    private CharacterController controller;
    private Vector2 min, max; // The hard limit, in world X/Z.
    private bool ready;

    private CanvasGroup banner;
    private float bannerAlpha;

    /// <summary>0 well inside the border, rising to 1 at the hard limit.</summary>
    public float Pressure { get; private set; }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    private void Start()
    {
        Terrain terrain = Terrain.activeTerrain;
        if (terrain == null)
            return;
        Vector3 o = terrain.transform.position;
        Vector3 size = terrain.terrainData.size;
        min = new Vector2(o.x - outset, o.z - outset);
        max = new Vector2(o.x + size.x + outset, o.z + size.z + outset);
        ready = true;
    }

    private void LateUpdate()
    {
        if (!ready)
            return;

        Vector3 p = transform.position;
        // How deep into the soft zone the player is on each side, in metres.
        float left = (min.x + softZone) - p.x;
        float right = p.x - (max.x - softZone);
        float back = (min.y + softZone) - p.z;
        float front = p.z - (max.y - softZone);

        Vector2 inward = new Vector2(Mathf.Max(0f, left) - Mathf.Max(0f, right), Mathf.Max(0f, back) - Mathf.Max(0f, front));
        float depth = Mathf.Max(Mathf.Max(left, right), Mathf.Max(back, front));
        Pressure = Mathf.Clamp01(depth / softZone);

        if (depth > 0f && Time.deltaTime > 0f)
        {
            // The current: gentle at first, then stronger than any swimmer.
            Vector2 push = inward.normalized * maxPush * Pressure * Pressure * Time.deltaTime;
            Vector3 move = new Vector3(push.x, 0f, push.y);

            // The hard limit: whatever got past it goes straight back.
            Vector3 after = p + move;
            after.x = Mathf.Clamp(after.x, min.x, max.x);
            after.z = Mathf.Clamp(after.z, min.y, max.y);
            move = new Vector3(after.x - p.x, 0f, after.z - p.z);

            if (move.sqrMagnitude > 0f && controller.enabled)
                controller.Move(move);
        }

        UpdateBanner();
    }

    // ---------- Banner ----------

    private void UpdateBanner()
    {
        float target = Pressure > 0.12f && !GameState.InTitle ? 1f : 0f;
        bannerAlpha = Mathf.MoveTowards(bannerAlpha, target, Time.unscaledDeltaTime * (target > 0f ? 3f : 1.5f));
        if (bannerAlpha <= 0f && banner == null)
            return;

        EnsureBanner();
        banner.alpha = bannerAlpha;
    }

    private void EnsureBanner()
    {
        if (banner != null)
            return;

        var go = new GameObject("World Border Banner");
        RectTransform root = UIKit.Canvas(go, 25);
        banner = go.AddComponent<CanvasGroup>();
        banner.blocksRaycasts = false;
        banner.interactable = false;
        banner.alpha = 0f;

        RectTransform box = UIKit.Box("Box", root, UIKit.Slab);
        UIKit.Place(box, new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(820f, 116f));
        RectTransform stripe = UIKit.Box("Stripe", box, UIKit.Accent);
        stripe.anchorMin = new Vector2(0f, 0f);
        stripe.anchorMax = new Vector2(0f, 1f);
        stripe.pivot = new Vector2(0f, 0.5f);
        stripe.anchoredPosition = Vector2.zero;
        stripe.sizeDelta = new Vector2(8f, 0f);

        Text title = UIKit.Label("Title", box, Title, UIKit.Bold, 40, UIKit.Accent, TextAnchor.UpperCenter);
        UIKit.Row(title.rectTransform, 24f, 14f, 24f, 46f);
        Text body = UIKit.Label("Message", box, Message, UIKit.Medium, 27, UIKit.Text, TextAnchor.UpperCenter);
        UIKit.Row(body.rectTransform, 24f, 62f, 24f, 36f);
    }

    private void OnDestroy()
    {
        if (banner != null)
            Destroy(banner.gameObject);
    }
}
