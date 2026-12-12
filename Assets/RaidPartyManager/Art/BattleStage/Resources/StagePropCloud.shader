Shader "RaidPartyManager/Stage Prop Cloud"
{
    Properties
    {
        _TimeOffset ("Flow phase", Float) = 0
        _LampLight ("Footlight warmth", Range(0, 1)) = 0
        _Density ("Cloud body opacity", Range(0, 1)) = 0.95
        _Visibility ("HUD visibility", Range(0, 1)) = 1
        [HideInInspector] _Aspect ("Layer aspect ratio", Float) = 2.4
        [HideInInspector] _LayerIndex ("Depth layer", Float) = 1
        [HideInInspector] _Drift ("Dispersal direction", Float) = 1
        [HideInInspector] _LifeFade ("Wisp opacity", Float) = 1
        [HideInInspector] _LastUpdate ("Last live frame", Float) = -1
        [HideInInspector] _PortalTest ("Portal stencil", Float) = 8
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Stencil { Ref 16 ReadMask 16 Comp [_PortalTest] Pass Keep }
            Cull Back
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "../../Stagecraft/MiniaturePaint.cginc"

            float _TimeOffset, _LampLight, _Density, _Visibility, _LayerIndex, _Drift, _LifeFade, _LastUpdate;
            float _Aspect;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float visibility : TEXCOORD1;
            };

            Varyings vert(appdata_base input)
            {
                // A travelling dock snapshot keeps the last live block as it blows away.
                float stale = _LastUpdate < 0 ? 0 : smoothstep(.08, .30, _Time.y - _LastUpdate);
                float2 local = input.vertex.xy * (1 + stale * float2(.68, .20));
                local += stale * (.43 + .24 * _LayerIndex) * float2(_Drift, .56);

                Varyings output;
                output.position = UnityObjectToClipPos(float4(local, input.vertex.z, 1));
                output.uv = input.texcoord.xy;
                output.visibility = saturate(_Visibility) * (1 - stale);
                return output;
            }

            half4 CottonCloud(float2 p, float aspect, float visibility)
            {
                float t = _Time.y * 1.24 + _TimeOffset;
                if (_LayerIndex > 1.5)
                {
                    // Use the travelling wisp meshes for little four-point glints.
                    float2 ray = abs(p) * float2(aspect * 1.22, 1);
                    float size = .18 + .13 * sin(t * 1.54);
                    float star = 1 - smoothstep(size, size + .16, ray.x + ray.y + 9 * ray.x * ray.y);
                    return half4(MiniatureInk(half3(1,.94,.66)), star * _LifeFade * visibility);
                }

                // Leave a strip of bare deck between stations, even with five items.
                const float width = .83;
                if (_LayerIndex < .5)
                {
                    float2 shadow = float2(p.x / width, (p.y + .32) * 2.1);
                    return half4(.012,.023,.065, .56 * (1 - smoothstep(.04,1,dot(shadow,shadow))) * visibility);
                }

                // Overlap a high crown, two shoulders and a rolled lower edge. Animate the
                // shoulders independently while keeping the support under the gear steady.
                float wave = .024 * sin(t + 3.2 * p.x);
                float2 q = float2(abs(p.x) / width, (p.y - wave) / .88);
                float d = length(q * float2(2.22, 1)) - 1;
                float2 shoulder = (q - float2(.44, .09 + .088 * sin(t + p.x))) * float2(2.26, 1);
                d = min(d, length(shoulder) - .72);
                d = min(d, length((q - float2(.74, -.12)) * float2(2.26, 1)) - .59);
                d = min(d, length((q - float2(.52, -.44)) * float2(1.58, 1)) - .48);

                float aa = max(.018, .55 * fwidth(d));
                float body = 1 - smoothstep(-aa, aa, d);
                half3 shade = half3(.28,.57,.75);
                half3 cream = lerp(half3(.87,1,.99), half3(1,.94,.73), .76 * _LampLight);
                half3 paint = lerp(shade, half3(.62,.86,.94), smoothstep(-.48,-.29,q.y + .08 * cos(11 * q.x)));
                paint = lerp(paint, cream, smoothstep(-.12,.60,q.y));
                paint = lerp(paint, half3(.08,.19,.32), .94 * smoothstep(-.087-aa,-.087+aa,d));
                return half4(MiniatureInk(paint), .96 * body * visibility);
            }

            half4 frag(Varyings input) : SV_Target
            {
                // UV.y increases from the boards towards the footlights.
                float2 p = input.uv * 2 - 1;
                float aspect = max(_Aspect, .5);
                return CottonCloud(p, aspect, input.visibility);
            }
            ENDCG
        }
    }
}
