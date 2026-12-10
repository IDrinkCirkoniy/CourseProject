using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace PSX
{
    public class PixelationRenderFeature : ScriptableRendererFeature
    {
        public static bool HasRuntimeOverride;
        public static bool RuntimeEnabled = true;
        public static float RuntimeWidth = 540f;
        public static float RuntimeHeight = 304f;

        PixelationPass pixelationPass;

        public override void Create()
        {
            pixelationPass = new PixelationPass(RenderPassEvent.BeforeRenderingPostProcessing);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (pixelationPass != null)
            {
                renderer.EnqueuePass(pixelationPass);
            }
        }
    }

    public class PixelationPass : ScriptableRenderPass
    {
        private static readonly string shaderPath = "PostEffect/Pixelation";
        private static readonly string k_RenderTag = "Render Pixelation Effects";

        private static readonly int WidthPixelation = Shader.PropertyToID("_WidthPixelation");
        private static readonly int HeightPixelation = Shader.PropertyToID("_HeightPixelation");
        private static readonly int ColorPrecision = Shader.PropertyToID("_ColorPrecision");

        private Material pixelationMaterial;

        public PixelationPass(RenderPassEvent evt)
        {
            renderPassEvent = evt;
            var shader = Shader.Find(shaderPath);
            if (shader == null)
            {
                Debug.LogError("Shader not found (PostEffect/Pixelation).");
                return;
            }
            pixelationMaterial = CoreUtils.CreateEngineMaterial(shader);
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (pixelationMaterial == null) return;

            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();

            if (!cameraData.postProcessEnabled || resourceData.isActiveTargetBackBuffer) return;

            var stack = VolumeManager.instance.stack;
            Pixelation pixelation = stack.GetComponent<Pixelation>();
            if (PixelationRenderFeature.HasRuntimeOverride)
            {
                if (!PixelationRenderFeature.RuntimeEnabled) return;
                pixelationMaterial.SetFloat(WidthPixelation, PixelationRenderFeature.RuntimeWidth);
                pixelationMaterial.SetFloat(HeightPixelation, PixelationRenderFeature.RuntimeHeight);
                pixelationMaterial.SetFloat(ColorPrecision, pixelation != null ? pixelation.colorPrecision.value : 24f);
            }
            else
            {
                if (pixelation == null || !pixelation.IsActive()) return;
                pixelationMaterial.SetFloat(WidthPixelation, pixelation.widthPixelation.value);
                pixelationMaterial.SetFloat(HeightPixelation, pixelation.heightPixelation.value);
                pixelationMaterial.SetFloat(ColorPrecision, pixelation.colorPrecision.value);
            }

            TextureHandle source = resourceData.activeColorTexture;
            TextureDesc desc = renderGraph.GetTextureDesc(source);
            desc.name = "_TempTargetPixelation";
            desc.clearBuffer = false;
            desc.filterMode = FilterMode.Point;
            TextureHandle destination = renderGraph.CreateTexture(desc);

            RenderGraphUtils.BlitMaterialParameters blitParams =
                new RenderGraphUtils.BlitMaterialParameters(source, destination, pixelationMaterial, 0);
            renderGraph.AddBlitPass(blitParams, k_RenderTag);

            resourceData.cameraColor = destination;
        }
    }
}
