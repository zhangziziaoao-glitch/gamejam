Shader "GameJam/HatchOverlay"
{
    // 暗处排线叠加：一层盖在墙和家具上的排线。
    // 排线用世界坐标铺（不随镜头滑动）；透明度 = 该处暗度 × 成团噪声，越暗越密，很暗处再叠一层交叉线。
    // 暗度按「离炉火的距离 + 火势 + 时间」算，不读灯光贴图。地板中间留干净。
    Properties
    {
        _LineColor ("Line Color", Color) = (0.165, 0.114, 0.09, 1)
        _MaxAlpha ("Max Alpha", Range(0, 1)) = 0.45
        _FirePos ("Fire Pos", Vector) = (3, 2, 0, 0)
        _FireRadius ("Fire Radius", Float) = 9.6
        _Darkness ("Darkness", Range(0, 1)) = 0.5
        _LineDensity ("Line Density", Float) = 8
        _CleanRect ("Clean Rect (xy center, zw half size)", Vector) = (0, -0.9, 5.0, 2.2)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _LineColor;
                float  _MaxAlpha;
                float4 _FirePos;
                float  _FireRadius;
                float  _Darkness;
                float  _LineDensity;
                float4 _CleanRect;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(OUT.positionWS);
                return OUT;
            }

            float hash21(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.positionWS.xy;

                // 暗度：离炉火越远越暗
                float dist = distance(p, _FirePos.xy);
                float dark = saturate(dist / max(0.001, _FireRadius));
                dark = saturate(dark * (0.4 + _Darkness * 1.6));

                // 地板中间留干净
                float2 q = abs(p - _CleanRect.xy) / max(float2(0.001, 0.001), _CleanRect.zw);
                float edge = saturate(max(q.x, q.y));
                dark *= smoothstep(0.0, 1.0, edge);

                // 成团噪声：让排线成组出现，而不是均匀铺满
                float clump = valueNoise(p * 0.45);

                // 排线：斜线；很暗处再叠一层交叉线
                float t1 = frac((p.x + p.y) * _LineDensity);
                float line1 = step(0.84, t1);
                float t2 = frac((p.x - p.y) * _LineDensity);
                float line2 = step(0.86, t2) * step(0.70, dark);

                float lines = max(line1, line2);
                float a = saturate(dark * (0.45 + 1.1 * clump)) * lines * _MaxAlpha;

                return half4(_LineColor.rgb, a);
            }
            ENDHLSL
        }
    }
}
