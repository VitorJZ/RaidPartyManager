Shader "RaidPartyManager/Stage Footlight"
{
    Properties
    {
        [HideInInspector] _Part ("Fixture part", Float) = 0
        [HideInInspector] _BulbIndex ("Position in row", Float) = 0
        _LampLight ("Stored energy", Range(0, 1)) = 0
        [HideInInspector] _Flicker ("Shimmer", Float) = 0
        [HideInInspector] _Relight ("Recharge glint", Float) = 0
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
            #include "../../Stagecraft/MiniaturePaint.cginc"

            float _Part, _BulbIndex, _LampLight, _Flicker, _Relight, _Visibility, _LastUpdate;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float opacity : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float3 world : TEXCOORD3;
            };

            Varyings vert(appdata_base input)
            {
                // Dock snapshots retain the last live property block after the HUD has left.
                float stale = _LastUpdate < 0 ? 0 : smoothstep(.06, .24, _Time.y - _LastUpdate);
                Varyings output;
                // Round out the toy dome above the existing socket. Leave its footprint alone.
                if (_RPMChildrenMode > .5 && _Part > 1.5)
                {
                    input.vertex.y += .19 * smoothstep(4, 8, input.texcoord.y);
                    input.normal.y *= .6;
                }
                output.position = UnityObjectToClipPos(input.vertex);
                output.world = mul(unity_ObjectToWorld, input.vertex).xyz;
                output.normal = _Part > 1.5 ? UnityObjectToWorldNormal(input.normal) : float3(0,1,0);
                output.uv = input.texcoord.xy;
                output.opacity = _Visibility * (1 - stale);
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
                float light = _LampLight * (.90 + .10 * _Flicker + .30 * _Relight);
                float2 p = input.uv * 2 - 1;
                // Repeat the same four colours on every row, including during recharge.
                float index = fmod(_BulbIndex, 4);
                half3 candy = index < 1 ? half3(.12, 1, .87) : index < 2 ? half3(1, .69, .12) :
                    index < 3 ? half3(1, .30, .42) : half3(.42, .71, 1);
                half3 glowColor = _RPMChildrenMode > .5 ? MiniatureInk(candy) : Palette(float3(255, 166, 63));
                if (_Part < .5)
                {
                    // Keep the board grain visible through the pool. Break up the downstage
                    // reflection in world space so the glints stay still as the camera moves.
                    float2 q = p * float2(2, 3);
                    float contact = 1 - smoothstep(.41, .77, length(q));
                    float pool = 1 - smoothstep(.19, 1, length(p * float2(1, 1.16)));
                    float grain = .5 + .5 * sin(input.world.z * 115 + sin(input.world.x * 17));
                    float streak = (1 - smoothstep(.02, .39, abs(q.x))) * smoothstep(.25, .55, -q.y)
                        * (1 - smoothstep(.55, 2.8, -q.y)) * grain;
                    float amber = light * (.25 * pool * pool + .44 * streak);
                    float shadow = .82 * contact;
                    float alpha = shadow + amber * (1 - shadow);
                    half3 color = lerp(_RPMChildrenMode > .5 ? glowColor : Palette(float3(255, 191, 96)), Palette(float3(23, 13, 20)),
                        shadow / max(alpha, .001));
                    return half4(color, alpha * input.opacity);
                }
                if (_Part < 1.5)
                {
                    float glow = 1 - smoothstep(.02, 1, length(p));
                    return half4(glowColor, .36 * glow * glow * light * input.opacity);
                }

                float3 n = normalize(input.normal);
                float3 eye = normalize(_WorldSpaceCameraPos - input.world);
                float facing = saturate(dot(n, eye));
                float3 key = normalize(float3(-.46, .80, -.37));
                float diffuse = saturate(dot(n, key));
                float glint = pow(saturate(dot(n, normalize(key + eye))), 36);
                float v = input.uv.y;
                float band = smoothstep(.72, 1.95, v) * (1 - smoothstep(2.4, 3.67, v));
                if (_RPMChildrenMode > .5)
                {
                    half3 socket = lerp(half3(.06,.12,.22), half3(1,.76,.32), band);
                    half3 bulb = candy * (.64 + .36 * smoothstep(.18,.70,facing));
                    bulb = lerp(bulb, half3(1,1,.93), saturate(.30 * _Relight + .84 * smoothstep(.05,.48,glint)));
                    half3 unlit = lerp(half3(.08,.13,.24), half3(.32,.39,.50), diffuse);
                    bulb = lerp(unlit, bulb * (.94 + .06 * _Flicker), _LampLight);
                    return half4(MiniatureInk(lerp(socket, bulb, smoothstep(3.9,4.4,v))), input.opacity);
                }
                float flute = .5 + .5 * cos(input.uv.x * 75.398);
                half3 bronze = lerp(Palette(float3(39, 23, 25)), Palette(float3(137, 79, 40)),
                    saturate(.59 * diffuse + .19 * flute + .16 * light));
                half3 rim = lerp(Palette(float3(111, 65, 38)), Palette(float3(214, 170, 104)),
                    saturate(.61 * diffuse + .36 * light + .60 * glint));
                half3 metal = lerp(bronze, rim, band);
                half3 glass = lerp(Palette(float3(22, 25, 35)), Palette(float3(136, 166, 185)),
                    saturate(.63 * diffuse + .28 * facing + .69 * glint));
                half3 amber = lerp(Palette(float3(228, 89, 12)), Palette(float3(255, 186, 71)),
                    saturate(facing + .52 * n.y));
                float heart = smoothstep(.65, .98, facing) * smoothstep(4.12, 5.75, v);
                amber = lerp(amber, Palette(float3(255, 252, 202)), saturate(heart + .65 * glint + .32 * _Relight));
                glass = lerp(glass, amber * (.93 + .07 * _Flicker), _LampLight);
                // Narrow guard strips catch light on either side of the blown glass.
                float arch = abs(cos(input.uv.x * 12.56637));
                float ribs = (1 - smoothstep(.08, .32, arch)) * (1 - smoothstep(6.65, 7.87, v));
                glass = lerp(glass, bronze, .78 * ribs);
                glass = lerp(glass, rim, .86 * smoothstep(7.52, 7.94, v));
                return half4(lerp(metal, glass, smoothstep(3.86, 4.2, v)), input.opacity);
            }
            ENDCG
        }
    }
}
