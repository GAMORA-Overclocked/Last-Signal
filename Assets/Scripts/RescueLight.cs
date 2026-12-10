using UnityEngine;

/// <summary>
/// The coastguard boat that answers the signal: a searchlight out on the dark water that
/// sweeps the shore, finds the player and holds on them, with a long horn blast.
/// </summary>
public class RescueLight : MonoBehaviour
{
    private const float Distance = 150f;
    private const float SweepTime = 5f;

    private Transform player;
    private Transform lamp;
    private float age;
    private float baseYaw;

    // Horn, synthesised.
    private int sampleRate;
    private double hornPhase;

    /// <summary>Puts the boat offshore from the player and starts the sweep.</summary>
    public static RescueLight Spawn()
    {
        var playerObject = GameObject.FindWithTag("Player");
        if (playerObject == null)
            return null;
        Transform player = playerObject.transform;

        // Head out to sea: away from the middle of the island, past the player.
        Vector3 centre = Vector3.zero;
        var terrain = Terrain.activeTerrain;
        if (terrain != null)
            centre = terrain.transform.position + terrain.terrainData.size * 0.5f;
        Vector3 outward = player.position - centre;
        outward.y = 0f;
        if (outward.sqrMagnitude < 1f)
            outward = Vector3.forward;
        outward.Normalize();

        var ocean = GameObject.Find("Ocean");
        float sea = ocean != null ? ocean.transform.position.y : 0f;
        Vector3 position = player.position + outward * Distance;
        position.y = sea + 3f;

        var root = new GameObject("Rescue Boat");
        root.transform.position = position;
        var rescue = root.AddComponent<RescueLight>();
        rescue.player = player;
        rescue.Build();
        return rescue;
    }

    private void Build()
    {
        // The boat itself is only a dark shape and a few lights at that distance.
        var hull = GameObject.CreatePrimitive(PrimitiveType.Cube);
        hull.name = "Hull";
        Destroy(hull.GetComponent<Collider>());
        hull.transform.SetParent(transform, false);
        hull.transform.localPosition = new Vector3(0f, -2.4f, 0f);
        hull.transform.localScale = new Vector3(4f, 1.6f, 12f);
        var dark = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        dark.color = new Color(0.06f, 0.07f, 0.09f);
        hull.GetComponent<Renderer>().sharedMaterial = dark;

        AddPoint("Mast Light", new Vector3(0f, 2.5f, -2f), new Color(1f, 0.25f, 0.2f), 3f);
        AddPoint("Deck Light", new Vector3(0f, 0.2f, 3f), new Color(1f, 0.85f, 0.6f), 2f);

        lamp = new GameObject("Searchlight").transform;
        lamp.SetParent(transform, false);

        var spot = lamp.gameObject.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.color = new Color(1f, 0.96f, 0.86f);
        spot.range = Distance * 1.6f;
        spot.spotAngle = 10f;
        spot.innerSpotAngle = 4f;
        spot.intensity = 0f;
        spot.shadows = LightShadows.None;

        var shader = Resources.Load<Shader>("Beam");
        if (shader != null)
        {
            var beam = new GameObject("Beam");
            beam.transform.SetParent(lamp, false);
            beam.AddComponent<MeshFilter>().sharedMesh = Cone(Distance * 1.25f, 0.3f, Mathf.Tan(5f * Mathf.Deg2Rad));
            var beamMaterial = new Material(shader);
            beamMaterial.SetColor("_Color", new Color(1f, 0.95f, 0.82f, 0.22f));
            beam.AddComponent<MeshRenderer>().sharedMaterial = beamMaterial;
        }

        var horn = gameObject.AddComponent<AudioSource>();
        sampleRate = AudioSettings.outputSampleRate;
        horn.clip = AudioClip.Create("Horn", Mathf.RoundToInt(sampleRate * 3.2f), 1, sampleRate, false, ReadHorn);
        horn.spatialBlend = 0.6f;
        horn.minDistance = 40f;
        horn.maxDistance = 400f;
        horn.volume = 0.8f;
        horn.PlayDelayed(1.5f);

        Vector3 toPlayer = player.position - transform.position;
        baseYaw = Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg;
        Aim();
    }

    private void AddPoint(string name, Vector3 at, Color color, float intensity)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = at;
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = 18f;
        light.intensity = intensity;
    }

    private void Update()
    {
        age += Time.deltaTime;
        var spot = lamp.GetComponent<Light>();
        spot.intensity = Mathf.Lerp(0f, 90f, Mathf.Clamp01(age / 1.2f));
        Aim();
    }

    private void Aim()
    {
        if (player == null)
            return;
        // Sweep along the shore first, narrowing until the beam settles on the player.
        float settle = Mathf.SmoothStep(0f, 1f, age / SweepTime);
        float sweep = Mathf.Sin(age * 1.3f) * 30f * (1f - settle);
        Vector3 target = player.position + Vector3.up * 1.2f;
        Vector3 toTarget = target - lamp.position;
        float pitch = -Mathf.Atan2(toTarget.y, new Vector2(toTarget.x, toTarget.z).magnitude) * Mathf.Rad2Deg;
        float yaw = Mathf.LerpAngle(baseYaw, Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg, settle) + sweep;
        lamp.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    private void ReadHorn(float[] data)
    {
        float length = data.Length / (float)sampleRate;
        for (int i = 0; i < data.Length; i++)
        {
            float time = i / (float)sampleRate;
            float envelope = Mathf.Clamp01(time / 0.25f) * Mathf.Clamp01((length - time) / 0.8f);
            hornPhase += 1.0 / sampleRate;
            float a = Saw(hornPhase * 98.0);
            float b = Saw(hornPhase * 98.0 * 1.006);
            float c = Saw(hornPhase * 147.0) * 0.4f;
            data[i] = (a + b + c) * 0.22f * envelope;
        }
    }

    private static float Saw(double x) => (float)(2.0 * (x - System.Math.Floor(x + 0.5)));

    // An open cone along +Z with UV.y running from the lamp (0) to the far end (1).
    internal static Mesh Cone(float length, float nearRadius, float slope)
    {
        const int sides = 24;
        float farRadius = nearRadius + length * slope;
        var vertices = new Vector3[(sides + 1) * 2];
        var normals = new Vector3[vertices.Length];
        var uv = new Vector2[vertices.Length];
        var triangles = new int[sides * 6];
        for (int s = 0; s <= sides; s++)
        {
            float a = s / (float)sides * Mathf.PI * 2f;
            var ring = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            vertices[s * 2] = ring * nearRadius;
            vertices[s * 2 + 1] = ring * farRadius + Vector3.forward * length;
            normals[s * 2] = normals[s * 2 + 1] = ring;
            uv[s * 2] = new Vector2(s / (float)sides, 0f);
            uv[s * 2 + 1] = new Vector2(s / (float)sides, 1f);
        }
        for (int s = 0; s < sides; s++)
        {
            int i = s * 6, v = s * 2;
            triangles[i] = v; triangles[i + 1] = v + 1; triangles[i + 2] = v + 2;
            triangles[i + 3] = v + 2; triangles[i + 4] = v + 1; triangles[i + 5] = v + 3;
        }
        var mesh = new Mesh { name = "Beam", vertices = vertices, normals = normals, uv = uv, triangles = triangles };
        mesh.bounds = new Bounds(Vector3.forward * length * 0.5f, new Vector3(farRadius * 2f, farRadius * 2f, length));
        return mesh;
    }
}
