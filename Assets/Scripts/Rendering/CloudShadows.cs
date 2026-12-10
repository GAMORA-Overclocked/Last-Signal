using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Shadows of the clouds drifting over the island: a soft, tiling cloud pattern on the sun
/// (a light cookie) that slides with the sea breeze. Added to the sun automatically. While
/// the camera is underwater the water's caustics borrow the cookie, then hand it back.
/// </summary>
[RequireComponent(typeof(Light))]
public class CloudShadows : MonoBehaviour
{
    private const int Size = 256;
    private const float Tile = 420f;                               // Metres across one tile of cloud.
    private static readonly Vector2 Wind = new Vector2(2.2f, 1.4f); // Metres a second.

    private Light sun;
    private UniversalAdditionalLightData data;
    private Texture2D clouds;
    private Vector2 offset;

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
        Light light = RenderSettings.sun;
        if (light == null)
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional)
                {
                    light = l;
                    break;
                }
        if (light != null && light.GetComponent<CloudShadows>() == null)
            light.gameObject.AddComponent<CloudShadows>();
    }

    // ---------- Running ----------

    private void Awake()
    {
        sun = GetComponent<Light>();
        data = GetComponent<UniversalAdditionalLightData>();
        if (data == null)
            data = gameObject.AddComponent<UniversalAdditionalLightData>();
        clouds = Build();
    }

    private void OnDestroy()
    {
        if (sun != null && sun.cookie == clouds)
            sun.cookie = null;
        Destroy(clouds);
    }

    private void LateUpdate()
    {
        if (UnderwaterEffect.CameraUnderwater)
            return; // The caustics have the cookie for now.
        if (sun.cookie != clouds)
            sun.cookie = clouds;
        data.lightCookieSize = new Vector2(Tile, Tile);
        offset += Wind * Time.deltaTime;
        offset.x %= Tile;
        offset.y %= Tile;
        data.lightCookieOffset = offset;
    }

    // Soft cloud shapes that tile seamlessly: light (1) in the gaps, shade (about 0.55) under
    // the thickest cloud.
    private static Texture2D Build()
    {
        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
        {
            name = "Cloud Shadows",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Trilinear,
        };
        var pixels = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = x / (float)Size, v = y / (float)Size;
                float n = 0f, amp = 0.55f, total = 0f;
                for (int o = 0; o < 5; o++)
                {
                    int period = 4 << o;
                    n += TileNoise(u * period, v * period, period, o) * amp;
                    total += amp;
                    amp *= 0.5f;
                }
                n /= total;
                float cloud = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.48f, 0.72f, n));
                byte value = (byte)(Mathf.Lerp(1f, 0.55f, cloud) * 255f);
                pixels[y * Size + x] = new Color32(value, value, value, value);
            }
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        return texture;
    }

    // Value noise that wraps every `period` cells.
    private static float TileNoise(float x, float y, int period, int seed)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        float a = Hash(x0, y0, period, seed), b = Hash(x0 + 1, y0, period, seed);
        float c = Hash(x0, y0 + 1, period, seed), d = Hash(x0 + 1, y0 + 1, period, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    private static float Hash(int x, int y, int period, int seed)
    {
        x = ((x % period) + period) % period;
        y = ((y % period) + period) % period;
        uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
        h = (h ^ (h >> 13)) * 1274126177u;
        return (h ^ (h >> 16)) / (float)uint.MaxValue;
    }
}
