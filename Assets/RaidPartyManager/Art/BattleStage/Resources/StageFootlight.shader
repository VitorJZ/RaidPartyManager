Shader "RaidPartyManager/Stage Footlight"
{
    Properties
    {
        [HideInInspector] _Part ("Model part", Float) = 0
        _LampLight ("Flame intensity", Range(0, 1)) = 0
        [HideInInspector] _Flicker ("Flame sway", Float) = 0
        [HideInInspector] _Relight ("Relighting glint", Float) = 0
        [HideInInspector] _InkOpacity ("Part opacity", Float) = 1
        _Visibility ("HUD visibility", Range(0, 1)) = 1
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

            float _Part, _LampLight, _Flicker, _Relight, _InkOpacity, _Visibility, _LastUpdate;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 world : TEXCOORD2;
                float opacity : TEXCOORD3;
            };

            Varyings vert(appdata_base input)
            {
                // Dock snapshots retain the last live property block after the HUD has left.
                float stale = _LastUpdate < 0 ? 0 : smoothstep(.06, .24, _Time.y - _LastUpdate);
                input.vertex.xyz *= 1 - .35 * stale;
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.texcoord.xy;
                output.normal = UnityObjectToWorldNormal(input.normal);
                output.world = mul(unity_ObjectToWorld, input.vertex).xyz;
                output.opacity = _Visibility * _InkOpacity * (1 - stale);
                return output;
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
                float2 p = input.uv * 2 - 1;
                if (_Part < .5) // Amber bounce under the turned base.
                {
                    float halo = 1 - smoothstep(.05, 1, length(p));
                    return half4(Palette(float3(246, 172, 68)), .29 * halo * halo * input.opacity);
                }
                if (_Part > 4.5) // Two rising, tapered smoke curls.
                {
                    float bend = .36 * sin(p.y * 4 + _Time.y * 1.3);
                    float veil = 1 - smoothstep(.10, 1, length(float2(2 * (p.x - bend), p.y)));
                    return half4(Palette(float3(182, 192, 206)), .42 * veil * input.opacity);
                }

                float3 normal = normalize(input.normal);
                float3 eye = normalize(_WorldSpaceCameraPos - input.world);
                float facing = saturate(dot(normal, eye));
                float3 n = mul((float3x3)UNITY_MATRIX_V, normal);
                float3 view = mul((float3x3)UNITY_MATRIX_V, eye);
                const float3 key = float3(-.45, .65, .62);
                float diffuse = saturate(dot(n, key));
                float specular = pow(saturate(dot(n, normalize(key + view))), 24);

                if (_Part > 3.5) // Blown glass, with the thick lip and cold rim visible when out.
                {
                    float rim = pow(1 - facing, 2.4);
                    float lip = smoothstep(.92, .99, input.uv.y);
                    float stripe = pow(saturate(dot(n, normalize(float3(.45, .09, .77)))), 18);
                    half3 glass = lerp(Palette(float3(50, 75, 102)), Palette(float3(146, 179, 206)),
                        saturate(.64 * diffuse + .57 * rim + .60 * stripe));
                    half3 litGlass = lerp(Palette(float3(153, 93, 49)), Palette(float3(255, 225, 157)),
                        saturate(diffuse + rim));
                    glass = lerp(glass, litGlass, .72 * _LampLight);
                    glass = lerp(glass, Palette(float3(248, 247, 230)), saturate(.8 * specular + .25 * stripe));
                    float opacity = .13 - .07 * _LampLight + .47 * rim + .23 * lip + .17 * stripe;
                    return half4(glass, saturate(opacity) * input.opacity);
                }
                if (_Part > 2.5) // Orange mantle around an amber and ivory spindle.
                {
                    float core = saturate(facing * (1.48 - .66 * input.uv.y));
                    half3 flame = lerp(Palette(float3(217, 120, 36)), Palette(float3(247, 189, 74)),
                        smoothstep(.04, .66, core));
                    flame = lerp(flame, Palette(float3(255, 249, 220)), smoothstep(.55, .99, core));
                    flame *= .90 + .10 * _Flicker + .33 * _Relight;
                    return half4(flame, input.opacity);
                }

                float hood = 1 - step(1.5, _Part);
                float rolledEdge = hood * smoothstep(.88, 1, input.uv.y);
                float reflected = hood * (1 - smoothstep(.32, .98, input.uv.y));
                half3 patina = Palette(float3(52, 35, 29));
                half3 bronze = Palette(float3(134, 87, 51));
                half3 highlight = Palette(float3(252, 209, 136));
                half3 metal = lerp(patina, bronze, .28 + .68 * diffuse);
                metal = lerp(metal, Palette(float3(142, 146, 153)), .44 * specular * (1 - _LampLight));
                metal = lerp(metal, highlight, saturate(.58 * specular + .20 * rolledEdge +
                    _LampLight * (.14 + .39 * reflected + .19 * specular) + _Relight * .13));
                return half4(metal, input.opacity);
            }
            ENDCG
        }
    }
}
