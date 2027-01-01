// Zemindeki su (DESIGN.md bölüm 22): koyu, ayna gibi, düzensiz kenarlı. Kaplama köşelerden (uv.x) ve gürültüden gelir;
// uv.y kenarın yumuşaklığıdır (birikinti 0, film 1). Lamba ve fenerin parlaması gerçek ışıklardan; yansıma ekran
// uzayından (SSR) ya da düzlemsel dokudan (_WaterPlanar) gelir.
Shader "ProjectProceduralPlaytime/Water"
{
    Properties
    {
        _BaseColor("Renk", Color) = (0.05, 0.055, 0.06, 1)
        _Smoothness("Pürüzsüzlük", Range(0, 1)) = 0.93
        _Reflection("Yansıma: dik ve yatık bakışta", Vector) = (0.18, 0.85, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "AlphaTest+20" }

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Smoothness;
            half4 _Reflection;
        CBUFFER_END

        struct Attributes
        {
            float3 positionOS : POSITION;
            float2 uv : TEXCOORD0;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float2 uv : TEXCOORD1;
        };

        Varyings Vert(Attributes v)
        {
            Varyings o;
            o.positionWS = TransformObjectToWorld(v.positionOS);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.uv = v.uv;
            return o;
        }

        float Hash(float2 p)
        {
            p = frac(p * float2(0.1031, 0.1030));
            p += dot(p, p.yx + 33.33);
            return frac((p.x + p.y) * p.x);
        }

        float Noise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
        }

        // 0: kuru, 1: su. Kenar köşe payının içinde kalır: su çokgenin dışına çıkmaz.
        half Coverage(Varyings i)
        {
            float2 p = i.positionWS.xz;
            float n = 0.6 * Noise(p * 3.1) + 0.4 * Noise(p * 9.7);
            float wet = i.uv.x + (n - 0.5) * 0.34;
            return smoothstep(0.24, lerp(0.29, 0.95, i.uv.y), wet);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite On
            Offset -1, -1
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #define _SPECULAR_SETUP 1
            #define _ENVIRONMENTREFLECTIONS_OFF 1
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half4 Frag(Varyings i) : SV_Target
            {
                half alpha = Coverage(i);
                clip(alpha - 0.01);

                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.positionCS = i.positionCS;
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);

                // Çok hafif dalga: parlama tam nokta olmasın.
                float2 w = float2(Noise(i.positionWS.xz * 2.3 + 11.0), Noise(i.positionWS.xz * 2.3 + 47.0)) - 0.5;
                input.normalWS = normalize(float3(w.x * 0.02, 1.0, w.y * 0.02));
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = 1;
                input.fogCoord = InitializeInputDataFog(float4(i.positionWS, 1.0), ComputeFogFactor(i.positionCS.z));

                SurfaceData s = (SurfaceData)0;
                s.albedo = _BaseColor.rgb;
                s.specular = 0.04;
                s.smoothness = _Smoothness;
                s.occlusion = 0; // Dolaylı ışık yok: yansıma aşağıda eklenir.
                s.alpha = 1;
                half3 color = UniversalFragmentPBR(input, s).rgb;

                half grazing = pow(1.0 - saturate(dot(input.normalWS, input.viewDirectionWS)), 3.0);
                half strength = lerp(_Reflection.x, _Reflection.y, grazing);
                half4 mirror = GetScreenSpaceReflection(input.normalizedScreenSpaceUV, i.positionWS, 1.0 - _Smoothness);
                color += (mirror.rgb * mirror.a + SampleSH(half3(0, 0.3, 0)) * (1.0 - mirror.a)) * strength;
                color = MixFog(color, input.fogCoord);
                return half4(color, alpha * lerp(0.84, 1.0, grazing)); // Dik bakışta zemin hafifçe görünür.
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half Frag(Varyings i) : SV_Target
            {
                clip(Coverage(i) - 0.5);
                return i.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                clip(Coverage(i) - 0.5);
                return half4(0, 1, 0, _Smoothness); // Pürüzsüzlük SSR içindir.
            }
            ENDHLSL
        }
    }
}
