using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace PSX
{
    public class CRTRenderFeature : ScriptableRendererFeature
    {
        CRTPass crtPass;

        public override void Create()
        {
            crtPass = new CRTPass(RenderPassEvent.BeforeRenderingPostProcessing);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (crtPass != null)
            {
                renderer.EnqueuePass(crtPass);
            }
        }
    }

    public class CRTPass : ScriptableRenderPass
    {
        private static readonly string shaderPath = "PostEffect/CRTShader";
        private static readonly string k_RenderTag = "Render CRT Effects";

        private static readonly int ScanLinesWeight = Shader.PropertyToID("_ScanlinesWeight");
        private static readonly int NoiseWeight = Shader.PropertyToID("_NoiseWeight");

        private static readonly int ScreenBendX = Shader.PropertyToID("_ScreenBendX");
        private static readonly int ScreenBendY = Shader.PropertyToID("_ScreenBendY");
        private static readonly int VignetteAmount = Shader.PropertyToID("_VignetteAmount");
        private static readonly int VignetteSize = Shader.PropertyToID("_VignetteSize");
        private static readonly int VignetteRounding = Shader.PropertyToID("_VignetteRounding");
        private static readonly int VignetteSmoothing = Shader.PropertyToID("_VignetteSmoothing");

        private static readonly int ScanLinesDensity = Shader.PropertyToID("_ScanLinesDensity");
        private static readonly int ScanLinesSpeed = Shader.PropertyToID("_ScanLinesSpeed");
        private static readonly int NoiseAmount = Shader.PropertyToID("_NoiseAmount");

        private static readonly int ChromaticRed = Shader.PropertyToID("_ChromaticRed");
        private static readonly int ChromaticGreen = Shader.PropertyToID("_ChromaticGreen");
        private static readonly int ChromaticBlue = Shader.PropertyToID("_ChromaticBlue");

        private static readonly int GrilleOpacity = Shader.PropertyToID("_GrilleOpacity");
        private static readonly int GrilleCounterOpacity = Shader.PropertyToID("_GrilleCounterOpacity");
        private static readonly int GrilleResolution = Shader.PropertyToID("_GrilleResolution");
        private static readonly int GrilleCounterResolution = Shader.PropertyToID("_GrilleCounterResolution");
        private static readonly int GrilleBrightness = Shader.PropertyToID("_GrilleBrightness");
        private static readonly int GrilleUvRotation = Shader.PropertyToID("_GrilleUvRotation");
        private static readonly int GrilleUvMidPoint = Shader.PropertyToID("_GrilleUvMidPoint");
        private static readonly int GrilleShift = Shader.PropertyToID("_GrilleShift");

        private Material crtMaterial;

        private class PassData
        {
            public TextureHandle source;
            public TextureHandle destination;
            public Material material;
        }

        public CRTPass(RenderPassEvent evt)
        {
            renderPassEvent = evt;
            ConfigureInput(ScriptableRenderPassInput.Depth);
            var shader = Shader.Find(shaderPath);
            if (shader == null)
            {
                Debug.LogError("Shader not found (crt).");
                return;
            }

            crtMaterial = CoreUtils.CreateEngineMaterial(shader);
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (crtMaterial == null) return;

            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();

            if (!cameraData.postProcessEnabled || resourceData.isActiveTargetBackBuffer) return;

            var stack = VolumeManager.instance.stack;
            Crt crt = stack.GetComponent<Crt>();
            if (crt == null || !crt.IsActive()) return;

            crtMaterial.SetFloat(ScanLinesWeight, crt.scanlinesWeight.value);
            crtMaterial.SetFloat(NoiseWeight, crt.noiseWeight.value);

            crtMaterial.SetFloat(ScreenBendX, crt.screenBendX.value);
            crtMaterial.SetFloat(ScreenBendY, crt.screenBendY.value);
            crtMaterial.SetFloat(VignetteAmount, crt.vignetteAmount.value);
            crtMaterial.SetFloat(VignetteSize, crt.vignetteSize.value);
            crtMaterial.SetFloat(VignetteRounding, crt.vignetteRounding.value);
            crtMaterial.SetFloat(VignetteSmoothing, crt.vignetteSmoothing.value);

            crtMaterial.SetFloat(ScanLinesDensity, crt.scanlinesDensity.value);
            crtMaterial.SetFloat(ScanLinesSpeed, crt.scanlinesSpeed.value);
            crtMaterial.SetFloat(NoiseAmount, crt.noiseAmount.value);

            crtMaterial.SetVector(ChromaticRed, crt.chromaticRed.value);
            crtMaterial.SetVector(ChromaticGreen, crt.chromaticGreen.value);
            crtMaterial.SetVector(ChromaticBlue, crt.chromaticBlue.value);

            crtMaterial.SetFloat(GrilleOpacity, crt.grilleOpacity.value);
            crtMaterial.SetFloat(GrilleCounterOpacity, crt.grilleCounterOpacity.value);
            crtMaterial.SetFloat(GrilleResolution, crt.grilleResolution.value);
            crtMaterial.SetFloat(GrilleCounterResolution, crt.grilleCounterResolution.value);
            crtMaterial.SetFloat(GrilleBrightness, crt.grilleBrightness.value);
            crtMaterial.SetFloat(GrilleUvRotation, crt.grilleUvRotation.value);
            crtMaterial.SetFloat(GrilleUvMidPoint, crt.grilleUvMidPoint.value);
            crtMaterial.SetVector(GrilleShift, crt.grilleShift.value);

            TextureHandle source = resourceData.activeColorTexture;
            TextureDesc desc = renderGraph.GetTextureDesc(source);
            desc.name = "_TempTargetCRT";
            desc.clearBuffer = false;
            desc.filterMode = FilterMode.Point;
            TextureHandle destination = renderGraph.CreateTexture(desc);

            using (var builder = renderGraph.AddUnsafePass<PassData>(k_RenderTag, out var passData))
            {
                passData.source = source;
                passData.destination = destination;
                passData.material = crtMaterial;

                builder.UseTexture(source, AccessFlags.ReadWrite);
                builder.UseTexture(destination, AccessFlags.ReadWrite);
                builder.AllowPassCulling(false);

                builder.SetRenderFunc(static (PassData data, UnsafeGraphContext ctx) =>
                {
                    CommandBuffer cmd = CommandBufferHelpers.GetNativeCommandBuffer(ctx.cmd);
                    cmd.Blit(data.source, data.destination, data.material, 0);
                    cmd.Blit(data.destination, data.source);
                });
            }
        }
    }
}
