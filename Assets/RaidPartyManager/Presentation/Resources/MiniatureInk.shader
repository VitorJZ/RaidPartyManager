Shader "Hidden/RaidPartyManager/MiniatureInk"
{
    Properties { _MainTex ("Artwork", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "../../Art/Stagecraft/MiniaturePaint.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            float4 SampleInk(float2 uv)
            {
                float2 inset = abs(_MainTex_TexelSize.xy) * .5;
                float4 c = tex2D(_MainTex, clamp(uv, inset, 1 - inset));
                c.rgb = MiniatureRGB(c.rgb);
                return c;
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float4 c = SampleInk(i.uv);
                float2 delta = abs(_MainTex_TexelSize.xy);
                float4 w = SampleInk(i.uv - float2(delta.x, 0));
                float4 e = SampleInk(i.uv + float2(delta.x, 0));
                float4 s = SampleInk(i.uv - float2(0, delta.y));
                float4 n = SampleInk(i.uv + float2(0, delta.y));

                // Wash away high-frequency grain without pulling black transparent pixels into the illustration.
                float3 average = (w.rgb*w.a + e.rgb*e.a + s.rgb*s.a + n.rgb*n.a + 2*c.rgb)
                    / (w.a + e.a + s.a + n.a + 2);
                const float3 luma = float3(.213, .715, .072);
                float y = dot(c.rgb, luma);
                float grain = dot(average, luma) - y;
                float3 color = lerp(c.rgb, average, .8 * (1 - smoothstep(.025, .13, abs(grain))));

                // Broad enamel colour bands, warm sunlit faces and cool marine shadows.
                float light = dot(color, luma);
                float band = (floor(7 * light) + smoothstep(.26, .74, frac(7 * light))) / 7;
                color = lerp(light, band, .68) + (color - light) * 1.28;
                // Use the same pigment palette as the stage, but keep the contrast of printed labels.
                color = lerp(color, MiniatureGouache(color), .54);

                // A tiny raised bevel on opaque cutouts. Preserve the original alpha, even for soft VFX.
                float rim = saturate(c.a - min(min(w.a, e.a), min(n.a, s.a)));
                float bevel = max(s.a - n.a, e.a - w.a);
                float ink = max(smoothstep(.05, .2, grain) * .42, rim * .8);
                color = lerp(color, float3(.09, .155, .215), ink);
                color = lerp(color, float3(1, .93, .67), .61 * saturate(bevel) * rim);
                return float4(MiniatureInk(color), c.a);
            }
            ENDCG
        }
    }
}
