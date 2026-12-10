Shader "PostEffect/Dithering"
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
            Name "PSXDithering"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            uint _PatternIndex;
            float _DitherThreshold;
            float _DitherStrength;
            float _DitherScale;

            float4x4 GetDitherPattern(uint index)
            {
                if (index == 0)
                {
                    return float4x4(
                        0, 1, 0, 1,
                        1, 0, 1, 0,
                        0, 1, 0, 1,
                        1, 0, 1, 0
                    );
                }
                else if (index == 1)
                {
                    return float4x4(
                        0.23, 0.20, 0.60, 0.20,
                        0.20, 0.43, 0.20, 0.77,
                        0.88, 0.20, 0.87, 0.20,
                        0.20, 0.46, 0.20, 0.00
                    );
                }
                else if (index == 2)
                {
                    return float4x4(
                        0.06, 0.56, 0.19, 0.69,
                        0.81, 0.31, 0.94, 0.44,
                        0.25, 0.75, 0.12, 0.62,
                        1.00, 0.50, 0.88, 0.38
                    );
                }
                else
                {
                    return float4x4(
                        1, 0, 0, 1,
                        0, 1, 1, 0,
                        0, 1, 1, 0,
                        1, 0, 0, 1
                    );
                }
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                half4 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);

                float scale = max(1.0, _DitherScale);
                uint2 ditherCoord = (uint2)((uv * _ScreenParams.xy) / scale);
                uint x = ditherCoord.x % 4;
                uint y = ditherCoord.y % 4;

                float4x4 pattern = GetDitherPattern(_PatternIndex);
                float lum = dot(col.rgb, float3(0.299, 0.587, 0.114));
                float ditherMask = step(pattern[x][y], lum * max(0.1, _DitherThreshold));

                half3 dithered = col.rgb * lerp(0.75h, 1.05h, (half)ditherMask);
                col.rgb = lerp(col.rgb, dithered, saturate((half)_DitherStrength));
                return col;
            }
            ENDHLSL
        }
    }
}
