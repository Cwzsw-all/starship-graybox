Shader "Hidden/P2Bloom"
{
    Properties
    {
        _MainTex ("Base", 2D) = "white" {}
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D _BloomTex;
    float _Threshold;
    float _SoftKnee;
    float _Intensity;
    float2 _BlurDir;

    struct v2f
    {
        float4 pos : SV_POSITION;
        float2 uv : TEXCOORD0;
    };

    v2f vert (appdata_img v)
    {
        v2f o;
        o.pos = UnityObjectToClipPos(v.vertex);
        o.uv = v.texcoord;
        return o;
    }

    // 提亮阈值 + 软膝，只留下发光的部分
    float4 fragPrefilter (v2f i) : SV_Target
    {
        float4 c = tex2D(_MainTex, i.uv);
        float br = max(c.r, max(c.g, c.b));
        float knee = _Threshold * _SoftKnee + 1e-5;
        float soft = clamp(br - _Threshold + knee, 0.0, 2.0 * knee);
        soft = soft * soft / (4.0 * knee + 1e-5);
        float contrib = max(soft, br - _Threshold) / max(br, 1e-5);
        return c * contrib;
    }

    // 可分离高斯模糊（5 抽样）
    float4 fragBlur (v2f i) : SV_Target
    {
        float2 d = _BlurDir * _MainTex_TexelSize.xy;
        float4 s = tex2D(_MainTex, i.uv) * 0.227;
        s += tex2D(_MainTex, i.uv + d * 1.3846) * 0.316;
        s += tex2D(_MainTex, i.uv - d * 1.3846) * 0.316;
        s += tex2D(_MainTex, i.uv + d * 3.2308) * 0.070;
        s += tex2D(_MainTex, i.uv - d * 3.2308) * 0.070;
        return s;
    }

    // 原图 + 泛光
    float4 fragComposite (v2f i) : SV_Target
    {
        float4 src = tex2D(_MainTex, i.uv);
        float4 bloom = tex2D(_BloomTex, i.uv) * _Intensity;
        return src + bloom;
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragPrefilter
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBlur
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragComposite
            ENDCG
        }
    }
    Fallback Off
}
