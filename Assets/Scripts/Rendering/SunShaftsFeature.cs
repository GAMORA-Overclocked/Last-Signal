using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Light shafts from the sun, strongest when it is low: the sky round the sun is streaked
/// out across the screen, so rays break through the canopy at golden hour and sunset. They
/// fade out when the sun leaves the view, at night and underwater.
/// </summary>
public class SunShaftsFeature : ScriptableRendererFeature
{
    [SerializeField, Range(0f, 3f)] private float intensity = 1f;
    [SerializeField, Range(0.05f, 1f)] private float radius = 0.45f;

    private Material material;
    private ShaftsPass pass;

    public override void Create()
    {
        Shader shader = Shader.Find("Hidden/LastSignal/SunShafts");
        if (shader != null)
            material = CoreUtils.CreateEngineMaterial(shader);
        pass = new ShaftsPass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (material == null)
            return;
        Camera cam = renderingData.cameraData.camera;
        if (renderingData.cameraData.cameraType != CameraType.Game || cam.name.Contains("Reflection") || UnderwaterEffect.CameraUnderwater)
            return;
        if (!pass.Setup(material, cam, intensity, radius))
            return;
        pass.ConfigureInput(ScriptableRenderPassInput.Depth);
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing) => CoreUtils.Destroy(material);

    private class ShaftsPass : ScriptableRenderPass
    {
        private static readonly int SunPos = Shader.PropertyToID("_SunPos");
        private static readonly int SunTint = Shader.PropertyToID("_SunTint");
        private static readonly int SunRadius = Shader.PropertyToID("_SunRadius");
        private static readonly int SunDir = Shader.PropertyToID("_LS_SunDir");
        private static readonly int SunColor = Shader.PropertyToID("_LS_SunColor");

        private Material material;

        private class PassData
        {
            public Material Material;
            public TextureHandle Source;
            public int Pass;
        }

        public bool Setup(Material material, Camera cam, float intensity, float radius)
        {
            this.material = material;
            Vector3 sunDir = Shader.GetGlobalVector(SunDir);
            if (sunDir.sqrMagnitude < 0.01f || sunDir.y < -0.05f)
                return false;
            Vector3 view = cam.WorldToViewportPoint(cam.transform.position + sunDir.normalized * 500f);
            if (view.z <= 0f)
                return false;
            // Fade out as the sun slides off the edge of the screen.
            float off = Mathf.Max(Mathf.Abs(view.x - 0.5f), Mathf.Abs(view.y - 0.5f)) - 0.5f;
            float onScreen = 1f - Mathf.Clamp01(off / 0.45f);
            // Low sun, long shafts.
            float low = 1f - Mathf.Clamp01(sunDir.y / 0.75f);
            Color colour = Shader.GetGlobalColor(SunColor);
            float strength = intensity * onScreen * (0.35f + 0.9f * low);
            if (strength <= 0.001f || colour.maxColorComponent <= 0.01f)
                return false;
            material.SetVector(SunPos, new Vector4(view.x, view.y, cam.aspect, 0f));
            material.SetColor(SunTint, colour * strength);
            material.SetFloat(SunRadius, radius);
            return true;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer)
                return;

            TextureDesc desc = renderGraph.GetTextureDesc(resources.activeColorTexture);
            desc.name = "Sun Shafts";
            desc.width = Mathf.Max(1, desc.width / 2);
            desc.height = Mathf.Max(1, desc.height / 2);
            desc.clearBuffer = false;
            desc.msaaSamples = MSAASamples.None;
            desc.filterMode = FilterMode.Bilinear;
            TextureHandle rays = renderGraph.CreateTexture(desc);

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Sun Shafts", out PassData data))
            {
                data.Material = material;
                data.Source = resources.activeColorTexture;
                data.Pass = 0;
                builder.UseTexture(data.Source);
                if (resources.cameraDepthTexture.IsValid())
                    builder.UseTexture(resources.cameraDepthTexture);
                builder.SetRenderAttachment(rays, 0);
                builder.SetRenderFunc((PassData d, RasterGraphContext ctx) =>
                    Blitter.BlitTexture(ctx.cmd, d.Source, new Vector4(1f, 1f, 0f, 0f), d.Material, d.Pass));
            }

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Sun Shafts Composite", out PassData data))
            {
                data.Material = material;
                data.Source = rays;
                data.Pass = 1;
                builder.UseTexture(rays);
                builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                builder.SetRenderFunc((PassData d, RasterGraphContext ctx) =>
                    Blitter.BlitTexture(ctx.cmd, d.Source, new Vector4(1f, 1f, 0f, 0f), d.Material, d.Pass));
            }
        }
    }
}
