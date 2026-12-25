// Canyon Rex Dash — palette-driven gradient skybox with a soft sun/moon disc and twinkling stars.
Shader "CanyonRexDash/GradientSky"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.31, 0.66, 0.88, 1)
        _HorizonColor ("Horizon", Color) = (1, 0.88, 0.66, 1)
        _BottomColor ("Below Horizon", Color) = (0.95, 0.76, 0.48, 1)
        _HorizonSharpness ("Horizon Sharpness", Range(0.5, 8)) = 2.2
        _SunDirection ("Sun Disc Direction", Vector) = (0.35, 0.28, 1, 0)
        _SunColor ("Sun Disc Colour", Color) = (1, 0.95, 0.8, 1)
        _SunSize ("Sun Size (1 - cos radius)", Range(0.0001, 0.02)) = 0.0012
        _SunGlow ("Sun Glow", Range(0, 2)) = 0.45
        _StarIntensity ("Stars", Range(0, 2)) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _HorizonColor;
                half4 _BottomColor;
                half _HorizonSharpness;
                float4 _SunDirection;
                half4 _SunColor;
                half _SunSize;
                half _SunGlow;
                half _StarIntensity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.dir = input.positionOS.xyz;
                return o;
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half up = saturate(d.y);
                half3 sky = lerp(_HorizonColor.rgb, _TopColor.rgb, 1.0h - pow(1.0h - up, _HorizonSharpness));
                half below = saturate(-d.y * 6.0h);
                half3 color = lerp(sky, _BottomColor.rgb, below);

                // Sun / moon disc with a soft halo.
                float3 sunDir = normalize(_SunDirection.xyz);
                half s = dot(d, sunDir);
                half disc = smoothstep(1.0h - _SunSize, 1.0h - _SunSize * 0.7h, s);
                half glow = pow(saturate(s), 96.0h) * _SunGlow + pow(saturate(s), 10.0h) * _SunGlow * 0.08h;
                color += _SunColor.rgb * (disc + glow);

                // Stars: hashed cells, only above the horizon, fading towards it.
                if (_StarIntensity > 0.001h)
                {
                    float3 cell = floor(d * 220.0);
                    half star = step(0.9965h, Hash(cell));
                    half twinkle = 0.6h + 0.4h * sin(_Time.y * (2.0 + Hash(cell + 7.0) * 4.0) + Hash(cell) * 40.0);
                    color += star * twinkle * _StarIntensity * smoothstep(0.05h, 0.35h, up);
                }
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
