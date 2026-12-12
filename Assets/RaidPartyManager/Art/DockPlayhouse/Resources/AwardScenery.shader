Shader "RaidPartyManager/Award scenery"
{
    Properties
    {
        _Color ("Dye", Color) = (1,1,1,1)
        _Curtain ("Velvet backcloth", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "../../Stagecraft/MiniaturePaint.cginc"

            half4 _Color;
            float _Curtain;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 normal : TEXCOORD1; float3 world : TEXCOORD2; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                if (_Curtain > .5)
                {
                    float2 uv = i.uv;
                    float phase = i.world.x * 5.2 + .14 * sin(i.world.y + i.world.x * .7);
                    float fold = .52 + .34 * cos(phase) + .14 * cos(phase * 2.0 + 1.1);
                    float nap = .96 + .04 * cos(i.world.y * 73.0 + sin(phase));
                    float offset = abs(i.world.x) - lerp(1.0, 5.0, uv.y);
                    float spread = lerp(2.1, .65, uv.y);
                    float light = exp(-offset * offset / (spread * spread)) * (.48 + .48 * uv.y);
                    if (_RPMChildrenMode > .5)
                    {
                        half braid = 1 - smoothstep(.001, .004 + fwidth(uv.y), abs(uv.y - .10 + .027 * cos(phase)));
                        return half4(MiniatureInk(MiniatureVelvet(.32 + .66 * fold + .22 * light, braid)), 1);
                    }
                    float3 dye = _Color.rgb * (.42 + .72 * fold) * nap;
                    return half4(dye * (.65 + light) + float3(.09,.055,.018) * light * (.55 + fold), 1);
                }
                float3 n = normalize(i.normal);
                float key = saturate(dot(n, normalize(float3(-.4,.82,-.52))));
                float grain = .97 + .03 * cos(52.0 * i.world.x + 4.0 * sin(i.world.y * 18.0 + i.world.z));
                float gleam = pow(saturate(1.0 - abs(i.uv.y - .52) * 1.8), 4) * .075;
                if (_RPMChildrenMode > .5)
                {
                    half3 paint = MiniatureGouache(MiniatureRGB(_Color.rgb));
                    paint *= .73 + .29 * smoothstep(.28, .58, key) + gleam;
                    return half4(MiniatureInk(MiniatureBevel(paint, i.uv)), 1);
                }
                return half4(_Color.rgb * (.52 + .49 * key + gleam) * grain, 1);
            }
            ENDCG
        }
    }
}
