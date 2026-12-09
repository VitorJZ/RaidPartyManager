Shader "Hidden/RaidPartyManager/StageBroadcastFrame"
{
    Properties { _MainTex ("Stage", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _FrameScale;
            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = (i.uv - 0.5) * _FrameScale.xy + 0.5;
                if (any(uv < 0) || any(uv > 1)) return fixed4(0, 0, 0, 1);
                return tex2D(_MainTex, uv);
            }
            ENDCG
        }
    }
}
