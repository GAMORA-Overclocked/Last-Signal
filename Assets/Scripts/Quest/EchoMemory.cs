using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// An echo of Sunil: the island replaying him, faint and flickering, at a place he used to
/// be. Walk close at the right moment and it plays once, murmuring through the radio static
/// with subtitles, then fades for good. Each one hints at a puzzle:
/// <list type="bullet">
/// <item>Palms: at the camp, he counts the palms leaning over it (the padlock's middle number).</item>
/// <item>Generator: he pulls the cord, smooth and unhurried, three times (the generator's rhythm).</item>
/// <item>Radio: he tunes the set, calling on channel sixteen (the frequency).</item>
/// </list>
/// Lives on a copy of the character model, with a humanoid Animator that has IK on.
/// </summary>
[RequireComponent(typeof(Animator))]
public class EchoMemory : MonoBehaviour
{
    public enum Kind { Palms, Generator, Radio }

    [SerializeField] private Kind kind;
    [Tooltip("What he works at: the generator or the radio.")]
    [SerializeField] private Transform target;
    [Tooltip("For the palm count: the palms he points at, one by one.")]
    [SerializeField] private Transform[] palms = new Transform[0];
    [Tooltip("Only after this note has been read (the palms echo waits for the camp note).")]
    [SerializeField] private JournalPage afterReading;
    [SerializeField, Min(2f)] private float triggerRange = 8f;

    private enum State { Waiting, Playing, Done }

    private State state = State.Waiting;
    private Animator animator;
    private readonly List<Material> skins = new List<Material>();
    private Transform player;
    private float fade;

    // What the IK reaches for this frame.
    private Vector3 hand;
    private float handWeight;
    private Vector3 look;
    private float lookWeight;

    private static readonly int FadeId = Shader.PropertyToID("_Fade");

    private void Awake()
    {
        animator = GetComponent<Animator>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            Material[] mats = r.materials; // Our own copies, to fade.
            skins.AddRange(mats);
        }
        SetFade(0f);
        SetVisible(false);
    }

    private void OnDestroy()
    {
        foreach (Material m in skins)
            Destroy(m);
    }

    private void Update()
    {
        if (state != State.Waiting)
            return;
        if (player == null)
        {
            var p = FindFirstObjectByType<ThirdPersonController>();
            player = p != null ? p.transform : null;
            if (player == null)
                return;
        }
        if (Ready() && Vector3.Distance(player.position, transform.position) < triggerRange)
            StartCoroutine(Play());
    }

    // The right moment for each echo: when its puzzle is the one in front of you.
    private bool Ready()
    {
        if (GameState.InTitle || PauseMenu.IsPaused || ModalScreen.IsOpen || Blackout.IsRunning)
            return false;
        QuestManager quest = QuestManager.Instance;
        if (quest == null)
            return false;
        switch (kind)
        {
            case Kind.Palms:
                return quest.Current == QuestManager.Stage.FindParts && (afterReading == null || afterReading.IsRead);
            case Kind.Generator:
                return quest.Current == QuestManager.Stage.FuelGenerator || quest.Current == QuestManager.Stage.StartGenerator;
            default:
                return quest.Current == QuestManager.Stage.TuneRadio;
        }
    }

    // ---------- The performances ----------

    private IEnumerator Play()
    {
        state = State.Playing;
        SetVisible(true);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.2f)
        {
            SetFade(t);
            Murmur(0.25f);
            yield return null;
        }
        SetFade(1f);

        switch (kind)
        {
            case Kind.Palms: yield return CountPalms(); break;
            case Kind.Generator: yield return PullCord(); break;
            default: yield return TuneRadio(); break;
        }

        Subtitles.Hide();
        handWeight = 0f;
        for (float t = 1f; t > 0f; t -= Time.deltaTime / 1.8f)
        {
            SetFade(t);
            Murmur(0f);
            yield return null;
        }
        state = State.Done;
        gameObject.SetActive(false);
    }

    private static readonly string[] Numbers = { "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten" };

    private IEnumerator CountPalms()
    {
        yield return Say("Every morning I count them. So I know the island is still here.", 3f);
        for (int i = 0; i < palms.Length; i++)
        {
            Transform palm = palms[i];
            if (palm == null)
                continue;
            Vector3 crown = palm.position + Vector3.up * 7f;
            yield return TurnTo(crown, 0.6f);
            Subtitles.Show(i < Numbers.Length ? Numbers[i] + "..." : (i + 1) + "...");
            for (float t = 0f; t < 1.3f; t += Time.deltaTime)
            {
                Point(crown, Mathf.Clamp01(t / 0.4f));
                Murmur(0.8f);
                yield return null;
            }
        }
        handWeight = 0f;
        string count = palms.Length <= Numbers.Length ? Numbers[palms.Length - 1] : palms.Length.ToString();
        yield return Say($"{count} palms, leaning over the camp. Always {count.ToLowerInvariant()}.", 3.2f);
    }

    private IEnumerator PullCord()
    {
        Vector3 handle = target.position + Vector3.up * 0.55f;
        yield return TurnTo(handle, 0.6f);
        yield return Say("Easy, old girl. Watch the needle...", 2.6f);
        for (int pull = 0; pull < 3; pull++)
        {
            // Hand on the handle, wait for the green...
            Subtitles.Show(pull == 0 ? "...wait for the green..." : pull == 1 ? "...and again. Smooth..." : "...one more.");
            for (float t = 0f; t < 1.4f; t += Time.deltaTime)
            {
                Reach(handle, Mathf.Clamp01(t / 0.5f));
                Murmur(0.7f);
                yield return null;
            }
            // ...then one long, smooth pull up and back.
            Vector3 back = transform.position + Vector3.up * 1.25f - transform.forward * 0.15f + transform.right * 0.35f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.55f)
            {
                Reach(Vector3.Lerp(handle, back, Mathf.SmoothStep(0f, 1f, t)), 1f);
                Murmur(0.9f);
                yield return null;
            }
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                Reach(back, 1f);
                yield return null;
            }
        }
        handWeight = 0f;
        yield return Say("Three good pulls, never a yank, and she starts.", 3f);
    }

    private IEnumerator TuneRadio()
    {
        Vector3 dial = target.position + Vector3.up * 0.15f;
        yield return TurnTo(dial, 0.6f);
        string[] lines =
        {
            "Coastguard, coastguard... this is Sunil Perera.",
            "Channel sixteen. One five six point eight.",
            "Sixteen... I'm on sixteen. Is anyone listening?",
        };
        foreach (string line in lines)
        {
            Subtitles.Show(line);
            for (float t = 0f; t < 3f; t += Time.deltaTime)
            {
                // Fingers on the dial, turning it a hair at a time.
                Vector3 jiggle = transform.right * Mathf.Sin(t * 5f) * 0.015f;
                Reach(dial + jiggle, Mathf.Clamp01(t / 0.5f));
                LookAt(dial, 1f);
                Murmur(1f);
                yield return null;
            }
        }
        // He turns, as if he heard someone behind him.
        handWeight = 0f;
        Subtitles.Show("...is someone there?");
        Vector3 you = player != null ? player.position + Vector3.up * 1.6f : transform.position + transform.forward;
        for (float t = 0f; t < 2.6f; t += Time.deltaTime)
        {
            LookAt(you, Mathf.Clamp01(t / 0.6f));
            Murmur(0.6f);
            yield return null;
        }
    }

    // ---------- Helpers ----------

    private IEnumerator Say(string line, float seconds)
    {
        Subtitles.Show(line);
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            Murmur(0.9f);
            yield return null;
        }
    }

    private IEnumerator TurnTo(Vector3 point, float seconds)
    {
        Vector3 flat = point - transform.position;
        flat.y = 0f;
        if (flat.sqrMagnitude < 0.01f)
            yield break;
        Quaternion from = transform.rotation, to = Quaternion.LookRotation(flat);
        for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
        {
            transform.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t));
            LookAt(point, t);
            Murmur(0.5f);
            yield return null;
        }
        transform.rotation = to;
    }

    private void Point(Vector3 at, float weight)
    {
        Transform shoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        Vector3 from = shoulder != null ? shoulder.position : transform.position + Vector3.up * 1.45f;
        Reach(from + (at - from).normalized * 0.65f, weight);
        LookAt(at, weight);
    }

    private void Reach(Vector3 at, float weight)
    {
        hand = at;
        handWeight = weight;
        if (lookWeight < weight)
            LookAt(at, weight * 0.8f);
    }

    private void LookAt(Vector3 at, float weight)
    {
        look = at;
        lookWeight = weight;
    }

    // His voice comes through the static, louder the closer you stand.
    private void Murmur(float voice)
    {
        if (player == null)
            return;
        // The island hushes to let him be heard, and his voice carries further than the hiss.
        float distance = Vector3.Distance(player.position, transform.position);
        float near = 1f - Mathf.Clamp01(distance / 22f);
        float carry = Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(distance / 30f));
        AmbientAudio.Duck(fade * carry);
        SignalAudio.Instance.Set(0.12f * near * fade, voice * carry * fade);
    }

    private void OnAnimatorIK(int layer)
    {
        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, handWeight);
        animator.SetIKPosition(AvatarIKGoal.RightHand, hand);
        animator.SetLookAtWeight(lookWeight, 0.25f, 0.8f, 1f, 0.6f);
        animator.SetLookAtPosition(look);
    }

    private void SetFade(float value)
    {
        fade = value;
        foreach (Material m in skins)
            m.SetFloat(FadeId, value);
    }

    private void SetVisible(bool visible)
    {
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            r.enabled = visible;
    }

    // ---------- Subtitles ----------

    /// <summary>One line of Sunil's words at the bottom of the screen, shared by all the echoes.</summary>
    private static class Subtitles
    {
        private static Text line;
        private static CanvasGroup group;

        public static void Show(string text)
        {
            Ensure();
            line.text = "“" + text + "”";
            group.alpha = 1f;
        }

        public static void Hide()
        {
            if (group != null)
                group.alpha = 0f;
        }

        private static void Ensure()
        {
            if (line != null)
                return;
            var go = new GameObject("Echo Subtitles");
            RectTransform root = UIKit.Canvas(go, 20);
            group = go.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            RectTransform block = UIKit.Empty("Line", root);
            UIKit.Place(block, new Vector2(0.5f, 0f), new Vector2(0f, 230f), new Vector2(1100f, 60f));
            line = UIKit.Label("Text", block, "", UIKit.Medium, 30, new Color(0.7f, 0.9f, 1f), TextAnchor.MiddleCenter);
            UIKit.Fill(line.rectTransform);
            var shadow = line.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }
    }
}
