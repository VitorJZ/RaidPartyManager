Shader "RaidPartyManager/Stage Prop Cloud"
{
    Properties
    {
        _TimeOffset ("Puff phase", Float) = 0
        _LampLight ("Footlight warmth", Range(0, 1)) = 0
        _Density ("Cloud body opacity", Range(0, 1)) = 0.8
        _Visibility ("HUD visibility", Range(0, 1)) = 1
        [HideInInspector] _LayerIndex ("Depth layer", Float) = 1
        [HideInInspector] _PuffProfile ("Height, span and dispersal", Vector) = (0, 1, 0, 0)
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

            float _TimeOffset, _LampLight, _Density, _Visibility, _LayerIndex, _LastUpdate;
            float4 _PuffProfile;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 sphere : TEXCOORD0;
                float3 eye : TEXCOORD1;
                float visibility : TEXCOORD2;
            };

            Varyings vert(appdata_base input)
            {
                // A travelling dock snapshot keeps its last live block and disperses on its own.
                float stale = _LastUpdate < 0 ? 0 : smoothstep(.08, .30, _Time.y - _LastUpdate);
                float visibility = saturate(_Visibility) * (1 - stale);
                float blow = 1 - visibility;
                float depthSpeed = .43 + .24 * _LayerIndex;
                float3 local = input.vertex.xyz;
                local.xy *= 1 + blow * float2(.72, .24);
                local.xy += blow * depthSpeed * float2(_PuffProfile.z, .78);

                Varyings output;
                output.position = UnityObjectToClipPos(float4(local, 1));
                output.sphere = input.normal;
                output.eye = ObjSpaceViewDir(float4(local, 1));
                output.visibility = visibility;
                return output;
            }

            float Hash(float3 p)
            {
                p = frac(p * .1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise(float3 p)
            {
                float3 cell = floor(p);
                float3 f = frac(p);
                f = f * f * (3 - 2 * f);
                float low = lerp(lerp(Hash(cell), Hash(cell + float3(1, 0, 0)), f.x),
                    lerp(Hash(cell + float3(0, 1, 0)), Hash(cell + float3(1, 1, 0)), f.x), f.y);
                cell.z += 1;
                float high = lerp(lerp(Hash(cell), Hash(cell + float3(1, 0, 0)), f.x),
                    lerp(Hash(cell + float3(0, 1, 0)), Hash(cell + float3(1, 1, 0)), f.x), f.y);
                return lerp(low, high, f.z);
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
                float3 sphere = normalize(input.sphere);
                float time = _Time.y * (.27 + .07 * _LayerIndex);
                float3 flow = sphere * 3.3 + float3(_TimeOffset - time, -time * .64, _TimeOffset * .37);
                float billow = .56 * Noise(flow) + .29 * Noise(flow * 2.03) + .15 * Noise(flow * 4.11) - .5;

                // The front normal's cosine measures the chord length through the sphere. Feather the
                // short chords at the edge and leave the center at the station's full body density.
                float chord = saturate(dot(sphere, normalize(input.eye)));
                float edge = smoothstep(.025, .47, chord + billow * .24);
                float alpha = edge * _Density * input.visibility;

                float warm = saturate(_LampLight);
                float altitude = _PuffProfile.x + sphere.y * _PuffProfile.y * .5;
                float key = dot(sphere, float3(-.32, .80, -.49)) + billow * .43;
                float relief = altitude + .18 * key;
                half3 belly = lerp(Palette(float3(82, 100, 124)), Palette(float3(111, 127, 150)), warm);
                half3 waist = lerp(Palette(float3(194, 208, 225)), Palette(float3(220, 224, 230)), warm);
                half3 peak = lerp(Palette(float3(218, 229, 242)), Palette(float3(255, 247, 230)), warm);
                float reflected = smoothstep(.35, .95, key) * (1 - smoothstep(.18, .86, chord));
                peak = lerp(peak, Palette(float3(248, 213, 142)), .42 * warm * reflected);
                half3 color = lerp(belly, waist, smoothstep(-.49, .02, relief));
                color = lerp(color, peak, smoothstep(-.025, .43, relief));
                return half4(color, alpha);
            }
            ENDCG
        }
    }
}
