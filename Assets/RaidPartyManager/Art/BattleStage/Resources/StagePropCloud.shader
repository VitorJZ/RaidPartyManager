Shader "RaidPartyManager/Stage Prop Cloud"
{
    Properties
    {
        _TimeOffset ("Flow phase", Float) = 0
        _LampLight ("Footlight warmth", Range(0, 1)) = 0
        _Density ("Cloud body opacity", Range(0, 1)) = 0.78
        _Visibility ("HUD visibility", Range(0, 1)) = 1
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

            float _TimeOffset, _LampLight, _Density, _Visibility, _LayerIndex, _Drift, _LifeFade, _LastUpdate;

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

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * .1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), f.x), f.y);
            }

            float Fbm(float2 p)
            {
                return .56 * Noise(p) + .29 * Noise(p * 2.03 + float2(7.2, 3.7)) +
                    .15 * Noise(p * 4.11 + float2(-3.4, 9.1));
            }

            half3 Palette(float3 rgb)
            {
                #if defined(UNITY_COLORSPACE_GAMMA)
                    return rgb / 255.0;
                #else
                    return GammaToLinearSpace(rgb / 255.0);
                #endif
            }

            half4 frag(Varyings input) : SV_Target
            {
                // UV.y increases from the boards towards the footlights.
                float2 p = input.uv * 2 - 1;
                float2 seed = _TimeOffset * float2(1, .57);
                float time = _Time.y * lerp(.36, .48, saturate(_LayerIndex));
                float wx = Noise(p * float2(2.2, 3.0) + seed + time * float2(-1, .28)) - .5;
                float wy = Noise(p * float2(3.1, 2.0) - seed * .71 + time * float2(.46, -.62)) - .5;
                float2 flow = p * float2(3.0, 3.6) + float2(1.26 * wx, 1.10 * wy) + seed + time * float2(-1, .30);
                float field1 = Fbm(flow);
                float2 strands = float2(p.x * 2.15 - p.y * .72, p.y * 6.2);
                float field2 = Fbm(strands + float2(.80 * wy, .82 * wx) + seed * .67 + time * float2(.58, -.36));
                float lightSample = Fbm(flow + float2(-.16, .28));
                float relief = p.y + 1.05 * (lightSample - field1) + .24 * (field2 - .5);
                float body = .70 * field1 + .30 * field2;
                float alpha;
                float rim = 0;

                if (_LayerIndex > 1.5)
                {
                    float2 wisp = p + float2(.18 * wx, .34 * wy);
                    wisp.y += .17 * sin(wisp.x * 2.6 + seed.y);
                    float oval = length(wisp * float2(1.06, 1.27));
                    float threads = smoothstep(.20, .76, lerp(field1, field2, .7));
                    alpha = (1 - smoothstep(.26, .96, oval)) * lerp(.20, .64, threads) * .61 * _LifeFade;
                    relief = relief * .66 - .20;
                }
                else
                {
                    float x = abs(p.x);
                    float crest = min(.94, .90 - .96 * pow(x, 1.85) + .34 * (field1 - .5) + .15 * (field2 - .5));
                    float floorLine = -.78 + .25 * pow(x, 4) + .14 * (field2 - .5);
                    float crown = crest - p.y;
                    float top = smoothstep(0, .24, crown);
                    float bottom = smoothstep(0, .20, p.y - floorLine);
                    float tips = 1 - smoothstep(.72, .98, x);
                    float billow = smoothstep(.14, .81, body);
                    alpha = top * bottom * tips * lerp(.35, 1, billow) * lerp(.67, 1, _LayerIndex);
                    rim = (1 - smoothstep(.05, .34, crown)) * smoothstep(.20, .73, p.y) *
                        smoothstep(.24, .78, body);
                }

                // A quiet falloff inside all four edges also covers the distorted wisp tips.
                float2 edge = 1 - abs(p);
                alpha *= smoothstep(.025, .16, edge.x) * smoothstep(.045, .15, edge.y);
                float warm = saturate(_LampLight);
                half3 belly = lerp(Palette(float3(112, 128, 152)), Palette(float3(130, 144, 168)), warm);
                half3 waist = lerp(Palette(float3(212, 224, 238)), Palette(float3(234, 238, 244)), warm);
                half3 peak = lerp(Palette(float3(238, 246, 255)), Palette(float3(252, 250, 244)), warm);
                half3 color = lerp(belly, waist, smoothstep(-.66, .10, relief));
                color = lerp(color, peak, smoothstep(-.02, .72, relief));
                color = lerp(color, Palette(float3(255, 220, 156)), .50 * warm * rim);
                return half4(color, alpha * _Density * input.visibility);
            }
            ENDCG
        }
    }
}
