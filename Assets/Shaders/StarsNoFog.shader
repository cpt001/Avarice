// Avarice: unlit, additive particle shader for the starfield that IGNORES fog,
// so stars stay visible through the night fog (and in planar reflections).
// Uses _BaseMap / _BaseColor like URP's own shaders, so the CelestialController
// fade (alpha of _BaseColor) keeps working unchanged.
Shader "Avarice/StarsNoFog"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Color (alpha = fade)", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "StarsUnlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One      // additive, scaled by alpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;   // particle UVs, incl. Texture Sheet Animation frames
                half4  color      : COLOR;       // particle colour (Start Color, Color over Lifetime)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.color = v.color;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half4 c = tex * i.color * _BaseColor;   // deliberately no MixFog()

                // Stars never need HDR: clamp to 0..1 and kill NaN/Inf, so a bad pixel
                // can never be blown up into a screen-wide flash by Bloom.
                c = saturate(c);
                if (any(isnan(c)) || any(isinf(c))) c = 0;
                return c;
            }
            ENDHLSL
        }
    }
}