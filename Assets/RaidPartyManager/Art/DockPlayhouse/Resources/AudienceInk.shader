Shader "RaidPartyManager/Auditorium cutout"
{
    Properties
    {
        _MainTex ("Spectator", 2D) = "white" {}
        _Color ("Auditorium light", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Pass
        {
            Cull Off
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST;
            half4 _Color;
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 paint = tex2D(_MainTex, i.uv);
                clip(paint.a - .35);
                return half4(paint.rgb * _Color.rgb, 1);
            }
            ENDCG
        }
    }
}
