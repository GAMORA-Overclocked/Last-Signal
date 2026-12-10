using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Fades the screen to black, shows a line of text, moves the player to a safe spot and
/// fades back in. Used instead of a death screen: running out of breath, thirst or
/// being caught at night all end here, and the game carries on.
/// </summary>
public class Blackout : MonoBehaviour
{
    private const float FadeOut = 0.9f;
    private const float Hold = 2.4f;
    private const float FadeIn = 1.6f;

    private static Blackout instance;

    private CanvasGroup group;
    private Text line;

    public static bool IsRunning { get; private set; }

    /// <summary>Blacks out and wakes the player at the camp with <paramref name="message"/> on screen.</summary>
    public static void AtCamp(string message)
    {
        if (IsRunning)
            return;
        if (instance == null)
            instance = new GameObject("Blackout").AddComponent<Blackout>();
        instance.StartCoroutine(instance.Run(message, null, Vector3.zero));
    }

    /// <summary>Blacks out and wakes the player at <paramref name="spot"/>, facing <paramref name="look"/>.</summary>
    public static void At(string message, Vector3 spot, Vector3 look)
    {
        if (IsRunning)
            return;
        if (instance == null)
            instance = new GameObject("Blackout").AddComponent<Blackout>();
        instance.StartCoroutine(instance.Run(message, spot, look));
    }

    private void Awake()
    {
        RectTransform root = UIKit.Canvas(gameObject, 60);
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        UIKit.Fill(UIKit.Box("Black", root, Color.black));
        line = UIKit.Label("Line", root, "", UIKit.Medium, 34, UIKit.TextDim, TextAnchor.MiddleCenter);
        UIKit.Fill(line.rectTransform);
    }

    private IEnumerator Run(string message, Vector3? at, Vector3 look)
    {
        IsRunning = true;
        var player = FindFirstObjectByType<ThirdPersonController>();
        line.text = message;

        for (float t = 0f; t < FadeOut; t += Time.unscaledDeltaTime)
        {
            group.alpha = t / FadeOut;
            yield return null;
        }
        group.alpha = 1f;

        if (player != null)
        {
            player.enabled = false;
            float yaw;
            Vector3 spot;
            if (at.HasValue)
            {
                spot = Ground(at.Value);
                Vector3 toward = look - spot;
                yaw = Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg;
            }
            else
                spot = WakeSpot(player.transform.position, out yaw);
            player.Teleport(spot, yaw);
            var rig = FindFirstObjectByType<ThirdPersonCamera>();
            if (rig != null)
                rig.FaceBehindTarget();
        }

        yield return new WaitForSecondsRealtime(Hold);
        if (player != null)
            player.enabled = true;

        for (float t = 0f; t < FadeIn; t += Time.unscaledDeltaTime)
        {
            group.alpha = 1f - t / FadeIn;
            yield return null;
        }
        group.alpha = 0f;
        IsRunning = false;
    }

    private static Vector3 Ground(Vector3 spot)
    {
        if (Physics.Raycast(spot + Vector3.up * 30f, Vector3.down, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point + Vector3.up * 0.1f;
        return spot;
    }

    // A spot on the sand beside the camp, facing it.
    private static Vector3 WakeSpot(Vector3 fallback, out float yaw)
    {
        yaw = 0f;
        GameObject quest = GameObject.Find("RadioQuest");
        Transform camp = quest != null ? quest.transform.Find("Camp") : null;
        if (camp == null)
            return fallback;

        Vector3 spot = camp.position + new Vector3(3f, 0f, -3f);
        if (Physics.Raycast(spot + Vector3.up * 30f, Vector3.down, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore))
            spot = hit.point + Vector3.up * 0.1f;
        Vector3 look = camp.position - spot;
        yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
        return spot;
    }
}
