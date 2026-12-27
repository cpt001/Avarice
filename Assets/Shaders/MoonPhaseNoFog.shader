// Avarice: the moon's disc, lit by the SUN's direction so the phases (crescent, half, full)
// happen automatically from where the moon sits relative to the sun. Ignores fog, so the
// moon stays visible above the night fog. Clamped and NaN-guarded like StarsNoFog.
//
// Needs one line in CelestialController.LateUpdate:
//     Shader.SetGlobalVector("_SunDir", -sunLight.transform.forward);
Shader "Avarice/MoonPhaseNoFog"
{
    Properties
    {
        _BaseMap ("Moon Texture", 2D) = "white" {}
        _Brightness ("Brightness", Range(0, 2)) = 1
        _Earthshine ("Earthshine (dark side glow)", Range(0, 0.2)) = 0.03
        _Softness ("Terminator Softness", Range(0.001, 0.5)) = 0.08
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half _Brightness;
            half _Earthshine;
            half _Softness;
        CBUFFER_END

        float3 _SunDir;   // global, set from script (direction TOWARDS the sun)
        ENDHLSL

        // Main colour pass
        Pass
        {
            Name "MoonUnlit"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD0;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                // Safe sun direction: if the script hasn't set it yet, light from above instead of producing NaN.
                float3 sunDir = _SunDir;
                sunDir = dot(sunDir, sunDir) > 1e-6 ? normalize(sunDir) : float3(0, 1, 0);

                float3 n = normalize(i.normalWS);
                float ndl = dot(n, sunDir);                             // -1 facing away .. 1 facing the sun
                float lit = smoothstep(-_Softness, _Softness, ndl);     // soft day/night line on the moon
                float light = max(lit, _Earthshine);                    // dark side keeps a faint glow

                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half3 c = saturate(tex * light * _Brightness);          // no HDR, no fog
                if (any(isnan(c)) || any(isinf(c))) c = 0;
                return half4(c, 1);
            }
            ENDHLSL
        }

        // Depth-only pass, so URP's depth prepass / depth priming still sees the moon.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex depthVert
            #pragma fragment depthFrag

            struct DAttributes { float4 positionOS : POSITION; };
            struct DVaryings   { float4 positionCS : SV_POSITION; };

            DVaryings depthVert (DAttributes v)
            {
                DVaryings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half depthFrag (DVaryings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
