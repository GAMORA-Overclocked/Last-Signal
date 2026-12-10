using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The player's own sounds: footsteps that match the ground (sand, grass, rock, shallow
/// water) and the pace, jumps and landings, splashing in, swim strokes, going under and
/// coming up for air, bubbles, the hush underwater and a heartbeat when the air runs low.
/// Added to the player automatically.
/// </summary>
[RequireComponent(typeof(ThirdPersonController))]
public class PlayerAudio : MonoBehaviour
{
    private const int Variations = 5;
    private const float WalkStride = 0.72f;
    private const float RunStride = 1.15f;

    private enum Ground { Sand, Grass, Rock }

    private ThirdPersonController player;
    private CharacterController body;
    private AudioSource[] voices;
    private int nextVoice;
    private AudioSource underwater;

    private AudioClip[] sand, grass, rock, wade, jump, land, splash, stroke, underStroke, plunge, surface, exhale;
    private AudioClip heartbeat;

    private Vector3 lastPosition;
    private float stride;
    private float strokeTimer;
    private float exhaleTimer;
    private float heartTimer;
    private bool wasGrounded = true;
    private bool wasSwimming;
    private bool wasUnder;
    private float lastFallSpeed;
    private float airTime;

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
        var p = FindFirstObjectByType<ThirdPersonController>();
        if (p != null && p.GetComponent<PlayerAudio>() == null)
            p.gameObject.AddComponent<PlayerAudio>();
    }

    // ---------- Setup ----------

    private void Awake()
    {
        player = GetComponent<ThirdPersonController>();
        body = GetComponent<CharacterController>();

        voices = new AudioSource[6];
        for (int i = 0; i < voices.Length; i++)
            voices[i] = NewSource(false);
        underwater = NewSource(true);
        underwater.clip = SoundSynth.UnderwaterLoop();
        underwater.volume = 0f;
        underwater.Play();

        sand = Set(SoundSynth.SandStep);
        grass = Set(SoundSynth.GrassStep);
        rock = Set(SoundSynth.RockStep);
        wade = Set(SoundSynth.WadeStep);
        jump = Set(SoundSynth.Jump, 3);
        land = Set(SoundSynth.Land, 3);
        splash = Set(SoundSynth.Splash, 3);
        stroke = Set(SoundSynth.Stroke);
        underStroke = Set(SoundSynth.UnderStroke, 3);
        plunge = Set(SoundSynth.Plunge, 2);
        surface = Set(SoundSynth.Surface, 3);
        exhale = Set(SoundSynth.Exhale, 3);
        heartbeat = SoundSynth.Heartbeat(1);

        lastPosition = transform.position;
    }

    private void OnEnable() => player.Jumped += OnJumped;

    private void OnDisable() => player.Jumped -= OnJumped;

    private AudioSource NewSource(bool loop)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f; // The player's own body: heard from the head.
        return source;
    }

    private static AudioClip[] Set(System.Func<int, AudioClip> make, int count = Variations)
    {
        var clips = new AudioClip[count];
        for (int i = 0; i < count; i++)
            clips[i] = make(i);
        return clips;
    }

    private void Play(AudioClip[] clips, float volume, float pitchSpread = 0.08f)
    {
        if (clips == null || clips.Length == 0)
            return;
        Play(clips[Random.Range(0, clips.Length)], volume, pitchSpread);
    }

    private void Play(AudioClip clip, float volume, float pitchSpread = 0.08f)
    {
        AudioSource source = voices[nextVoice];
        nextVoice = (nextVoice + 1) % voices.Length;
        source.pitch = 1f + Random.Range(-pitchSpread, pitchSpread);
        source.PlayOneShot(clip, volume);
    }

    // ---------- Every frame ----------

    private void Update()
    {
        if (Time.timeScale <= 0f)
            return;

        float dt = Time.deltaTime;
        Vector3 position = transform.position;
        Vector3 moved = position - lastPosition;
        lastPosition = position;
        // A teleport (waking up after a blackout) is not a step.
        if (moved.sqrMagnitude > 25f)
            moved = Vector3.zero;

        bool swimming = player.IsSwimming;
        bool grounded = body.isGrounded && !swimming;
        bool under = player.IsHeadUnderwater;

        // Landing.
        airTime = grounded ? 0f : airTime + dt;
        if (!grounded && body.velocity.y < 0f)
            lastFallSpeed = -body.velocity.y;
        if (grounded && !wasGrounded && lastFallSpeed > 3f)
        {
            Play(land, Mathf.Clamp01(lastFallSpeed / 12f) * 0.9f + 0.2f);
            stride = 0f;
        }
        if (grounded)
            lastFallSpeed = 0f;

        // Falling or jumping into deep water.
        if (swimming && !wasSwimming)
            Play(splash, Mathf.Clamp01(0.35f + lastFallSpeed / 8f));

        if (grounded)
            Footsteps(moved, dt);
        else if (swimming)
            Swimming(moved, under, dt);

        // Going under and coming back up.
        if (under && !wasUnder)
            Play(plunge, 0.6f);
        else if (!under && wasUnder)
            Play(surface, Mathf.Lerp(1f, 0.45f, player.Breath01), 0.05f);

        underwater.volume = Mathf.MoveTowards(underwater.volume, under ? 0.55f : 0f, dt * 2f);

        // The heart starts to pound as the air runs out.
        if (under && player.Breath01 < 0.35f)
        {
            heartTimer -= dt;
            if (heartTimer <= 0f)
            {
                heartTimer = Mathf.Lerp(0.55f, 1.0f, player.Breath01 / 0.35f);
                Play(heartbeat, Mathf.Lerp(0.9f, 0.4f, player.Breath01 / 0.35f), 0.02f);
            }
        }

        wasGrounded = grounded;
        wasSwimming = swimming;
        wasUnder = under;
    }

    private void Footsteps(Vector3 moved, float dt)
    {
        float distance = new Vector2(moved.x, moved.z).magnitude;
        float speed = distance / Mathf.Max(dt, 0.0001f);
        if (speed < 0.3f)
            return;

        bool running = speed > 3.2f;
        float strideLength = player.IsCrouching ? WalkStride * 0.8f : running ? RunStride : WalkStride;
        stride += distance;
        if (stride < strideLength)
            return;
        stride = 0f;

        float volume = player.IsCrouching ? 0.25f : running ? 0.75f : 0.5f;
        if (player.WaterDepth > 0.08f)
        {
            Play(wade, volume + 0.1f);
            return;
        }

        switch (GroundAt(transform.position))
        {
            case Ground.Grass: Play(grass, volume); break;
            case Ground.Rock: Play(rock, volume * 0.9f); break;
            default: Play(sand, volume); break;
        }
    }

    private void Swimming(Vector3 moved, bool under, float dt)
    {
        float speed = moved.magnitude / Mathf.Max(dt, 0.0001f);
        if (speed > 0.4f)
        {
            strokeTimer -= dt;
            if (strokeTimer <= 0f)
            {
                strokeTimer = Mathf.Lerp(1.15f, 0.75f, Mathf.InverseLerp(1.5f, 3.5f, speed));
                if (under)
                    Play(underStroke, 0.5f);
                else
                    Play(stroke, 0.55f);
            }
        }
        else
            strokeTimer = Mathf.Min(strokeTimer, 0.3f);

        if (under)
        {
            exhaleTimer -= dt;
            if (exhaleTimer <= 0f)
            {
                exhaleTimer = Random.Range(2.8f, 4.5f);
                Play(exhale, 0.4f);
            }
        }
        else
            exhaleTimer = 0.6f;
    }

    // ---------- What's underfoot ----------

    private Ground GroundAt(Vector3 position)
    {
        if (!Physics.Raycast(position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 1.5f, ~0, QueryTriggerInteraction.Ignore))
            return Ground.Sand;

        var terrain = hit.collider.GetComponent<Terrain>();
        if (terrain == null)
            return Ground.Rock; // Crates, planks, the wreck, rocks.

        TerrainData data = terrain.terrainData;
        Vector3 local = position - terrain.transform.position;
        int x = Mathf.Clamp((int)(local.x / data.size.x * data.alphamapWidth), 0, data.alphamapWidth - 1);
        int z = Mathf.Clamp((int)(local.z / data.size.z * data.alphamapHeight), 0, data.alphamapHeight - 1);
        float[,,] weights = data.GetAlphamaps(x, z, 1, 1);
        int best = 0;
        for (int i = 1; i < weights.GetLength(2); i++)
            if (weights[0, 0, i] > weights[0, 0, best])
                best = i;

        TerrainLayer layer = best < data.terrainLayers.Length ? data.terrainLayers[best] : null;
        string name = layer != null ? layer.name.ToLowerInvariant() : "";
        if (name.Contains("rock") || name.Contains("cliff") || name.Contains("stone") || name.Contains("gravel"))
            return Ground.Rock;
        if (name.Contains("grass") || name.Contains("moss") || name.Contains("leaf") || name.Contains("dirt"))
            return Ground.Grass;
        if (name.Contains("sand") || name.Contains("beach"))
            return Ground.Sand;

        // Unknown layer names: sand near the sea, grass inland.
        float sea = WaterVolume.TryGetSurface(position, out float s) ? s : position.y;
        return position.y - sea < 6f ? Ground.Sand : Ground.Grass;
    }

    private void OnJumped()
    {
        Play(jump, 0.45f);
        if (GroundAt(transform.position) == Ground.Sand)
            Play(sand, 0.35f);
    }
}
