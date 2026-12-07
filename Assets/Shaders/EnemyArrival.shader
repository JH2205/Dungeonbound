Shader "Dungeonbound/Enemy Arrival"
{
    Properties
    {
        _Tint("Rift Color", Color) = (0.39, 0.60, 1.0, 1)
        [HideInInspector] _Reveal("Reveal", Float) = 0
        [HideInInspector] _Shape("Shape", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+12" "RenderType" = "Transparent" }
        Cull Off
        ZWrite Off
        Blend One One

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Reveal;
                float _Shape;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            float Disc(float radius, float target, float width)
            {
                return 1 - smoothstep(0, width + fwidth(radius), abs(radius - target));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float time = _Reveal;
                float fade = smoothstep(0, .13, time) * (1 - smoothstep(.49, 1, time));
                float2 p = input.uv * 2 - 1;
                float energy;
                if (_Shape < .5)
                {
                    float radius = length(p);
                    float edge = .38 + .47 * smoothstep(0, .38, time);
                    float angle = atan2(p.y, p.x + .0001);
                    float runes = smoothstep(.09, .93, cos(angle * 14 + time * 7));
                    energy = .86 * Disc(radius, edge, .025) + .54 * Disc(radius, edge - .12, .029) * runes;
                    energy += exp(-6 * radius) * .62;
                }
                else
                {
                    float y = input.uv.y;
                    float plume = 1 - smoothstep(.06, .66, abs(p.x) * (1 + .50 * y));
                    float ray = exp(-abs(p.x - .06 * sin(y * 10 - time * 12)) * 14);
                    float rising = pow(saturate(.5 + .5 * sin(y * 29 - time * 21 + p.x * 8)), 6);
                    float heightMask = 1 - smoothstep(.38, 1, y);
                    float flash = exp(-pow((time - .46) * 7, 2));
                    float2 grid = float2(p.x * 5, y * 7 - time * 5);
                    float2 cell = floor(grid);
                    float noise = frac(sin(dot(cell, float2(17.7, 91.3))) * 43758.54);
                    float sparks = 1 - smoothstep(.055, .19, length(frac(grid) - float2(.23 + noise * .5, .55)));
                    energy = (ray * (.33 + .47 * flash) + plume * rising * .34 + sparks * plume * .8) * heightMask;
                }
                return half4(_Tint.rgb * energy * fade, 1);
            }
            ENDHLSL
        }
    }
}
