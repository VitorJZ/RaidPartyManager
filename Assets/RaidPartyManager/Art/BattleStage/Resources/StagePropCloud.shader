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

            half4 frag(Varyings input) : SV_Target
            {
                // Quantize the paper edge and the shading together to keep the curls in the same pixel grid.
                float2 grid = float2(108, 34);
                float2 p = (floor(input.uv * grid) + .5) / grid;
                float time = _Time.y * (.58 + .22 * _LayerIndex) + _TimeOffset + 2.6 * _LayerIndex;
                float2 drift = float2(.043 * sin(time), .044 * sin(time * 1.24));
                float low = step(_Density, .4);
                p.y = (p.y - .1) / lerp(1, .52, low) + .1;
                p -= drift;
                float tide = .05 * sin(time * 1.4 + 5 * p.x);

                float shape = Lobe(p, float2(.50, .28), float2(.42, .19));
                shape = max(shape, Lobe(p, float2(.20, .41 + tide), float2(.16, .23)));
                shape = max(shape, Lobe(p, float2(.36, .53 - tide), float2(.20, .31)));
                shape = max(shape, Lobe(p, float2(.57, .56 + tide), float2(.21, .33)));
                shape = max(shape, Lobe(p, float2(.75, .48 - tide), float2(.17, .25)));
                shape = max(shape, Lobe(p, float2(.85, .36 + tide), float2(.12, .16)));

                float2 ink = p * float2(9, 5) + float2(time * .38, -time * .22);
                float grain = .57 * Noise(ink) + .28 * Noise(ink * 2.13) + .15 * Noise(ink * 4.21);
                shape += (grain - .5) * .22;
                float edge = smoothstep(-.11, .22, shape);
                float alpha = edge * smoothstep(.08, .34, p.y) * lerp(.08, .76, _Density * _Density);
                alpha *= lerp(.61, 1, 1 - abs(_LayerIndex - 1)) * input.visibility * input.visibility;
                alpha *= smoothstep(0, .07, input.uv.x) * (1 - smoothstep(.93, 1, input.uv.x));

                // Small rolling arcs break the crown into lit curls, body smoke, and enclosed shadow.
                float2 curl = float2(frac(p.x * 4.3 + .075 * sin(time)) - .5, (p.y - .52) * .9);
                float angle = atan2(curl.y, curl.x + .0001);
                float arc = sin(17 * length(curl) - angle + .39 * time);
                float relief = p.y + (grain - .5) * .13 + .075 * arc;
                float body = smoothstep(.26, .45, relief);
                float crown = smoothstep(.48, .72, relief) * (1 - .38 * abs(_LayerIndex - 1));
                float warm = saturate(_LampLight);
                half3 dark = lerp(half3(43, 53, 64), half3(40, 31, 26), warm) / 255;
                half3 middle = lerp(half3(88, 102, 117), half3(154, 142, 131), warm) / 255;
                half3 top = lerp(half3(142, 157, 172),
                    lerp(half3(201, 149, 75), half3(243, 200, 116), smoothstep(.06, .35, shape)), warm) / 255;
                half3 color = lerp(lerp(dark, middle, body), top, crown);
                color *= .84 + .08 * _LayerIndex;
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
