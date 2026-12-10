using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The Listener. Once you set out for the fuel and night has fallen, something tall and dark
/// stands at the edge of the trees, always at the corner of your eye, and is gone when you
/// turn to look. The radio hisses while it is near.
///
/// In the light of the camp fire or the lantern you are safe: it only watches, from beyond
/// the light. Out in the dark it comes a little closer each time it shows itself, and if it
/// gets close enough the static floods in and you wake by the camp. A torch beam drives it
/// back. No combat, no death: only the dark, and something listening in it.
/// </summary>
public class Listener : MonoBehaviour
{
    private const float NightFrom = 2.45f;       // Time of day (3 is full night).
    private const float MenaceTime = 75f;        // Seconds alone in the dark before it reaches you.
    private const float TorchMenaceTime = 160f;  // ...or with the torch on.
    private const float CalmTime = 12f;          // Seconds in the light to shake it off completely.
    private const float Height = 2.6f;

    private enum State { Hidden, Showing, Leaving, Catching }

    private State state = State.Hidden;
    private float timer = 6f;
    private float shownFor;
    private float stay;
    private float menace;
    private float fade;
    private float glitch;

    private ThirdPersonController player;
    private Transform view;
    private QuestManager quest;
    private Transform figure;
    private Transform eyes;
    private Material skin;
    private float bakeAfter;
    private bool warned;

    private CanvasGroup tearGroup;
    private RawImage tearImage;
    private Texture2D tearTexture;
    private Color32[] tearPixels;
    private float tear;
    private uint rng = 0x9e3779b9u;

    /// <summary>How close the dark is to taking you (0..1): read by the mist, heartbeat and vignette.</summary>
    public static float Threat { get; private set; }

    private static readonly int FadeId = Shader.PropertyToID("_Fade");
    private static readonly int GlitchId = Shader.PropertyToID("_Glitch");

    // ---------- Installing ----------

    private static bool installed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        installed = false;
        Threat = 0f;
    }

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
        if (FindFirstObjectByType<ThirdPersonController>() != null && FindFirstObjectByType<Listener>() == null)
            new GameObject("Listener").AddComponent<Listener>();
    }

    // ---------- Setup ----------

    private void Awake()
    {
        player = FindFirstObjectByType<ThirdPersonController>();
        bakeAfter = Time.time + 1.5f;
        BuildTear();
    }

    private void OnDestroy()
    {
        Threat = 0f;
        if (tearGroup != null)
            Destroy(tearGroup.gameObject);
        if (tearTexture != null)
            Destroy(tearTexture);
        if (skin != null)
            Destroy(skin);
    }

    // The figure is the castaway's own shape, stretched tall and thin: baked from the player's
    // mesh once they are standing still, so it is in a resting pose.
    private void TryBake()
    {
        if (figure != null || Time.time < bakeAfter || player == null || player.PlanarSpeed > 0.05f)
            return;
        Mesh body = BakeBody(player.transform);
        figure = BuildFigure(body, out skin).transform;
        figure.gameObject.SetActive(false);
    }

    /// <summary>The player's meshes, frozen in their current pose, in the player's own space.</summary>
    public static Mesh BakeBody(Transform root)
    {
        var parts = new List<CombineInstance>();
        foreach (SkinnedMeshRenderer smr in root.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!smr.enabled || smr.sharedMesh == null)
                continue;
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            Matrix4x4 m = root.worldToLocalMatrix * Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            for (int s = 0; s < baked.subMeshCount; s++)
                parts.Add(new CombineInstance { mesh = baked, subMeshIndex = s, transform = m });
        }
        var mesh = new Mesh { name = "Listener", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        if (parts.Count > 0)
            mesh.CombineMeshes(parts.ToArray(), true, true);
        else
        {
            // No character to copy: a plain tall capsule will do.
            var capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Mesh c = capsule.GetComponent<MeshFilter>().sharedMesh;
            mesh.CombineMeshes(new[] { new CombineInstance { mesh = c, transform = Matrix4x4.Translate(Vector3.up) } }, true, true);
            Discard(capsule);
        }
        foreach (CombineInstance part in parts)
            if (part.mesh != null)
                Discard(part.mesh);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void Discard(Object thing)
    {
        if (Application.isPlaying)
            Destroy(thing);
        else
            DestroyImmediate(thing);
    }

    /// <summary>Builds the tall, thin, dark figure from a body mesh, eyes and all.</summary>
    public static GameObject BuildFigure(Mesh body, out Material material)
    {
        var go = new GameObject("The Listener");
        var shape = new GameObject("Shape");
        shape.transform.SetParent(go.transform, false);
        float tall = Height / Mathf.Max(0.5f, body.bounds.max.y);
        shape.transform.localScale = new Vector3(tall * 0.75f, tall, tall * 0.75f);
        shape.AddComponent<MeshFilter>().sharedMesh = body;
        var renderer = shape.AddComponent<MeshRenderer>();
        material = new Material(Shader.Find("LastSignal/Silhouette"));
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        // Two pale points where the eyes should be.
        Bounds b = body.bounds;
        float eyeY = b.max.y * tall * 0.935f;
        float eyeZ = (b.center.z + b.extents.z * 0.55f) * tall * 0.75f + 0.06f;
        var eyes = new GameObject("Eyes");
        eyes.transform.SetParent(go.transform, false);
        eyes.transform.localPosition = new Vector3(0f, eyeY, eyeZ);
        eyes.AddComponent<MeshFilter>().sharedMesh = EyeMesh();
        var eyeRenderer = eyes.AddComponent<MeshRenderer>();
        eyeRenderer.sharedMaterial = new Material(Shader.Find("LastSignal/Glow"));
        eyeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    private static Mesh EyeMesh()
    {
        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var colours = new List<Color>();
        var triangles = new List<int>();
        const float size = 0.05f, y = 0f, z = 0f;
        foreach (float x in new[] { -0.045f, 0.045f })
        {
            int i = vertices.Count;
            vertices.Add(new Vector3(x - size, y - size, z));
            vertices.Add(new Vector3(x + size, y - size, z));
            vertices.Add(new Vector3(x - size, y + size, z));
            vertices.Add(new Vector3(x + size, y + size, z));
            uvs.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
            for (int k = 0; k < 4; k++)
                colours.Add(new Color(1f, 0.92f, 0.75f, 1f));
            triangles.AddRange(new[] { i, i + 2, i + 1, i + 1, i + 2, i + 3 });
        }
        var mesh = new Mesh { name = "Listener Eyes" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colours);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private void BuildTear()
    {
        var go = new GameObject("Static Tear");
        RectTransform root = UIKit.Canvas(go, 55);
        tearGroup = go.AddComponent<CanvasGroup>();
        tearGroup.alpha = 0f;
        tearGroup.blocksRaycasts = false;
        tearGroup.interactable = false;
        tearTexture = new Texture2D(192, 108, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        tearPixels = new Color32[192 * 108];
        var imageObject = new GameObject("Noise", typeof(RectTransform));
        imageObject.transform.SetParent(root, false);
        tearImage = imageObject.AddComponent<RawImage>();
        tearImage.texture = tearTexture;
        tearImage.raycastTarget = false;
        UIKit.Fill(tearImage.rectTransform);
    }

    // ---------- Every frame ----------

    private void Update()
    {
        if (player == null)
            return;
        if (quest == null)
            quest = QuestManager.Instance;
        if (view == null && Camera.main != null)
            view = Camera.main.transform;
        TryBake();

        bool night = quest != null
            && quest.Current >= QuestManager.Stage.FindFuel && quest.Current < QuestManager.Stage.Rescued
            && TimeOfDay.Instance != null && TimeOfDay.Instance.Position >= NightFrom;
        bool paused = GameState.InTitle || PauseMenu.IsPaused || ModalScreen.IsOpen;
        if (paused)
            return;
        if (!night || figure == null || view == null || Blackout.IsRunning)
        {
            if (state != State.Hidden && state != State.Catching)
                Hide(4f);
            UpdateFigure();
            UpdateTear(0f);
            Threat = Mathf.MoveTowards(Threat, 0f, Time.deltaTime * 0.3f);
            return;
        }

        float dt = Time.deltaTime;
        bool safe = SafeLight.Covers(player.transform.position);
        bool torch = PlayerTorch.Instance != null && PlayerTorch.Instance.On;
        // Crouched and moving slowly you are quiet: it hears you far less, and keeps further off.
        bool quiet = player.IsCrouching && !player.IsSprinting;
        // The sea is no place for it: while you swim it waits.
        if (!player.IsSwimming)
        {
            if (safe)
                menace = Mathf.Max(0f, menace - dt / CalmTime);
            else
                menace = Mathf.Min(1f, menace + dt / (torch ? TorchMenaceTime : MenaceTime) * (quiet ? 0.4f : 1f));
        }

        switch (state)
        {
            case State.Hidden:
                timer -= dt;
                if (timer <= 0f)
                {
                    if (!safe && menace >= 1f)
                        Catch();
                    else if (!TryShow(safe, quiet))
                        timer = 2f; // Nowhere to stand just now; try again shortly.
                }
                break;

            case State.Showing:
                shownFor += dt;
                fade = Mathf.MoveTowards(fade, 1f, dt / 0.8f);
                glitch = Mathf.MoveTowards(glitch, 0.05f, dt * 2f);
                Face();
                Vector3 chest = figure.position + Vector3.up * Height * 0.6f;
                float looked = Vector3.Angle(view.forward, chest - view.position);
                float distance = Vector3.Distance(player.transform.position, figure.position);
                if (PlayerTorch.Instance != null && PlayerTorch.Instance.Lights(chest))
                {
                    // Caught in the beam: it tears apart and the dark loosens its grip.
                    menace = Mathf.Max(0f, menace - 0.4f);
                    Leave(true);
                }
                else if (looked < 16f && fade > 0.4f)
                    Leave(true);   // Never there when you look straight at it.
                else if (distance < 4.5f || shownFor > stay)
                    Leave(false);
                break;

            case State.Leaving:
                fade = Mathf.MoveTowards(fade, 0f, dt / 0.3f);
                glitch = Mathf.MoveTowards(glitch, 1f, dt * 8f);
                if (fade <= 0f)
                    Hide(NextWait(safe));
                break;

            case State.Catching:
                timer -= dt;
                fade = 1f;
                glitch = Mathf.MoveTowards(glitch, 1f, dt * 1.2f);
                Face();
                SignalAudio.Instance.Set(1f, 0.8f);
                if (timer <= 0f)
                {
                    Blackout.AtCamp("Static floods your ears. You wake by the camp, the radio hissing softly.");
                    menace = 0f;
                    Hide(40f);
                }
                break;
        }

        // The radio hisses while it is near; louder the closer it comes.
        if (state == State.Showing || state == State.Leaving)
        {
            float near = 1f - Mathf.Clamp01(Vector3.Distance(player.transform.position, figure.position) / 40f);
            SignalAudio.Instance.Set(fade * (0.15f + 0.45f * near), fade * 0.18f * near);
        }
        else if (!safe && menace > 0.5f)
            SignalAudio.Instance.Set((menace - 0.5f) * 0.25f, 0f);

        float seen = 0f;
        if (state == State.Showing || state == State.Leaving)
            seen = fade * (1f - Mathf.Clamp01(Vector3.Distance(player.transform.position, figure.position) / 40f));
        float threat = state == State.Catching ? 1f : Mathf.Max(seen, safe ? menace * 0.3f : menace);
        Threat = Mathf.MoveTowards(Threat, threat, dt * (threat > Threat ? 1.5f : 0.25f));

        UpdateFigure();
        UpdateTear(state == State.Catching ? 1f : state == State.Leaving ? 0.12f * fade : 0f);
    }

    private float NextWait(bool safe)
    {
        if (safe)
            return Random.Range(14f, 26f);
        return Mathf.Lerp(Random.Range(12f, 18f), Random.Range(4f, 7f), menace);
    }

    // Find a spot at the corner of the eye, beyond any light, on dry ground and in plain view.
    private bool TryShow(bool safe, bool quiet)
    {
        float near = safe ? Random.Range(18f, 28f) : Mathf.Lerp(34f, 8f, menace);
        if (quiet && !safe)
            near *= 1.6f; // It has to search for you: it shows itself further off.
        Vector3 eye = view.position;
        Vector3 flat = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
        Terrain terrain = Terrain.activeTerrain;
        for (int attempt = 0; attempt < 24; attempt++)
        {
            float side = Random.value < 0.5f ? -1f : 1f;
            float yaw = side * Random.Range(42f, 78f);
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * flat;
            Vector3 p = player.transform.position + dir * (near + Random.Range(-3f, 3f));
            if (terrain != null)
                p.y = terrain.SampleHeight(p) + terrain.transform.position.y;
            if (WaterVolume.TryGetSurface(p, out float sea) && p.y < sea + 0.3f)
                continue;
            if (SafeLight.Covers(p, 2f))
                continue;
            if (Physics.Linecast(eye, p + Vector3.up * Height * 0.7f, out _, ~0, QueryTriggerInteraction.Ignore))
                continue;
            Show(p);
            return true;
        }
        return false;
    }

    private void Show(Vector3 p)
    {
        // The first time, tell the player how to live with it.
        if (!warned && state != State.Catching)
        {
            warned = true;
            QuestManager.Instance?.Announce("Something is watching from the trees. Keep to the light, or crouch (C) and move quietly.");
        }
        figure.position = p;
        Face();
        figure.gameObject.SetActive(true);
        state = State.Showing;
        shownFor = 0f;
        stay = Random.Range(7f, 11f);
        fade = 0f;
        glitch = 0.6f;
    }

    private void Leave(bool startled)
    {
        state = State.Leaving;
        if (startled)
        {
            glitch = 1f;
            tear = 0.25f;
            SignalAudio.Instance.Set(0.7f, 0.2f);
        }
    }

    private void Hide(float wait)
    {
        state = State.Hidden;
        timer = wait;
        fade = 0f;
        if (figure != null)
            figure.gameObject.SetActive(false);
    }

    // Reached you: it is right behind you, and the signal tears the world apart.
    private void Catch()
    {
        Vector3 behind = player.transform.position - Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized * 2.4f;
        Terrain terrain = Terrain.activeTerrain;
        if (terrain != null)
            behind.y = terrain.SampleHeight(behind) + terrain.transform.position.y;
        Show(behind);
        state = State.Catching;
        timer = 1.6f;
        QuestManager.Instance?.Announce("Something is right behind you.");
    }

    private void Face()
    {
        Vector3 look = player.transform.position - figure.position;
        look.y = 0f;
        if (look.sqrMagnitude > 0.01f)
            figure.rotation = Quaternion.LookRotation(look);
    }

    private void UpdateFigure()
    {
        if (skin == null)
            return;
        // The eyes stay a few pixels wide even far off: often all you see of it.
        if (eyes == null)
            eyes = figure.Find("Eyes");
        if (eyes != null && player != null)
            eyes.localScale = Vector3.one * Mathf.Clamp(Vector3.Distance(player.transform.position, figure.position) / 9f, 1f, 2.6f);
        skin.SetFloat(FadeId, fade);
        skin.SetFloat(GlitchId, glitch);
    }

    // ---------- The static tear ----------

    private uint Next()
    {
        rng ^= rng << 13;
        rng ^= rng >> 17;
        rng ^= rng << 5;
        return rng;
    }

    private void UpdateTear(float target)
    {
        tear = Mathf.Max(target, Mathf.MoveTowards(tear, 0f, Time.unscaledDeltaTime * 1.5f));
        tearGroup.alpha = tear * 0.85f;
        if (tear <= 0.001f)
            return;

        // Fresh snow every frame, with bright and dark bands rolling through it.
        const int w = 192, h = 108;
        float roll = Time.unscaledTime * 40f;
        for (int y = 0; y < h; y++)
        {
            float band = Mathf.Sin((y + roll) * 0.21f) * 0.5f + 0.5f;
            int shift = (Next() & 31) < 3 ? (int)(Next() % 40) : 0;
            for (int x = 0; x < w; x++)
            {
                byte v = (byte)(Next() & 255);
                v = (byte)Mathf.Clamp(v * (0.55f + 0.6f * band), 0, 255);
                int index = y * w + (x + shift) % w;
                tearPixels[index] = new Color32(v, v, v, (byte)(170 + (v >> 2)));
            }
        }
        tearTexture.SetPixels32(tearPixels);
        tearTexture.Apply(false);
    }
}
