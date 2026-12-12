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
                if (_RPMChildrenMode > .5)
                    return CottonCloud(p, aspect, input.visibility);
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
                    float height = .88 * lerp(.75, 1, front);
                    float swell = .7 + .42 * field + .26 * curl - .43 * p.x * p.x;
                    float band = 1 - smoothstep(.02, height * swell, abs(y));
                    float vapor = smoothstep(.14, .84, .73 * field + .27 * curl);
                    float body = band * (.31 + .60 * vapor);
                    float fringe = (1 - smoothstep(.08, .82, abs(y))) * vapor * vapor;
                    alpha = (body + .24 * fringe) * lerp(.60, .86, front);
                    lit = saturate(.35 + .55 * y + .53 * (field - .34) + .25 * (curl - .5));
                }
                // A full two-row bed at every station. The outer curls can drift independently.
                float featherWidth = .58;
                if (_LayerIndex == 1)
                {
                    float2 delta = abs(wp - float2(0, .12)) - float2(.70 * aspect, .70);
                    float radius = length(max(delta + .48, 0)) + .15 * roll + .09 * eddy;
                    float bed = 1 - smoothstep(.23, 1.02, radius);
                    alpha += (1 - alpha) * bed * (.36 + .30 * field);
                    lit = lerp(lit, .52 + .28 * curl + .18 * p.y, .55 * bed);
                    // Roll a low curl below the front row, even when the slots are empty.
                    float toe = wp.y + .58;
                    float strand = 1 - smoothstep(.02, .32, abs(toe + .055 + .34 * (curl - .5) + .18 * eddy));
                    strand *= 1 - smoothstep(-.23, .35, delta.x);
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
