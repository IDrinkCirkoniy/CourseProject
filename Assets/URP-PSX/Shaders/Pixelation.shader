Shader "PostEffect/Pixelation"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            Name "PSXPixelation"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _WidthPixelation;
            float _HeightPixelation;
            float _ColorPrecision;

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float w = max(1.0, _WidthPixelation);
                float h = max(1.0, _HeightPixelation);

                float2 uv = input.texcoord;
                uv.x = (floor(uv.x * w) + 0.5) / w;
                uv.y = (floor(uv.y * h) + 0.5) / h;

                half4 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);

                float prec = max(1.0, _ColorPrecision);
                col.rgb = floor(col.rgb * prec) / prec;
                return col;
            }
            ENDHLSL
        }
    }
}
