// Realistic character shading: soft wrapped light, cloth/fur sheen and a subtle highlight.
// Vertex alpha = how much of the base map (front photo projection) applies.
Shader "CanyonRexDash/SheruReal"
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
        _Whiten ("Whiten Pale Cloth And Fur", Range(0, 1)) = 0
        _Suit ("Dark Suit", Range(0, 1)) = 0
        [NoScaleOffset] _SuitMap ("Suit Mask (R cloth, G satin, B shirt front)", 2D) = "black" {}
        _SuitColor ("Suit Colour", Color) = (0.17, 0.175, 0.2, 1)
        _SuitShine ("Suit Shine", Range(0, 2)) = 0
        [HDR] _PowerGlow ("Power-Up Light (edges)", Color) = (0, 0, 0, 0)
        _MaxOut ("Brightest Output", Range(0.5, 2)) = 1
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
            float _Whiten;
            float _MaxOut;
            float _Suit;
            float4 _SuitColor;
            float _SuitShine;
            half4 _PowerGlow;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_SuitMap);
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
                float2 uv1        : TEXCOORD1; // x = fur (0 cloth … 1 mane and face), y = forearm and hand
                half4 color       : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 color      : TEXCOORD3;
                half2 fur         : TEXCOORD4;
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
                o.fur = saturate(input.uv1);
                return o;
            }

            // Full precision throughout: some phone GPUs produced invalid pixels here in half precision,
            // and bloom spreads a single one of those into a glare.
            float3 Unit(float3 a) { return a * rsqrt(max(dot(a, a), 1e-8)); }

            float4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float4 tint = saturate((float4)i.color);
                // Vertex alpha = how much of the base map (front photo projection) applies.
                float3 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                float3 albedo = lerp(float3(1, 1, 1), texel, tint.a) * _BaseColor.rgb * tint.rgb;
                // Pale, colourless areas (suit, mane, fur) go to clean white; eyes, gold and shoes keep their colour.
                float hi = max(albedo.r, max(albedo.g, albedo.b)), lo = min(albedo.r, min(albedo.g, albedo.b));
                float pale = _Whiten * smoothstep(lerp(0.23, 0.07, i.fur.x), lerp(0.52, 0.24, i.fur.x), hi) * (1.0 - smoothstep(0.16, 0.4, (hi - lo) / max(hi, 1e-3)));
                float3 deep = lerp(float3(0.6, 0.597, 0.591), float3(0.84, 0.64, 0.40), i.fur.x); // fur shades to honey, cloth to grey
                albedo = lerp(albedo, lerp(deep, float3(1.0, 0.995, 0.985), smoothstep(lerp(0.3, 0.05, i.fur.x), lerp(0.8, 0.74, i.fur.x), hi)), pale);
                // Dark suit: recolours only the cloth. Shirt, chain, hands, face and mane keep their look.
                float3 suit = SAMPLE_TEXTURE2D(_SuitMap, sampler_BaseMap, i.uv).rgb;
                float worn = _Suit * (1.0 - smoothstep(0.35, 0.8, i.fur.x)) * max(suit.r, 1.0 - i.fur.y) * (1.0 - suit.b * smoothstep(0.15, 0.5, tint.a));
                float cloth = worn * lerp(1.0, smoothstep(0.2, 0.42, hi), saturate(tint.a * 3.0));
                float weave = smoothstep(0.55, 0.97, hi); // seams, buttons and folds stay readable
                albedo = lerp(albedo, _SuitColor.rgb * lerp(0.3, 1.0, weave) * (1.0 + 0.7 * suit.g), cloth);
                pale *= 1.0 - cloth;
                albedo = lerp(albedo, min(albedo, _SuitColor.rgb), worn - cloth); // folds that are dark in the photo stay dark, not whitened
                float3 n = Unit(i.normalWS);
                float3 v = Unit(GetWorldSpaceViewDir(i.positionWS));

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 l = sun.direction;
                float ndl = dot(n, l);
                float wrapped = saturate((ndl + 0.3) / 1.3);
                float lit = wrapped * wrapped * lerp(1.0, saturate((float)sun.shadowAttenuation), _ShadowStrength * saturate(ndl * 4.0 + 0.5));
                float3 ambient = lerp(_CRD_AmbientGround.rgb, _CRD_AmbientSky.rgb, saturate(n.y * 0.5 + 0.5));
                ambient = lerp(ambient, dot(ambient, float3(0.3, 0.59, 0.11)) * float3(1.1, 1.0, 0.86), 0.8 * i.fur.x * pale); // keeps coloured light off the fur
                // White cloth takes less of the scene's colour cast and has lighter shadows.
                float3 sunColor = lerp((float3)sun.color, dot(sun.color, float3(0.3, 0.59, 0.11)).xxx, 0.7 * pale);
                float3 shade = lerp(_CRD_ShadowColor.rgb * 0.8, sunColor * lerp(float3(0.5, 0.5, 0.5), float3(0.72, 0.60, 0.46), i.fur.x), lerp(0.7, 0.95, i.fur.x) * pale);
                float3 color = albedo * (lerp(shade, sunColor, lit) + ambient) * (1.0 + 0.5 * pale);

                float spec = pow(max(dot(n, Unit(l + v)), 1e-3), 28.0);
                float edge = 1.0 - saturate(dot(n, v));
                edge *= edge; edge *= edge;
                color += sun.color * (spec * (_Gloss + 0.22 * suit.g * cloth) * lit);
                color += _CRD_RimColor.rgb * (edge * _RimStrength * (0.35 + 0.65 * saturate(ndl + 0.5)));

                float halo = 1.0 - saturate(dot(n, v));
                // Black satin: it mirrors a bright sky above and a strip of street light at the side, strongest at the edges.
                float3 mirror = reflect(-v, n);
                float fresnel = 0.3 + 0.7 * halo * halo;
                float strip = (mirror.y - 0.22) / 0.13;
                float sheen = smoothstep(0.45, 0.95, mirror.y) * 0.5 + exp(-strip * strip) * 0.42;
                float flank = (mirror.x + 0.5) / 0.17, front = (mirror.x - 0.62) / 0.14;
                sheen += (exp(-flank * flank) * 0.42 + exp(-front * front) * 0.34) * smoothstep(-0.6, 0.1, mirror.y); // shop windows down both sides of the street
                float hot = pow(max(dot(n, Unit(l + v)), 1e-3), 70.0);
                color += cloth * _SuitShine * ((sheen * fresnel) * float3(0.86, 0.92, 1.0) + sun.color * (hot * 0.75 + spec * 0.16) * lit);
                float power = saturate(_PowerGlow.r * 1.6); // star power: he turns to gold, brightest at the edges
                float light = dot(color, float3(0.3, 0.59, 0.11));
                float3 metal = lerp(float3(0.1, 0.03, 0.0), float3(0.86, 0.36, 0.015), smoothstep(0.0, 0.9, light)) + float3(1.0, 0.8, 0.35) * (spec * 0.9);
                color = lerp(color, metal, 0.97 * power * (1.0 - 0.4 * i.fur.x)); // the face stays easy to read
                color = lerp(color, _PowerGlow.rgb, saturate(halo * halo) * power);

                color = BlendDistanceFog(color, i.positionCS);
                // Cloth never shines (stays under the bloom threshold), and nothing invalid gets out.
                bool3 valid = (asuint(color) & 0x7fffffffu) < 0x7f800000u;
                color = float3(valid.x ? color.x : 0.0, valid.y ? color.y : 0.0, valid.z ? color.z : 0.0);
                color = max(color, 0.0);
                return float4(color * (_MaxOut / max(_MaxOut, max(color.r, max(color.g, color.b)))), 1);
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
