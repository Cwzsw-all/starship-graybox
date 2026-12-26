Shader "Starship/PlanetAtmosphere"
{
    Properties
    {
        _AtmoColor ("大气色", Color) = (0.42, 0.76, 1.0, 1)
        _RimPower ("边缘指数", Range(1, 6)) = 3.2
        _Intensity ("强度", Range(0, 4)) = 1.6
        _SunBoost ("向阳增亮", Range(0, 3)) = 1.2
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Back

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            fixed4 _AtmoColor;
            float _RimPower;
            float _Intensity;
            float _SunBoost;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float3 worldNrm : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNrm = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 n = normalize(i.worldNrm);
                float rim = pow(saturate(1.0 - dot(n, viewDir)), _RimPower);
                float sun = saturate(dot(n, normalize(_WorldSpaceLightPos0.xyz))) * _SunBoost;
                float3 col = _AtmoColor.rgb * rim * _Intensity * (0.35 + sun);
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }

    FallBack Off
}
