Shader "Dungeonbound/Dungeon Entrance"
{
    Properties
    {
        [HideInInspector] _Opening("Opening", Vector) = (1.65, 2.08, 0.15, 0)
        [HideInInspector] _PlaneSize("Plane Size", Vector) = (5.2, 4.9, -0.14, 0)
        [HideInInspector] _GlowTint("Glow Tint", Vector) = (1, 1, 1, 1)
        [HideInInspector] _OpenAmount("Open Amount", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Opening;
                float4 _PlaneSize;
                float4 _GlowTint;
                float _OpenAmount;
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

            float Hash(float2 cell)
            {
                return frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
            }

            float Sparks(float2 position, float time, float columns)
            {
                float2 grid = position * columns;
                float column = floor(grid.x);
                grid.y -= time * (0.32 + Hash(float2(column, 5)) * 0.8);
                float2 cell = floor(grid);
                float2 offset = float2(Hash(cell), Hash(cell.yx + 4.1)) * 0.48 + 0.26;
                float2 p = frac(grid) - offset;
                float blink = 0.55 + 0.45 * sin(time * 2.4 + offset.x * 29.0);
                return (1 - smoothstep(0.02, 0.105, length(p * float2(1.0, 0.65))))
                    * step(0.72, Hash(cell + 8.3)) * blink;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float time = _Time.y;
                float2 p = float2((input.uv.x - 0.5) * _PlaneSize.x, input.uv.y * _PlaneSize.y + _PlaneSize.z);
                float edge = max(length(float2(p.x, max(p.y - _Opening.y, 0))) - _Opening.x, _Opening.z - p.y);
                float aa = max(fwidth(edge), 0.005);
                float fill = 1 - smoothstep(-aa, aa, edge);
                float2 centered = (p - float2(0, 1.94)) * float2(0.73, 0.56);
                float radius = length(centered);
                float angle = atan2(centered.y, centered.x + 0.0001);

                // Curved ribbons stream into the dark center as the outer rim flickers.
                float twist = angle * 3 + radius * 15 - time * 2.25;
                float wave = sin(twist + 0.62 * sin(angle * 4 - radius * 5 + time * 1.1));
                float ribbon = smoothstep(0.15, 1, wave);
                float thread = smoothstep(0.76, 1, sin(twist * 2 - radius * 9 + time * 0.7));
                float inner = smoothstep(0.09, 0.55, radius);
                float2 hazeUV = centered + float2(sin(time * 0.45), cos(time * 0.37)) * 0.26;
                float haze = 0.5 + 0.5 * sin(hazeUV.x * 7 + hazeUV.y * 4 + 1.4 * sin(hazeUV.y * 7));
                float3 color = lerp(float3(0.014, 0.009, 0.062), float3(0.057, 0.034, 0.21), haze * inner);
                color += float3(0.039, 0.16, 0.42) * ribbon * inner;
                color += float3(0.045, 0.32, 0.52) * thread * ribbon * inner;
                color += float3(0.15, 0.38, 0.74) * exp(-radius * 6) * (0.7 + 0.3 * sin(time * 2.6));

                float pulse = 0.72 + 0.28 * sin(angle * 11 - time * 3.2 + p.y * 3);
                float rim = 1 - smoothstep(0.025, 0.10 + aa, abs(edge + 0.034));
                float aura = exp(-abs(edge) * 7.7) * (1 - smoothstep(0.04, 0.5, edge));
                float motes = Sparks(p, time, 5.2) + Sparks(p + 0.8, time * 0.7, 3.1) * 0.55;
                float3 light = float3(0.14, 0.48, 1.0);
                float floorFade = smoothstep(-0.04, 0.14, p.y);
                float3 glow = (light * (rim * (0.73 + 0.36 * pulse) + aura * 0.32)
                    + float3(0.42, 0.81, 1.15) * motes * saturate(fill + aura)) * floorFade;
                float reveal = 1 - smoothstep(_OpenAmount * 2.9 - 0.16, _OpenAmount * 2.9, radius);
                return half4((color * fill + glow) * _GlowTint.rgb, saturate(fill + aura * 0.16) * floorFade) * reveal;
            }
            ENDHLSL
        }
    }
}
