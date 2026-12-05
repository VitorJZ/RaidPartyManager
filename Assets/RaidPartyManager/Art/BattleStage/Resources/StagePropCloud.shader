Shader "RaidPartyManager/Stage Prop Cloud"
{
    Properties
    {
        _TimeOffset ("Station phase", Float) = 0
        _LampLight ("Footlight warmth", Range(0, 1)) = 0
        _Density ("Prop load", Range(0, 1)) = 0.35
        _Visibility ("HUD visibility", Range(0, 1)) = 1
        _LayerIndex ("Depth layer", Range(0, 2)) = 1
        [HideInInspector] _LastUpdate ("Last live frame", Float) = -1
        [HideInInspector] _PortalTest ("Portal stencil", Float) = 8
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Stencil { Ref 16 ReadMask 16 Comp [_PortalTest] Pass Keep }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _TimeOffset, _LampLight, _Density, _Visibility, _LayerIndex, _LastUpdate;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float visibility : TEXCOORD1;
            };

            Varyings vert(appdata_base input)
            {
                // A travelling dock set copies its live materials before the floor turns.
                // That copy has no owner to update it, so its last frame starts the same short dispersal.
                float stale = _LastUpdate < 0 ? 0 : smoothstep(.08, .28, _Time.y - _LastUpdate);
                float visibility = saturate(_Visibility) * (1 - stale);
                float blow = 1 - visibility;
                float direction = lerp(-1, 1, step(0, sin(_TimeOffset + .4)));
                float3 local = input.vertex.xyz;
                local.x = local.x * (1 + .78 * blow) + direction * blow * (.24 + .16 * _LayerIndex);
                local.y = local.y * (1 + .22 * blow) + blow * (.48 + .16 * _LayerIndex);
                Varyings output;
                output.position = UnityObjectToClipPos(float4(local, 1));
                output.uv = input.texcoord.xy;
                output.visibility = visibility;
                return output;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x), f.y);
            }

            float Lobe(float2 p, float2 center, float2 radius)
            {
                return 1 - length((p - center) / radius);
            }

            float JoinPuffs(float a, float b)
            {
                float blend = saturate(1 - abs(a - b) / .22);
                return max(a, b) + .055 * blend * blend;
            }

            float Wisp(float2 p, float time, float origin, float phase)
            {
                float life = frac(time * .21 + phase);
                float rise = .50 + .29 * life;
                float bend = origin + .042 * sin(10 * p.y + life * 3 + phase * 6) + .04 * life;
                float taper = 1 - smoothstep(0, .047, abs(p.x - bend));
                float plume = smoothstep(rise - .10, rise + .05, p.y) *
                    (1 - smoothstep(rise + .08, rise + .24, p.y));
                return taper * plume * sin(life * UNITY_PI);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float time = _Time.y * (.52 + .18 * _LayerIndex) + _TimeOffset + 2.6 * _LayerIndex;
                float2 uv = input.uv;
                float thick = smoothstep(.40, .85, _Density);
                float2 p = uv - float2(.024 * sin(time), .017 * sin(time * 1.24));
                p.y = (p.y - .12) / lerp(.43, 1, thick) + .12;

                // Advect continuous noise through the puffs so the outline rolls the way vapour does.
                float2 flow = p * float2(7.4, 4.8) + float2(-time * .27, -time * .18);
                float grain = Noise(flow * 4.67 + 4.3);
                float billow = .57 * Noise(flow) + .29 * Noise(flow * 2.08) + .14 * grain;
                p += (billow - .5) * float2(.045, .115);
                float tide = .027 * sin(1.18 * time + 6 * p.x);

                float shape = Lobe(p, float2(.48, .30), float2(.42, .25));
                shape = JoinPuffs(shape, Lobe(p, float2(.20, .39 + tide), float2(.17, .20)));
                shape = JoinPuffs(shape, Lobe(p, float2(.35, .53 - tide), float2(.18, .28)));
                shape = JoinPuffs(shape, Lobe(p, float2(.54, .54 + tide), float2(.21, .30)));
                shape = JoinPuffs(shape, Lobe(p, float2(.72, .49 - tide), float2(.18, .24)));
                shape = JoinPuffs(shape, Lobe(p, float2(.83, .32 + tide), float2(.14, .17)));
                shape += (billow - .5) * .27;

                float feather = smoothstep(0, .18, uv.x) * smoothstep(0, .18, 1 - uv.x) *
                    smoothstep(0, .29, uv.y) * smoothstep(0, .18, 1 - uv.y);
                float softBody = smoothstep(-.24, .57, shape) * smoothstep(.07, .33, p.y);
                float opacity = lerp(.095, .53 + .07 * saturate((_Density - .85) / .15), thick);
                float mainLayer = saturate(1 - abs(_LayerIndex - 1));
                float alpha = softBody * opacity * lerp(.56, 1, mainLayer);
                float wisps = 0;
                if (_Density > .4 && _LayerIndex == 1)
                {
                    wisps = Wisp(p, time, .29, .17) + Wisp(p, time, .53, .61) + Wisp(p, time, .71, .84);
                    alpha += .044 * thick * wisps * (1 - softBody);
                }
                alpha *= feather * lerp(.91, 1.06, grain) * input.visibility * input.visibility;

                float warm = saturate(_LampLight);
                half3 baseSmoke = lerp(half3(74, 93, 115), half3(113, 124, 140), warm) / 255;
                half3 midSmoke = lerp(half3(142, 163, 186), half3(200, 195, 188), warm) / 255;
                half3 highSmoke = lerp(half3(214, 226, 240), half3(234, 228, 217), warm) / 255;
                float relief = p.y + .29 * (billow - .5);
                half3 color = lerp(baseSmoke, midSmoke, smoothstep(.09, .43, relief));
                color = lerp(color, highSmoke, smoothstep(.36, .79, relief));

                // The amber light catches the upper contours. The body and contact haze keep their silver cast.
                float rim = smoothstep(.35, .67, p.y) * smoothstep(-.18, .09, shape) *
                    (1 - smoothstep(.12, .61, shape));
                half3 amber = lerp(half3(233, 186, 104), half3(251, 226, 164), smoothstep(.45, .80, relief)) / 255;
                color = lerp(color, amber, warm * saturate(.83 * rim + .15 * wisps));
                #ifndef UNITY_COLORSPACE_GAMMA
                color = GammaToLinearSpace(color);
                #endif
                return half4(color, alpha);
            }
            ENDCG
        }
    }
    FallBack Off
}
