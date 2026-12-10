using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace PSX
{
    public class DitheringRenderFeature : ScriptableRendererFeature
    {
        public static bool HasRuntimeOverride;
        public static bool RuntimeEnabled = true;
        public static float RuntimeStrength = 0.22f;

        DitheringPass ditheringPass;

        public override void Create()
        {
            ditheringPass = new DitheringPass(RenderPassEvent.BeforeRenderingPostProcessing);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (ditheringPass != null)
            {
                renderer.EnqueuePass(ditheringPass);
            }
        }
    }

    public class DitheringPass : ScriptableRenderPass
    {
        private static readonly string shaderPath = "PostEffect/Dithering";
        private static readonly string k_RenderTag = "Render Dithering Effects";

        private static readonly int PatternIndex = Shader.PropertyToID("_PatternIndex");
        private static readonly int DitherThreshold = Shader.PropertyToID("_DitherThreshold");
        private static readonly int DitherStrength = Shader.PropertyToID("_DitherStrength");
        private static readonly int DitherScale = Shader.PropertyToID("_DitherScale");

        private Material ditheringMaterial;

        public DitheringPass(RenderPassEvent evt)
        {
            renderPassEvent = evt;
            var shader = Shader.Find(shaderPath);
            if (shader == null)
            {
                Debug.LogError("Shader not found (PostEffect/Dithering).");
                return;
            }
            ditheringMaterial = CoreUtils.CreateEngineMaterial(shader);
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (ditheringMaterial == null) return;

            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();

            if (!cameraData.postProcessEnabled || resourceData.isActiveTargetBackBuffer) return;

            var stack = VolumeManager.instance.stack;
            Dithering dithering = stack.GetComponent<Dithering>();
            if (DitheringRenderFeature.HasRuntimeOverride)
            {
                if (!DitheringRenderFeature.RuntimeEnabled) return;
                ditheringMaterial.SetInt(PatternIndex, dithering != null ? dithering.patternIndex.value : 2);
                ditheringMaterial.SetFloat(DitherThreshold, dithering != null ? dithering.ditherThreshold.value : 1f);
                ditheringMaterial.SetFloat(DitherStrength, DitheringRenderFeature.RuntimeStrength);
                ditheringMaterial.SetFloat(DitherScale, dithering != null ? dithering.ditherScale.value : 1f);
            }
            else
            {
                if (dithering == null || !dithering.IsActive()) return;

                ditheringMaterial.SetInt(PatternIndex, dithering.patternIndex.value);
                ditheringMaterial.SetFloat(DitherThreshold, dithering.ditherThreshold.value);
                ditheringMaterial.SetFloat(DitherStrength, dithering.ditherStrength.value);
                ditheringMaterial.SetFloat(DitherScale, dithering.ditherScale.value);
            }

            TextureHandle source = resourceData.activeColorTexture;
            TextureDesc desc = renderGraph.GetTextureDesc(source);
            desc.name = "_TempTargetDithering";
            desc.clearBuffer = false;
            desc.filterMode = FilterMode.Point;
            TextureHandle destination = renderGraph.CreateTexture(desc);

            RenderGraphUtils.BlitMaterialParameters blitParams =
                new RenderGraphUtils.BlitMaterialParameters(source, destination, ditheringMaterial, 0);
            renderGraph.AddBlitPass(blitParams, k_RenderTag);

            resourceData.cameraColor = destination;
        }
    }
}
