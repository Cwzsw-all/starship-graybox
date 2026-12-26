Shader "Starship/PlanetSurface"
{
    Properties
    {
        _DeepColor ("深海", Color) = (0.04, 0.10, 0.22, 1)
        _ShallowColor ("浅海", Color) = (0.10, 0.42, 0.66, 1)
        _LandColor ("陆地", Color) = (0.20, 0.42, 0.30, 1)
        _SandColor ("沙地/高光带", Color) = (0.76, 0.67, 0.45, 1)
        _RockColor ("山地岩灰", Color) = (0.36, 0.34, 0.30, 1)
        _PeakColor ("峰顶积雪", Color) = (0.88, 0.90, 0.92, 1)
        _IceColor ("冰盖", Color) = (0.86, 0.92, 0.96, 1)
        _AtmosphereColor ("边缘光", Color) = (0.42, 0.76, 1.0, 1)
        _NightColor ("夜灯", Color) = (1.0, 0.76, 0.42, 1)
        _LavaColor ("熔岩辉光色", Color) = (1.0, 0.34, 0.10, 1)

        _NoiseScale ("噪声频率", Float) = 3.2
        _Seed ("种子", Float) = 0
        _SeaLevel ("海平面", Range(0, 1)) = 0.55
        _IceAmount ("冰盖强度", Range(0, 1)) = 0.45
        _NightGlow ("夜灯强度", Range(0, 3)) = 0.6
        _LavaGlow ("熔岩辉光强度", Range(0, 4)) = 0
        _RimPower ("边缘锐度", Range(1, 6)) = 3.0
        _BandCount ("条带数量（气态行星）", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 250

        CGPROGRAM
        #pragma surface surf Lambert vertex:vert
        #pragma target 3.0
        #include "UnityCG.cginc"

        fixed4 _DeepColor;
        fixed4 _ShallowColor;
        fixed4 _LandColor;
        fixed4 _SandColor;
        fixed4 _RockColor;
        fixed4 _PeakColor;
        fixed4 _IceColor;
        fixed4 _AtmosphereColor;
        fixed4 _NightColor;

        float _NoiseScale;
        float _Seed;
        float _SeaLevel;
        float _IceAmount;
        float _NightGlow;
        float _LavaGlow;
        fixed4 _LavaColor;
        float _RimPower;
        float _BandCount;

        struct Input
        {
            float3 objPos;
            float3 viewDir;
            float3 worldNrm;
        };

        float hash3(float3 p)
        {
            p = frac(p * 0.3183099 + float3(0.11, 0.23, 0.37));
            p *= 17.0;
            return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
        }

        float vnoise(float3 x)
        {
            float3 i = floor(x);
            float3 f = frac(x);
            f = f * f * (3.0 - 2.0 * f);

            float n000 = hash3(i + float3(0, 0, 0));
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
            float nxy0 = lerp(nx00, nx10, f.y);
            float nxy1 = lerp(nx01, nx11, f.y);
            return lerp(nxy0, nxy1, f.z);
        }

        float fbm(float3 p)
        {
            float a = 0.5;
            float s = 0.0;
            for (int k = 0; k < 4; k++)
            {
                s += a * vnoise(p);
                p = p * 2.03 + 1.71;
                a *= 0.5;
            }
            return s;
        }

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.objPos = v.vertex.xyz;
            o.worldNrm = UnityObjectToWorldNormal(v.normal);
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            float3 dir = normalize(IN.objPos);
            float3 p = dir * _NoiseScale + _Seed;
            float warp = fbm(p * 0.62 + _Seed * 1.7);
            float cont = fbm(p * 0.55 + _Seed * 0.9);
            float det = fbm(p * 2.4);
            float height = saturate(cont * 0.65 + det * 0.35);
            float ridge = 1.0 - abs(2.0 * det - 1.0);

            float3 color;
            float landMask;

            if (_BandCount > 0.1)
            {
                // 气态/冰巨星：纬向条带 + 轻度湍流，不要大陆
                float lat = dir.y;
                float bands = 0.5 + 0.5 * sin((lat * _BandCount + warp * 1.4 + _Seed) * 3.14159);
                float fine = fbm(p * 3.1);
                color = lerp(_ShallowColor, _LandColor, saturate(bands * 0.85 + fine * 0.28));
                color = lerp(color, _SandColor, smoothstep(0.55, 0.85, fine) * 0.45);
                float dark = smoothstep(0.48, 0.52, frac(lat * _BandCount * 0.5 + warp * 0.7 + _Seed));
                color *= lerp(1.0, 0.82, dark);
                landMask = 1.0;
                o.Emission = 0;
            }
            else
            {
                landMask = smoothstep(_SeaLevel - 0.06, _SeaLevel + 0.06, height);
                float seaTone = saturate((height - (_SeaLevel - 0.30)) / 0.30);
                color = lerp(_DeepColor.rgb, _ShallowColor.rgb, seaTone);

                // 陆地分层：低地绿 → 旱土黄 → 高地岩灰 → 峰雪
                float mid = smoothstep(_SeaLevel + 0.10, _SeaLevel + 0.24, height);
                float peak = smoothstep(_SeaLevel + 0.26, _SeaLevel + 0.36, height);
                float3 landCol = _LandColor.rgb;
                landCol = lerp(landCol, _SandColor.rgb, mid * 0.7);
                landCol = lerp(landCol, _RockColor.rgb, peak);
                landCol *= 0.85 + 0.30 * ridge; // 山脊提亮
                float snow = smoothstep(_SeaLevel + 0.30, _SeaLevel + 0.40, height) * (0.4 + 0.6 * ridge);
                landCol = lerp(landCol, _PeakColor.rgb, snow);
                color = lerp(color, landCol, landMask);

                // 极冠 + 高海拔冰
                float polar = smoothstep(0.62, 0.90, abs(dir.y)) * _IceAmount;
                float highIce = smoothstep(0.78, 0.95, height) * _IceAmount * 0.7;
                float iceMask = saturate(polar + highIce);
                color = lerp(color, _IceColor.rgb, iceMask);

                // 夜面城市灯：只在陆地、只在背光面
                float cityNoise = vnoise(dir * 42.0 + _Seed * 3.3);
                float cityMask = step(0.72, cityNoise) * landMask * (1.0 - iceMask);
                float sunFacing = dot(normalize(IN.worldNrm), normalize(_WorldSpaceLightPos0.xyz));
                float nightMask = saturate(-sunFacing * 1.35) * cityMask;
                o.Emission = _NightColor.rgb * (nightMask * _NightGlow);

                // 熔岩裂缝辉光（烬星）：亮面/暗面都在渗光
                if (_LavaGlow > 0.001)
                {
                    float vein = fbm(p * 2.4 + _Seed * 2.1);
                    float crack = saturate(1.0 - abs(vein - 0.52) * 9.5);
                    crack = pow(crack, 2.6);
                    float hot = saturate(crack * 1.4) * (0.35 + 0.65 * saturate(1.0 - landMask * 0.6));
                    o.Emission += _LavaColor.rgb * (hot * _LavaGlow);
                }
            }

            // 边缘散射：迎光侧更强
            float sunFacing2 = dot(normalize(IN.worldNrm), normalize(_WorldSpaceLightPos0.xyz));
            float rim = pow(1.0 - saturate(dot(IN.viewDir, IN.worldNrm)), _RimPower);
            float rimStrength = saturate(sunFacing2 * 1.4 + 0.25);
            o.Emission += _AtmosphereColor.rgb * rim * rimStrength * 0.20;

            o.Albedo = color;
            o.Gloss = 0.08;
            o.Specular = 0.02;
            o.Alpha = 1.0;
        }
        ENDCG
    }

    FallBack "Diffuse"
}
