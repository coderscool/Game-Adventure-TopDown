Shader "World/Water"
{
    Properties
    {
        _Color ("Color", Color) = (0.16, 0.45, 0.70, 0.72)
        _Glossiness ("Smoothness", Range(0,1)) = 0.85
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        CGPROGRAM
        #pragma surface surf Standard alpha:fade
        #pragma target 3.0

        struct Input
        {
            float3 worldPos;
        };

        fixed4 _Color;
        half _Glossiness;

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float wave = sin(IN.worldPos.x * 0.9 + _Time.y * 1.3) * sin(IN.worldPos.z * 0.8 + _Time.y * 1.1);
            o.Albedo = _Color.rgb + wave * 0.03;
            o.Metallic = 0;
            o.Smoothness = _Glossiness;
            o.Alpha = _Color.a;
        }
        ENDCG
    }
}
