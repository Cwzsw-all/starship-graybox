Shader "Starship/PlanetCloud"
{
    Properties
    {
        _CloudColor ("云色", Color) = (0.82, 0.90, 0.97, 1)
        _NoiseScale ("云噪声频率", Float) = 4.6
        _Seed ("种子", Float) = 0
        _Coverage ("云量", Range(0, 1)) = 0.42
        _Softness ("边缘柔和度", Range(0.01, 0.6)) = 0.22
        _Opacity ("不透明度", Range(0, 1)) = 0.85
        _BandFactor ("纬向拉伸", Float) = 8.0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        ZWrite Off
        Cull Back
        LOD 200

        CGPROGRAM
        #pragma surface surf Lambert alpha:fade
        #pragma target 3.0
        #include "UnityCG.cginc"

        fixed4 _CloudColor;
        float _NoiseScale;
        float _Seed;
        float _Coverage;
        float _Softness;
        float _Opacity;
        float _BandFactor;

        struct Input
        {
            float3 objPos;
        };

        float hash3(float3 p)
        {
            p = frac(p * 0.3183099 + float3(0.21, 0.13, 0.47));
            p *= 17.0;
            return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
        }

        float vnoise(float3 x)
        {
            float3 i = floor(x);
            float3 f = frac(x);
            f = f * f * (3.0 - 2.0 * f);
            float n000 = hash3(i);
            float n100 = hash3(i + float3(1, 0, 0));
            float n010 = hash3(i + float3(0, 1, 0));
            float n110 = hash3(i + float3(1, 1, 0));
            float n001 = hash3(i + float3(0, 0, 1));
            float n101 = hash3(i + float3(1, 0, 1));
            float n011 = hash3(i + float3(0, 1, 1));
            float n111 = hash3(i + float3(1, 1, 1));
            float nx00 = lerp(n000, n100, f.x);
            float nx10 = lerp(n010, n110, f.x);
            float nx01 = lerp(n001, n101, f.x);
            float nx11 = lerp(n011, n111, f.x);
            return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
        }

        float fbm(float3 p)
        {
            float a = 0.5;
            float s = 0.0;
            for (int k = 0; k < 4; k++)
            {
                s += a * vnoise(p);
                p = p * 2.07 + 2.13;
                a *= 0.5;
            }
            return s;
        }

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.objPos = v.vertex.xyz;
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            float3 dir = normalize(IN.objPos);
            float3 p = dir * _NoiseScale + _Seed;
            float n = fbm(p + fbm(p * 0.55) * 0.45);
            float band = 0.5 + 0.5 * sin(dir.y * _BandFactor + n * 2.4 + _Seed);
            float density = saturate((n - 0.46) * 2.6 + band * 0.18 + 0.5);
            float alpha = smoothstep(_Coverage, _Coverage + _Softness, density) * _Opacity;

            // 云层基本自发光：球壳法线在背光侧会让云变暗、像罩了层灰纱，
            // 改成弱漫反射 + 主体自发光，云只提亮不压暗
            o.Albedo = _CloudColor.rgb * 0.30;
            o.Alpha = alpha;
            o.Gloss = 0.0;
            o.Specular = 0.0;
            o.Emission = _CloudColor.rgb * 0.58;
        }
        ENDCG
    }

    FallBack "Transparent/Diffuse"
}
