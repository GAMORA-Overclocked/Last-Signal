using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Draws the water between the camera and the scene while diving (see UnderwaterFog.shader).
/// Unity's own fog is not enough here: it only fogs some materials, so the reef stayed
/// bright and sharp out to the edge of the view. <see cref="UnderwaterEffect"/> queues this
/// pass for the player's camera on the frames it is under the surface.
/// </summary>
public class UnderwaterFogPass : ScriptableRenderPass
{
    private static readonly int WaterColorId = Shader.PropertyToID("_WaterColor");
    private static readonly int AbsorbId = Shader.PropertyToID("_Absorb");
    private static readonly int DimId = Shader.PropertyToID("_Dim");

    private readonly Material material;

    private class PassData
    {
        public Material Material;
        public TextureHandle Source;
        public int Pass;
    }

    public UnderwaterFogPass(Material material)
    {
        this.material = material;
        renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
        ConfigureInput(ScriptableRenderPassInput.Depth);
    }

    /// <summary>Sets the water for this frame. Absorption is per metre (rgb) and scattering density (w).</summary>
    public void Set(Color water, Vector4 absorb, float dim)
    {
        material.SetColor(WaterColorId, water);
        material.SetVector(AbsorbId, absorb);
        material.SetFloat(DimId, dim);
    }

    public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
    {
        var resources = frameData.Get<UniversalResourceData>();
        if (resources.isActiveTargetBackBuffer || !resources.cameraDepthTexture.IsValid())
            return;

        TextureDesc desc = renderGraph.GetTextureDesc(resources.activeColorTexture);
        desc.name = "Underwater Fog";
        desc.clearBuffer = false;
        desc.msaaSamples = MSAASamples.None;
        desc.filterMode = FilterMode.Bilinear;
        TextureHandle fogged = renderGraph.CreateTexture(desc);

        using (var builder = renderGraph.AddRasterRenderPass<PassData>("Underwater Fog", out PassData data))
        {
            data.Material = material;
            data.Source = resources.activeColorTexture;
            data.Pass = 0;
            builder.UseTexture(data.Source);
            builder.UseTexture(resources.cameraDepthTexture);
            builder.SetRenderAttachment(fogged, 0);
            builder.SetRenderFunc((PassData d, RasterGraphContext ctx) =>
                Blitter.BlitTexture(ctx.cmd, d.Source, new Vector4(1f, 1f, 0f, 0f), d.Material, d.Pass));
        }

        using (var builder = renderGraph.AddRasterRenderPass<PassData>("Underwater Fog Copy", out PassData data))
        {
            data.Material = material;
            data.Source = fogged;
            data.Pass = 1;
            builder.UseTexture(fogged);
            builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.Write);
            builder.SetRenderFunc((PassData d, RasterGraphContext ctx) =>
                Blitter.BlitTexture(ctx.cmd, d.Source, new Vector4(1f, 1f, 0f, 0f), d.Material, d.Pass));
        }
    }
}
