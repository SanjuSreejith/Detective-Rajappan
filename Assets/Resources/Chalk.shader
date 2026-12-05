
Shader "DetectiveRajappan/ChalkNoise"
{
    Properties
    {
        [HDR] _ChalkColor ("Chalk Color", Color) = (1,1,1,1)
        _NoiseScale ("Noise Scale", Range(1,100)) = 35
        _Roughness ("Chalk Roughness", Range(0,1)) = 0.35
        _Opacity ("Opacity", Range(0,1)) = 1
        _GrainStrength ("Grain Strength", Range(0,1)) = 0.5
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "Queue"="Transparent"
            "RenderType"="Transparent"
        }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ChalkColor;
                float _NoiseScale;
                float _Roughness;
                float _Opacity;
                float _GrainStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);

                f = f * f * (3.0 - 2.0 * f);

                float a = Hash(i);
                float b = Hash(i + float2(1,0));
                float c = Hash(i + float2(0,1));
                float d = Hash(i + float2(1,1));

                return lerp(
                    lerp(a,b,f.x),
                    lerp(c,d,f.x),
                    f.y
                );
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;

                OUT.positionHCS =
                    TransformObjectToHClip(IN.positionOS.xyz);

                OUT.uv = IN.uv;
                OUT.color = IN.color;

                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;

                float fineNoise = Noise(uv * _NoiseScale);
                float mediumNoise = Noise(uv * (_NoiseScale * 0.35));

                float grain = lerp(
                    mediumNoise,
                    fineNoise,
                    0.7
                );

                float chalkMask = smoothstep(
                    _Roughness * 0.65,
                    _Roughness * 0.65 + 0.35,
                    grain
                );

                float alpha = lerp(
                    1.0,
                    chalkMask,
                    _GrainStrength
                );

                alpha *= _Opacity * _ChalkColor.a * IN.color.a;

                float3 finalColor =
                    _ChalkColor.rgb * IN.color.rgb;

                return half4(finalColor, alpha);
            }

            ENDHLSL
        }
    }
}
