Shader "RaidPartyManager/Stage Equipment"
{
    Properties
    {
        _MainTex ("Prop", 2D) = "white" {}
        _Plate ("Quality", 2D) = "black" {}
        _ImageAspect ("Artwork aspect", Float) = 1
        _HasPlate ("Show quality", Float) = 0
        _Sealed ("Sealed", Float) = 0
        _Empty ("Empty", Float) = 0
        [HideInInspector] _Pose ("Lift, roll, phase, hover", Vector) = (0,0,0,0)
        _LampLight ("Footlight warmth", Range(0,1)) = 0
        _Visibility ("Visibility", Float) = 1
        _LastUpdate ("Last live frame", Float) = -1
        [HideInInspector] _PortalTest ("Portal stencil", Float) = 8
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Stencil { Ref 16 ReadMask 16 Comp [_PortalTest] Pass Keep }
            ZWrite Off
            Blend One OneMinusSrcAlpha

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "../../Stagecraft/MiniaturePaint.cginc"

            sampler2D _MainTex, _Plate;
            float4 _Pose;
            float _LampLight;
            float _ImageAspect, _HasPlate, _Empty, _Sealed, _Visibility, _LastUpdate;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float opacity : TEXCOORD1;
                float2 slot : TEXCOORD2;
            };

            Varyings vert(appdata_base v)
            {
                Varyings o;
                // Give the penumbra and turning corners room without resizing the artwork.
                float pad = _Empty > .5 ? 1 : 1.48;
                v.vertex.xy *= pad;
                o.position = UnityObjectToClipPos(v.vertex);
                o.slot = (v.texcoord.xy - .5) * pad;
                float2 local = o.slot - float2(0, _Pose.x);
                float s, c;
                sincos(_Pose.y * (1 - _Sealed), s, c);
                o.uv = mul(float2x2(c, s, -s, c), local) + .5;
                o.opacity = _Visibility * (1 - smoothstep(.06, .24, _Time.y - _LastUpdate));
                return o;
            }

            half4 SampleArt(float2 p)
            {
                half4 art = tex2D(_MainTex, p + .5);
                art.a *= step(max(abs(p.x), abs(p.y)), .5);
                return half4(art.rgb * art.a, art.a);
            }

            // Inventory paintings have no mipmaps. Integrate across a screen pixel in
            // premultiplied colour so fine trim stays intact as the silhouette moves.
            half4 FilterArt(float2 uv)
            {
                float2 dx = ddx(uv) / 3;
                float2 dy = ddy(uv) / 3;
                half4 sum = 0;
                [unroll] for (int x = -1; x <= 1; x++)
                    [unroll] for (int y = -1; y <= 1; y++)
                        sum += SampleArt(uv + x * dx + y * dy);
                return sum / 9;
            }

            half4 ToyProp(half4 art, float2 uv, float2 fit)
            {
                // Paint in straight colour, then put a die-cut edge behind the silhouette.
                // Its width follows the slot even on narrow or very tall paintings.
                half3 paint = MiniatureGouache(MiniatureRGB(art.rgb / max(art.a, .001)));
                float2 d = fit * .048;
                half left = SampleArt(uv - float2(d.x, 0)).a;
                half right = SampleArt(uv + float2(d.x, 0)).a;
                half top = SampleArt(uv + float2(0, d.y)).a;
                half bottom = SampleArt(uv - float2(0, d.y)).a;
                half edge = max(max(left, right), max(top, bottom));
                half shine = saturate(art.a - .5 * (top + left));
                paint = lerp(paint, half3(1, .94, .69), shine * (.54 + .29 * _LampLight));
                half3 ink = lerp(half3(.07,.11,.22), half3(1,.84,.37), _Pose.w);
                half border = edge * (1 - art.a);
                return half4(MiniatureInk(paint) * art.a + MiniatureInk(ink) * border, art.a + border);
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (_Empty > .5)
                {
                    if (_RPMChildrenMode > .5)
                        return half4(.035, .14, .22, 1) * (.78 * (1 - smoothstep(.24, .5, length(i.slot))) * i.opacity);
                    return half4(1, .9, .73, 1) * (.35 * (1 - smoothstep(.28, .5, length(i.slot))) * i.opacity);
                }

                float2 p = i.uv - .5;
                float2 fit = max(float2(1 / _ImageAspect, _ImageAspect), 1);
                float2 uv = p * fit;
                half4 art = FilterArt(uv);

                if (_RPMChildrenMode > .5)
                    art = ToyProp(art, uv, fit);
                else
                {
                    // The light skims the upper edge of the painted silhouette, not its square tile.
                    float2 key = float2(-.027 + .16 * _Pose.y, .055) * fit;
                    float rim = saturate(art.a - .5 * (SampleArt(uv + key).a + SampleArt(uv + key * .55).a));
                    float warmth = _LampLight * (1 - _Sealed);
                    art.rgb *= lerp(half3(.72, .79, .92), half3(1.06, 1.01, .97), smoothstep(-.42, .24, p.y));
                    art.rgb += half3(1, .54, .14) * warmth * (.37 * rim + .032 * art.a * smoothstep(-.1, .46, p.y));
                }
                if (_HasPlate > .5)
                {
                    float2 plateUV = i.slot - float2(0, _Pose.x);
                    half4 plate = tex2D(_Plate, plateUV + .5);
                    plate.a *= step(max(abs(plateUV.x), abs(plateUV.y)), .5);
                    if (_RPMChildrenMode > .5)
                    {
                        // Round the quality badge behind the prop without clipping the artwork.
                        float corner = length(max(abs(plateUV) - .29, 0));
                        float aa = max(.004, .5 * fwidth(corner));
                        plate.a *= 1 - smoothstep(.20 - aa, .20 + aa, corner);
                        plate.rgb = lerp(plate.rgb, MiniatureInk(half3(.08,.14,.24)),
                            smoothstep(.15 - aa, .15 + aa, corner));
                    }
                    plate.rgb *= plate.a;
                    art += (1 - art.a) * plate;
                }
                if (_Sealed > .5)
                {
                    art.rgb = Luminance(art.rgb).xxx;
                    art *= .72;
                    // Crossed chain links and a brass lock stay in the same depth layer.
                    float2 q = abs(p * 28);
                    float chain = (1 - smoothstep(.7, 1.9, abs(q.x - q.y))) * (1 - smoothstep(9, 10, q.x));
                    half link = lerp(.04, .39, step(.44, frac((q.x + q.y) / 8)));
                    art = lerp(art, half4(link, link, link, 1), chain);
                    float lockBody = step(max(q.x / 3.5, abs(p.y * 28 + 1.5) / 2.5), 1);
                    float shackle = step(abs(length(float2(q.x, p.y * 28 - 1.5)) - 2), .65);
                    art = lerp(art, half4(.57, .24, .07, 1), max(lockBody, shackle));
                }
                if (_RPMChildrenMode > .5)
                {
                    float2 contact = (i.slot - float2(0, -.39)) / float2(.39, .095);
                    half shade = .48 * (1 - smoothstep(.30, 1, dot(contact, contact)));
                    return (art + half4(.02,.08,.17,1) * shade * (1 - art.a)) * i.opacity;
                }

                // A passing curl covers the lower edge, in the fixed frame of the cloud.
                float flow = i.slot.x * 6 + _Pose.z + _Time.y * 1.45;
                float crest = -.39 + .065 * sin(flow) + .034 * sin(2.3 * flow - _Time.y);
                float veil = (1 - smoothstep(crest - .13, crest + .11, i.slot.y)) * (1 - _Pose.w);
                half3 mist = lerp(half3(.26, .32, .44), half3(.52, .58, .67), .5 + .5 * sin(flow));
                art.rgb = lerp(art.rgb, mist * art.a, .5 * veil);
                art *= 1 - .18 * veil * (1 - _HasPlate);

                // Anchor the shadow to the vapour. It softens as the prop rises.
                float rise = saturate(.5 + _Pose.x * 6);
                float2 q = (i.slot - float2(.025, -.395)) / lerp(float2(.42, .115), float2(.52, .165), rise);
                float shadow = (1 - smoothstep(.04, 1, dot(q, q))) * lerp(.58, .30, rise);
                art += half4(.028, .024, .043, 1) * (shadow * (1 - art.a));
                return art * i.opacity;
            }
            ENDCG
        }
    }
}
