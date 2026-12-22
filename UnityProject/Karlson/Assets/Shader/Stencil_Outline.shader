Shader "Stencil/Outline"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,0,1)
        _Thickness ("Thickness (pixels)", Float) = 7
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Name "MASK"
            Cull Off
            ColorMask 0
            ZWrite Off
            ZTest LEqual
            Stencil { Ref 1 Comp Always Pass Replace }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 vert(float4 vertex : POSITION) : SV_POSITION
            {
                return UnityObjectToClipPos(vertex);
            }
            fixed4 frag() : SV_Target { return 0; }
            ENDCG
        }
        Pass
        {
            Name "OUTLINE"
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 1 Comp NotEqual Pass Keep }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Thickness;
            fixed4 _Color;
            float4 vert(appdata_base v) : SV_POSITION
            {
                float4 p = UnityObjectToClipPos(v.vertex);
                float2 n = mul((float3x3)UNITY_MATRIX_IT_MV, v.normal).xy;
                n.y *= _ProjectionParams.x;
                n *= rsqrt(max(dot(n, n), 0.000001));
                p.xy += n * (2.0 * _Thickness / _ScreenParams.xy) * p.w;
                return p;
            }
            fixed4 frag() : SV_Target { return _Color; }
            ENDCG
        }
    }
    Fallback Off
}
