Shader "Shopping Cart/Double Sided Cutout"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _OpacityMap ("Opacity Mask", 2D) = "white" {}
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        _Smoothness ("Smoothness", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" }
        Cull Off

        CGPROGRAM
        #pragma target 3.0
        #pragma surface Surf Standard alphatest:_Cutoff addshadow

        sampler2D _MainTex;
        sampler2D _OpacityMap;
        half _Smoothness;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv_OpacityMap;
            float facing : VFACE;
        };

        void Surf(Input input, inout SurfaceOutputStandard output)
        {
            output.Albedo = tex2D(_MainTex, input.uv_MainTex).rgb;
            output.Alpha = tex2D(_OpacityMap, input.uv_OpacityMap).r;
            output.Normal = half3(0, 0, input.facing >= 0 ? 1 : -1);
            output.Smoothness = _Smoothness;
        }
        ENDCG
    }
    FallBack Off
}
