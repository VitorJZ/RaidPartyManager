Shader "RaidPartyManager/Stage Prop Cloud"
{
    Properties
    {
        _TimeOffset ("Flow phase", Float) = 0
        _LampLight ("Footlight warmth", Range(0, 1)) = 0
        _Density ("Cloud body opacity", Range(0, 1)) = 0.78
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
                float aspect = max(_Aspect, .5);
                float2 wp = float2(p.x * aspect, p.y);
                float2 seed = _TimeOffset * float2(1, .57);
                float time = _Time.y * lerp(.36, .48, saturate(_LayerIndex));
                float wx = Noise(wp * 1.35 + seed + time * float2(-1, .26)) - .5;
                float wy = Noise(wp * 1.35 - seed * .71 + time * float2(.42, -.58)) - .5;
                float2 flow = wp * 1.65 + float2(1.15 * wx, 1.15 * wy) + seed + time * float2(-1, .28);
                float field1 = Fbm(flow);
                float field2 = Fbm(wp * 2.95 + float2(.75 * wy, .75 * wx) + seed * .67 + time * float2(.55, -.32));
                float lightSample = Fbm(flow + float2(-.14, .22));
                float relief = p.y * .92 + 1.55 * (lightSample - field1) + .32 * (field2 - .5);
                float alpha;
                float rim = 0;

                if (_LayerIndex > 1.5)
                {
                    float2 wisp = p + float2(.20 * wx / aspect, .24 * wy);
                    wisp.y += .17 * sin(wisp.x * aspect * 1.7 + seed.y);
                    float oval = length(wisp * float2(1.06, 1.27));
                    float threads = smoothstep(.20, .76, lerp(field1, field2, .7));
                    alpha = (1 - smoothstep(.26, .96, oval)) * lerp(.35, .88, threads) * .80 * _LifeFade;
                    relief = relief * .66 - .20;
                }
                else
                {
                    float wave = .16 * sin(p.x * 2.5 - time * 1.15 + seed.x) +
                        .08 * cos(p.x * 4.3 + time * .75 - seed.y);
                    float2 q = float2(p.x * .96, p.y + .10 + .14 * p.x * p.x - wave);
                    float baseMask = 1 - smoothstep(.20, 1.07, length(q));
                    float rawDensity = baseMask * (.56 + .96 * field1 + .38 * (field2 - .45));
                    float topCap = 1 - smoothstep(.62, .98, p.y);
                    alpha = saturate((rawDensity - .30) * 2.15) * topCap * lerp(.68, 1, _LayerIndex);
                    rim = (1 - smoothstep(.46, .70, rawDensity)) * smoothstep(.18, .67, p.y) *
                        smoothstep(.27, .77, .70 * field1 + .30 * field2);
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
