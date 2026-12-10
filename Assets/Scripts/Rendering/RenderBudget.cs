using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Keeps the 3D view inside a pixel budget. A full-screen Retina Mac is about six million
/// pixels, three times what the jungle can fill at a steady frame rate, so the world is drawn
/// at a lower scale and sharpened back up with FSR. Menus and text stay at full resolution.
/// Builds only: in the editor it would rewrite the pipeline asset.
/// </summary>
public class RenderBudget : MonoBehaviour
{
    // Millions of pixels drawn per frame on Low, Medium and High.
    private static readonly float[] Budget = { 1.0f, 1.6f, 2.4f };

    private int lastWidth, lastHeight, lastQuality = -1;

#if !UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        var go = new GameObject("Render Budget");
        DontDestroyOnLoad(go);
        go.AddComponent<RenderBudget>();
    }
#endif

    private void Update()
    {
        int quality = Mathf.Clamp(Settings.Quality, 0, Budget.Length - 1);
        if (Screen.width == lastWidth && Screen.height == lastHeight && quality == lastQuality)
            return;
        lastWidth = Screen.width;
        lastHeight = Screen.height;
        lastQuality = quality;

        if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset urp)
            return;
        float pixels = Mathf.Max(1f, (float)Screen.width * Screen.height);
        float scale = Mathf.Clamp(Mathf.Sqrt(Budget[quality] * 1e6f / pixels), 0.5f, 1f);
        urp.renderScale = scale;
        urp.upscalingFilter = scale < 0.99f ? UpscalingFilterSelection.FSR : UpscalingFilterSelection.Auto;
        Debug.Log($"RenderBudget: {Screen.width}x{Screen.height}, quality {quality}, render scale {scale:F2}");
    }
}
