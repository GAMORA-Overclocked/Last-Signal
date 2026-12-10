using UnityEngine;

/// <summary>
/// The sea's swell: a few Gerstner waves shared by the ocean shader and the game code, so
/// the swimmer, the camera and the surface all rise and fall together. Waves calm down
/// over the shallows, using the terrain's height, so the lagoon laps at the beach.
/// </summary>
public static class OceanWaves
{
    // (direction x, direction z, amplitude in metres, wavelength in metres)
    private static readonly Vector4[] Waves =
    {
        new Vector4(0.80f, 0.60f, 0.16f, 21f),
        new Vector4(0.95f, -0.31f, 0.09f, 12f),
        new Vector4(0.40f, 0.92f, 0.05f, 7.5f),
        new Vector4(-0.24f, 0.97f, 0.20f, 34f),
    };

    // How sharp the crests are, 0 (round) to 1 (peaked).
    private const float Steepness = 0.55f;
    private const float Gravity = 9.81f;

    private static readonly int WaveId = Shader.PropertyToID("_LS_Waves");
    private static readonly int SteepId = Shader.PropertyToID("_LS_WaveSteep");
    private static readonly int TimeId = Shader.PropertyToID("_LS_WaveTime");
    private static readonly int SeaId = Shader.PropertyToID("_LS_SeaLevel");
    private static readonly int GroundTexId = Shader.PropertyToID("_LS_GroundHeight");
    private static readonly int GroundRectId = Shader.PropertyToID("_LS_GroundRect");
    private static readonly int GroundScaleId = Shader.PropertyToID("_LS_GroundScale");

    private static Vector4[] normalized;
    private static Terrain ground;
    private static float seaLevel;

    /// <summary>Seconds of wave motion. Shared with the shader so both agree exactly.</summary>
    public static float WaveTime { get; private set; }

    /// <summary>Starts the waves for a sea at <paramref name="sea"/> around <paramref name="terrain"/>.</summary>
    public static void Begin(float sea, Terrain terrain)
    {
        seaLevel = sea;
        ground = terrain;
        normalized = new Vector4[Waves.Length];
        for (int i = 0; i < Waves.Length; i++)
        {
            Vector2 d = new Vector2(Waves[i].x, Waves[i].y).normalized;
            normalized[i] = new Vector4(d.x, d.y, Waves[i].z, Waves[i].w);
        }

        Shader.SetGlobalVectorArray(WaveId, normalized);
        Shader.SetGlobalFloat(SteepId, Steepness);
        Shader.SetGlobalFloat(SeaId, sea);

        if (terrain != null && terrain.terrainData.heightmapTexture != null)
        {
            TerrainData data = terrain.terrainData;
            Vector3 p = terrain.transform.position;
            Shader.SetGlobalTexture(GroundTexId, data.heightmapTexture);
            Shader.SetGlobalVector(GroundRectId, new Vector4(p.x, p.z, data.size.x, data.size.z));
            // The heightmap texture stores heights in 0..0.5 (32766 / 65535 of full scale).
            Shader.SetGlobalVector(GroundScaleId, new Vector4(p.y, data.size.y * (65535f / 32766f), 1f, 0f));
        }
        else
            Shader.SetGlobalVector(GroundScaleId, Vector4.zero);
    }

    /// <summary>Advances the waves. Called once a frame by the ocean.</summary>
    public static void Tick(float time)
    {
        WaveTime = time;
        Shader.SetGlobalFloat(TimeId, time);
    }

    /// <summary>How much of the swell reaches a spot: calm in the shallows, full past about 5 m deep.</summary>
    public static float Calm(float x, float z)
    {
        if (ground == null)
            return 1f;
        float floor = ground.SampleHeight(new Vector3(x, 0f, z)) + ground.transform.position.y;
        return Mathf.Lerp(0.12f, 1f, Mathf.Clamp01((seaLevel - floor) / 5f));
    }

    /// <summary>
    /// Height of the waves above the mean sea level at a point, matching the surface the
    /// ocean shader draws. Gerstner waves also slide each surface point sideways (by up
    /// to most of a metre on the long swell), so the point of the surface that ends up over
    /// (x, z) started somewhere else: find that spot first, then take its height. Without
    /// this the game and the picture disagreed by 10–20 cm, enough to put the camera under
    /// a crest it thought it was above.
    /// </summary>
    public static float HeightAt(float x, float z)
    {
        if (normalized == null)
            return 0f;

        float rx = x, rz = z;
        Vector3 offset = Vector3.zero;
        for (int iteration = 0; iteration < 4; iteration++)
        {
            offset = Displacement(rx, rz, Calm(rx, rz));
            rx = x - offset.x;
            rz = z - offset.z;
        }
        return Displacement(rx, rz, Calm(rx, rz)).y;
    }

    // The same sum as Swell() in Ocean.shader, for a surface point that rests at (x, z).
    private static Vector3 Displacement(float x, float z, float calm)
    {
        Vector3 offset = Vector3.zero;
        for (int i = 0; i < normalized.Length; i++)
        {
            Vector4 w = normalized[i];
            float k = 2f * Mathf.PI / w.w;
            float speed = Mathf.Sqrt(Gravity * k);
            float amp = w.z * calm;
            float q = Steepness / (k * Mathf.Max(w.z, 0.001f) * 4f);
            float phase = k * (w.x * x + w.y * z) - speed * WaveTime;
            float c = Mathf.Cos(phase);
            offset.x += q * amp * w.x * c;
            offset.z += q * amp * w.y * c;
            offset.y += amp * Mathf.Sin(phase);
        }
        return offset;
    }
}
