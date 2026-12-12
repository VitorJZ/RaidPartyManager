Shader "RaidPartyManager/Stage Prop Cloud"
{
    Properties
    {
        _TimeOffset ("Flow phase", Float) = 0
        _LampLight ("Footlight warmth", Range(0, 1)) = 0
        _Density ("Cloud body opacity", Range(0, 1)) = 0.78
        _Visibility ("HUD visibility", Range(0, 1)) = 1
        [HideInInspector] _Aspect ("Layer aspect ratio", Float) = 2.4
        [HideInInspector] _GearSpan ("Occupied centre and extents", Vector) = (0,0,0,0)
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
            float4 _GearSpan;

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
                // Advect low, broken strands across the deck. The broad shape stays under
                // the gear while its edges curl and drift at different speeds in depth.
                float time = _Time.y * (.14 + .04 * _LayerIndex);
                float2 current = wp + seed - float2(time * _Drift, .13 * time);
                float roll = Noise(current * 1.27) - .5;
                float eddy = Noise(current * 1.85 + float2(.5 * roll, time * .36)) - .5;
                float2 flow = current + float2(.44 * eddy, .45 * roll + .14 * eddy);
                float field = Fbm(flow * float2(1.15, 2.45));
                float curl = Fbm(flow * float2(2.4, 4.2) + float2(1.9, .22 * time));
                float y = p.y - .10 + roll * .36 + eddy * .18;
                float alpha;
                float lit;
                if (_LayerIndex > 1.5)
                {
                    // A wispy end lifted off the bank rather than a separate puff.
                    y += _Drift * .22 * p.x + .13 * sin(3.6 * p.x + seed.y);
                    float thread = 1 - smoothstep(.02, .66, abs(y + .39 * (field - .5)));
                    alpha = thread * smoothstep(.21, .80, curl) * .38 * _LifeFade;
                    lit = .45 + .44 * field;
                }
                else
                {
                    float front = saturate(_LayerIndex);
                    float fullness = smoothstep(.78, .95, _Density);
                    float height = lerp(.57, .88, fullness) * lerp(.75, 1, front);
                    float swell = .7 + .42 * field + .26 * curl - .43 * p.x * p.x;
                    float band = 1 - smoothstep(.02, height * swell, abs(y));
                    float vapor = smoothstep(.14, .84, .73 * field + .27 * curl);
                    float body = band * (.31 + .60 * vapor);
                    float fringe = (1 - smoothstep(.08, .82, abs(y))) * vapor * vapor;
                    alpha = (body + .24 * fringe) * lerp(.60, .86, front);
                    lit = saturate(.35 + .55 * y + .53 * (field - .34) + .25 * (curl - .5));
                }
                // Keep a continuous bed of mist under the full loadout. Only the outer
                // curls drift away, even when a long item bobs against the edge.
                float featherWidth = .58;
                if (_LayerIndex == 1 && _GearSpan.z > 0)
                {
                    float2 delta = abs(wp - _GearSpan.xy) - _GearSpan.zw;
                    float radius = length(max(delta + .48, 0)) + .15 * roll + .09 * eddy;
                    float bed = 1 - smoothstep(.23, 1.02, radius);
                    alpha += (1 - alpha) * bed * (.36 + .30 * field);
                    lit = lerp(lit, .52 + .28 * curl + .18 * p.y, .55 * bed);
                    // A low curl follows the feet of the front row on loaded banks.
                    float toe = wp.y - (_GearSpan.y - _GearSpan.w);
                    float strand = 1 - smoothstep(.02, .32, abs(toe + .055 + .34 * (curl - .5) + .18 * eddy));
                    strand *= smoothstep(.90, .95, _Density) * (1 - smoothstep(-.23, .35, delta.x));
                    alpha += (1 - alpha) * strand * (.26 + .34 * field);
                    lit = lerp(lit, .72 + .24 * field, .55 * strand);
                    featherWidth = .33;
                }
                float feather = smoothstep(.0, featherWidth, 1 - abs(p.x)) * smoothstep(.0, .24, 1 - abs(p.y));
                half3 shade = Palette(float3(80, 84, 113));
                half3 silver = Palette(float3(193, 209, 228));
                half3 mist = lerp(shade, silver, lit);
                float bounce = smoothstep(-.16, .70, p.y) * (1 - p.x * p.x);
                mist = lerp(mist, Palette(float3(252, 197, 124)), .46 * bounce * _LampLight);
                return half4(mist, alpha * feather * _Density * input.visibility);
            }
            ENDCG
        }
    }
}
