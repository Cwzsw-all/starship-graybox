Shader "Starship/PlanetRing"
{
    Properties
    {
        _RingColor ("环色", Color) = (0.85, 0.78, 0.66, 1)
        _Opacity ("不透明度", Range(0, 1)) = 0.85
        _BandFreq ("条带频率", Float) = 46
        _Seed ("种子", Float) = 0
        _SoftEdge ("内外缘柔和度", Range(0, 0.5)) = 0.10
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            fixed4 _RingColor;
            float _Opacity;
            float _BandFreq;
            float _Seed;
            float _SoftEdge;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float hash1(float x)
            {
                return frac(sin(x * 127.1 + _Seed * 13.7) * 43758.5453);
            }

            float noise1(float x)
            {
                float i = floor(x);
                float f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(hash1(i), hash1(i + 1.0), f);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = saturate(i.uv.x);
                float bands = noise1(t * _BandFreq) * 0.55 + noise1(t * _BandFreq * 2.3) * 0.30;

                // 疏密交替的环缝
                float gaps = smoothstep(0.42, 0.58, noise1(t * _BandFreq * 0.6 + 3.1));

                float edge = smoothstep(0.0, _SoftEdge, t) * smoothstep(1.0, 1.0 - _SoftEdge, t);
                float alpha = saturate((0.35 + bands) * gaps * edge) * _Opacity;

                float3 col = _RingColor.rgb * (0.85 + bands * 0.35);
                return fixed4(col, alpha);
            }
            ENDCG
        }
    }

    FallBack Off
}
