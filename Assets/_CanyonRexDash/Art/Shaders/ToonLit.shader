// Canyon Rex Dash — stylised 2-band toon lighting for every opaque object in the game.
// Lit side = albedo × sun colour; shadow side = albedo × palette shadow tint (never black).
// Ambient bounce, rim light and shadow colour come from global properties set by
// EnvironmentDirector, so the whole frame re-lights consistently for morning/sunset/night.
// SRP Batcher compatible; supports main-light shadows, distance fog and GPU instancing.
Shader "CanyonRexDash/ToonLit"
{
    Properties
    {
        _BaseColor ("Base Colour", Color) = (1, 1, 1, 1)
        _BaseMap ("Base Map", 2D) = "white" {}
        [Toggle] _UseVertexColor ("Multiply Vertex Colour", Float) = 0
        _BandThreshold ("Band Threshold", Range(-1, 1)) = 0.05
        _BandSoftness ("Band Softness", Range(0.001, 0.5)) = 0.06
        _ShadowStrength ("Shadow Strength", Range(0, 1)) = 1
        _RimStrength ("Rim Strength", Range(0, 2)) = 0.35
        _RimPower ("Rim Power", Range(0.5, 8)) = 3
        _Gloss ("Toon Specular", Range(0, 1)) = 0
        [HDR] _EmissionColor ("Emission (masked by base map alpha)", Color) = (0, 0, 0, 0)
        _VertexEmission ("Vertex Emission Boost (UV1.x)", Range(0, 8)) = 3
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "CurvedWorld.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _UseVertexColor;
            half _BandThreshold;
            half _BandSoftness;
            half _ShadowStrength;
            half _RimStrength;
            half _RimPower;
            half _Gloss;
            half4 _EmissionColor;
            half _VertexEmission;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        ENDHLSL

        Pass
        {
            Name "ToonForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"

            // Globals (EnvironmentDirector).
            half4 _CRD_ShadowColor;   // multiplier for the unlit side
            half4 _CRD_AmbientSky;    // additive bounce from above
            half4 _CRD_AmbientGround; // additive bounce from below
            half4 _CRD_RimColor;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float2 uv1        : TEXCOORD1; // x = self-illumination (lava, embers)
                half4 color       : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS    : TEXCOORD2;
                half4 color       : TEXCOORD3;
                half emissive     : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 positionWS = CRD_BendWorld(TransformObjectToWorld(input.positionOS.xyz));
                o.positionCS = TransformWorldToHClip(positionWS);
                o.positionWS = positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.color = lerp(half4(1, 1, 1, 1), input.color, _UseVertexColor);
                o.emissive = saturate(input.uv1.x);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                // Vertex alpha = how much of the base map applies (lets one environment material
                // texture the ground while leaving vertex-coloured scenery untextured).
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half3 texel = tex.rgb;
                half3 albedo = lerp(half3(1, 1, 1), texel, i.color.a) * _BaseColor.rgb * i.color.rgb;
                half3 n = normalize(i.normalWS);
                half3 v = normalize(GetWorldSpaceViewDir(i.positionWS));

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half ndl = dot(n, sun.direction);
                half shadow = lerp(1.0h, sun.shadowAttenuation, _ShadowStrength);
                // Cast shadows feed the band input, so they band like self-shadowing.
                half lightTerm = min(ndl, shadow * 2.0h - 1.0h);
                half band = smoothstep(_BandThreshold - _BandSoftness, _BandThreshold + _BandSoftness, lightTerm);

                half3 ambient = lerp(_CRD_AmbientGround.rgb, _CRD_AmbientSky.rgb, n.y * 0.5h + 0.5h);
                half3 shadowSide = albedo * _CRD_ShadowColor.rgb;
                half3 litSide = albedo * sun.color;
                half3 color = lerp(shadowSide, litSide, band) + albedo * ambient;

                // Toon specular highlight (small, hard) for glossy bits like eyes.
                half3 h = normalize(sun.direction + v);
                half spec = smoothstep(0.92h, 0.94h, dot(n, h)) * _Gloss * band;
                color += sun.color * spec;

                // Warm rim, strongest on the sun-facing side.
                half rim = pow(saturate(1.0h - dot(n, v)), _RimPower) * _RimStrength;
                rim *= saturate(ndl + 0.6h);
                color += _CRD_RimColor.rgb * rim;

                // Self-illumination: per-vertex (UV1.x) and a base-map-alpha mask (lava cracks).
                color += albedo * (i.emissive * _VertexEmission);
                color += _EmissionColor.rgb * (1.0h - tex.a) * i.color.a;

                color = BlendDistanceFog(color, i.positionCS);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = CRD_BendWorld(TransformObjectToWorld(input.positionOS.xyz));
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                return ApplyShadowClamping(positionCS);
            }

            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 DepthVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformWorldToHClip(CRD_BendWorld(TransformObjectToWorld(input.positionOS.xyz)));
            }

            half DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
