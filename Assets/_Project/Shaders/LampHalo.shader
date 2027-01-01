// Taşıyıcı ayağın lamba haleleri ve tozu (DESIGN.md bölüm 21): tek çağrı, kameraya dönük, toplamalı. Hale lambanın
// kendisi görünüyorsa görünür (derinlikten birkaç örnek); uzakta en az minPixels yarıçapında kalır; sisle söner.
Shader "ProjectProceduralPlaytime/LampHalo"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "Halo"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Halo
            {
                float3 position;
                float radius;
                float3 color;
                float minPixels; // Eksi: toz; büyütülünce parlaklığı alanla azalır.
            };

            StructuredBuffer<Halo> _Halos;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 color : TEXCOORD1;
            };

            static const float2 Taps[5] = { float2(0, 0), float2(1, 0), float2(-1, 0), float2(0, 1), float2(0, -1) };

            // Lambanın ne kadarı önünde bir şey olmadan görünüyor?
            float Visibility(float4 center, float eyeDepth, float pixels)
            {
                float4 screen = ComputeScreenPos(center);
                float2 uv = screen.xy / screen.w;
                float2 step = clamp(pixels * 0.15, 0.75, 6.0) / _ScaledScreenParams.xy;
                float bias = 0.3 + 0.003 * eyeDepth, seen = 0.0;
                for (int i = 0; i < 5; i++)
                {
                    float2 at = clamp(uv + Taps[i] * step, 0.001, 0.999);
                    float raw = SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, at, 0).r;
                    seen += LinearEyeDepth(raw, _ZBufferParams) + bias >= eyeDepth ? 0.2 : 0.0;
                }

                return seen;
            }

            Varyings Vert(float3 corner : POSITION, uint id : SV_InstanceID)
            {
                Halo halo = _Halos[id];
                Varyings o;
                o.uv = corner.xy;
                o.color = 0;
                float4 center = TransformWorldToHClip(halo.position);
                o.positionCS = float4(2, 2, 2, 1); // Ekran dışı.
                if (center.w < 0.05) return o;

                float pixels = halo.radius * abs(UNITY_MATRIX_P._m11) / center.w * _ScaledScreenParams.y * 0.5;
                float shown = max(pixels, abs(halo.minPixels));
                float share = halo.minPixels < 0.0 ? (pixels * pixels) / (shown * shown) : 1.0;
                float fog = saturate(distance(_WorldSpaceCameraPos, halo.position) * unity_FogParams.z + unity_FogParams.w);
                float strength = share * fog * min(1.0, 18.0 / shown); // Yakında beyaz leke olmasın.
                if (strength <= 0.001) return o;

                strength *= Visibility(center, center.w, shown);
                o.color = halo.color * strength;
                o.positionCS = center;
                o.positionCS.xy += corner.xy * shown * 2.0 / _ScaledScreenParams.xy * center.w;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half r2 = dot(i.uv, i.uv);
                half edge = saturate(1.0 - r2);
                half glow = edge * edge * (0.12 + 0.88 * exp(-9.0 * r2));
                return half4(i.color * glow, 0);
            }
            ENDHLSL
        }
    }
}
