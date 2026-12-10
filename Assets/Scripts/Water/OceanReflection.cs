using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Real reflections on the sea: a second camera, mirrored in the water plane, draws the
/// island and sky into a texture that the ocean shader samples, bent by the waves.
/// Half resolution on High, a quarter on Medium, and off on Low (the shader falls back
/// to the sky colour). It is redrawn every other frame (the waves blur it anyway), and
/// while it draws, trees drop to their far-off cards sooner: the mirror would otherwise
/// cost as much as the main view.
/// </summary>
[DefaultExecutionOrder(10000)]
public class OceanReflection : MonoBehaviour
{
    private static readonly int TextureId = Shader.PropertyToID("_LS_PlanarTex");
    private static readonly int OnId = Shader.PropertyToID("_LS_PlanarOn");

    private const int WaterLayer = 4;
    private const int UILayer = 5;

    [Tooltip("Redraw the reflection every this many frames.")]
    [SerializeField, Min(1)] private int interval = 2;
    [Tooltip("Level-of-detail bias while drawing the reflection, as a fraction of the normal one.")]
    [SerializeField, Range(0.05f, 1f)] private float lodScale = 0.35f;

    private float seaLevel;
    private Camera mirror;
    private RenderTexture target;

    public void Init(float sea)
    {
        seaLevel = sea;
        var go = new GameObject("Ocean Reflection Camera") { hideFlags = HideFlags.DontSave };
        go.transform.SetParent(transform, false);
        mirror = go.AddComponent<Camera>();
        mirror.enabled = false;
        var data = go.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = false;
        data.renderShadows = false;
        data.requiresDepthTexture = false;
        data.requiresColorTexture = false;
        data.antialiasing = AntialiasingMode.None;
    }

    private void OnDisable()
    {
        Shader.SetGlobalFloat(OnId, 0f);
    }

    private void OnDestroy()
    {
        Shader.SetGlobalFloat(OnId, 0f);
        if (target != null)
            target.Release();
    }

    private void LateUpdate()
    {
        Camera view = FindView();
        int quality = Settings.Quality;
        // Only switch off once the eyes are really under the water. While swimming the camera
        // often sits below the mean sea level in a trough, still above the surface; turning
        // the mirror off there made the island's reflection blink out.
        if (mirror == null || view == null || quality == 0 || UnderwaterEffect.CameraUnderwater
            || view.transform.position.y < seaLevel - 2f)
        {
            Shader.SetGlobalFloat(OnId, 0f);
            return;
        }

        int divide = quality >= 2 ? 2 : 4;
        int width = Mathf.Max(64, view.pixelWidth / divide);
        int height = Mathf.Max(64, view.pixelHeight / divide);
        if (target == null || target.width != width || target.height != height)
        {
            if (target != null)
                target.Release();
            target = new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR)
            {
                name = "Ocean Reflection",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            target.Create();
        }
        else if (Time.frameCount % interval != 0)
        {
            // Keep showing the last reflection.
            Shader.SetGlobalTexture(TextureId, target);
            Shader.SetGlobalFloat(OnId, 1f);
            return;
        }

        // Copy the view, then mirror it in the water plane.
        mirror.CopyFrom(view);
        mirror.enabled = false;
        mirror.targetTexture = target;
        mirror.cullingMask = view.cullingMask & ~(1 << WaterLayer) & ~(1 << UILayer);
        mirror.useOcclusionCulling = false;

        // The mirror plane must stay below the eyes; in a trough it drops with them.
        float mirrorLevel = Mathf.Min(seaLevel, view.transform.position.y - 0.15f);
        Vector4 plane = new Vector4(0f, 1f, 0f, -mirrorLevel);
        Matrix4x4 reflection = ReflectionMatrix(plane);
        mirror.worldToCameraMatrix = view.worldToCameraMatrix * reflection;
        mirror.transform.position = reflection.MultiplyPoint(view.transform.position);

        // Clip everything below the water, so the sea floor doesn't show in the reflection.
        // The oblique near plane also tilts the far plane, and with the eyes close to the
        // water and looking out to sea it swung in far enough to cut off the island. A far
        // plane many times further away keeps the tilted one past the horizon.
        mirror.farClipPlane = Mathf.Max(view.farClipPlane * 8f, 20000f);
        mirror.ResetProjectionMatrix();
        Vector4 clip = CameraSpacePlane(mirror, new Vector3(0f, mirrorLevel, 0f), Vector3.up, 0.05f);
        mirror.projectionMatrix = mirror.CalculateObliqueMatrix(clip);

        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
        if (RenderPipeline.SupportsRenderRequest(mirror, request))
        {
            float bias = QualitySettings.lodBias;
            QualitySettings.lodBias = bias * lodScale;
            GL.invertCulling = true;
            RenderPipeline.SubmitRenderRequest(mirror, request);
            GL.invertCulling = false;
            QualitySettings.lodBias = bias;
            Shader.SetGlobalTexture(TextureId, target);
            Shader.SetGlobalFloat(OnId, 1f);
        }
        else
            Shader.SetGlobalFloat(OnId, 0f);
    }

    private static Camera FindView()
    {
        var rig = FindFirstObjectByType<ThirdPersonCamera>();
        if (rig != null && rig.isActiveAndEnabled)
            return rig.GetComponent<Camera>();
        return Camera.main;
    }

    private static Vector4 CameraSpacePlane(Camera camera, Vector3 point, Vector3 normal, float offset)
    {
        Matrix4x4 m = camera.worldToCameraMatrix;
        Vector3 p = m.MultiplyPoint(point + normal * offset);
        Vector3 n = m.MultiplyVector(normal).normalized;
        return new Vector4(n.x, n.y, n.z, -Vector3.Dot(p, n));
    }

    private static Matrix4x4 ReflectionMatrix(Vector4 p)
    {
        Matrix4x4 m;
        m.m00 = 1f - 2f * p.x * p.x;
        m.m01 = -2f * p.x * p.y;
        m.m02 = -2f * p.x * p.z;
        m.m03 = -2f * p.w * p.x;
        m.m10 = -2f * p.y * p.x;
        m.m11 = 1f - 2f * p.y * p.y;
        m.m12 = -2f * p.y * p.z;
        m.m13 = -2f * p.w * p.y;
        m.m20 = -2f * p.z * p.x;
        m.m21 = -2f * p.z * p.y;
        m.m22 = 1f - 2f * p.z * p.z;
        m.m23 = -2f * p.w * p.z;
        m.m30 = 0f;
        m.m31 = 0f;
        m.m32 = 0f;
        m.m33 = 1f;
        return m;
    }
}
