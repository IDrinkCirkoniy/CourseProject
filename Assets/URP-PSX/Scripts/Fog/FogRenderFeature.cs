using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace PSX
{
    public class FogRenderFeature : ScriptableRendererFeature
    {
        FogPass fogPass;

        public override void Create()
        {
            fogPass = new FogPass(RenderPassEvent.BeforeRenderingPostProcessing);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (fogPass != null)
            {
                renderer.EnqueuePass(fogPass);
            }
        }
    }

    public class FogPass : ScriptableRenderPass
    {
        private static readonly string shaderPath = "PostEffect/Fog";
        private static readonly string k_RenderTag = "Render Fog Effects";

        private static readonly int FogDensity = Shader.PropertyToID("_FogDensity");
        private static readonly int FogDistance = Shader.PropertyToID("_FogDistance");
        private static readonly int FogColor = Shader.PropertyToID("_FogColor");
        private static readonly int AmbientColor = Shader.PropertyToID("_AmbientColor");
        private static readonly int FogNear = Shader.PropertyToID("_FogNear");
        private static readonly int FogFar = Shader.PropertyToID("_FogFar");
        private static readonly int FogAltScale = Shader.PropertyToID("_FogAltScale");
        private static readonly int FogThinning = Shader.PropertyToID("_FogThinning");
        private static readonly int NoiseScale = Shader.PropertyToID("_NoiseScale");
        private static readonly int NoiseStrength = Shader.PropertyToID("_NoiseStrength");

        private Material fogMaterial;

        private class PassData
        {
            public TextureHandle source;
            public TextureHandle destination;
            public Material material;
        }

        public FogPass(RenderPassEvent evt)
        {
            renderPassEvent = evt;
            ConfigureInput(ScriptableRenderPassInput.Depth);
            var shader = Shader.Find(shaderPath);
            if (shader == null)
            {
                Debug.LogError("Shader not found (Fog).");
                return;
            }
            fogMaterial = CoreUtils.CreateEngineMaterial(shader);
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (fogMaterial == null) return;

            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();

            if (!cameraData.postProcessEnabled || resourceData.isActiveTargetBackBuffer) return;

            var stack = VolumeManager.instance.stack;
            Fog fog = stack.GetComponent<Fog>();
            if (fog == null || !fog.IsActive()) return;

            fogMaterial.SetFloat(FogDensity, fog.fogDensity.value);
            fogMaterial.SetFloat(FogDistance, fog.fogDistance.value);
            fogMaterial.SetColor(FogColor, fog.fogColor.value);
            fogMaterial.SetColor(AmbientColor, fog.ambientColor.value);
            fogMaterial.SetFloat(FogNear, fog.fogNear.value);
            fogMaterial.SetFloat(FogFar, fog.fogFar.value);
            fogMaterial.SetFloat(FogAltScale, fog.fogAltScale.value);
            fogMaterial.SetFloat(FogThinning, fog.fogThinning.value);
            fogMaterial.SetFloat(NoiseScale, fog.noiseScale.value);
            fogMaterial.SetFloat(NoiseStrength, fog.noiseStrength.value);

            TextureHandle source = resourceData.activeColorTexture;
            TextureDesc desc = renderGraph.GetTextureDesc(source);
            desc.name = "_TempTargetFog";
            desc.clearBuffer = false;
            desc.filterMode = FilterMode.Point;
            TextureHandle destination = renderGraph.CreateTexture(desc);

            using (var builder = renderGraph.AddUnsafePass<PassData>(k_RenderTag, out var passData))
            {
                passData.source = source;
                passData.destination = destination;
                passData.material = fogMaterial;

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
