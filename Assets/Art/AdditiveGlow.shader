Shader "GameJam/AdditiveGlow"
{
    // 炉口发光：圆形、边缘渐隐、加法混合。颜色和亮度由材质参数控制。
    Properties
    {
        _GlowColor ("Glow Color", Color) = (1, 0.604, 0.235, 1)
        _Intensity ("Intensity", Range(0, 2)) = 0.8
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Blend One One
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
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _GlowColor;
                float  _Intensity;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 c = IN.uv - 0.5;
                float d = length(c) * 2.0;
                float a = saturate(1.0 - d);
                a = a * a * (3.0 - 2.0 * a);
                return half4(_GlowColor.rgb * a * _Intensity, 1.0);
            }
            ENDHLSL
        }
    }
}
