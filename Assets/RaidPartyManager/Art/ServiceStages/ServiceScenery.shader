Shader "Raid Party Manager/Service Scenery"
{
    Properties
    {
        [HideInInspector] _StageKey ("Front bar colour and position", Vector) = (1,1,1,-4.4)
        [HideInInspector] _StageBack ("Back bar colour and focus", Vector) = (1,1,1,-.6)
        [HideInInspector] _StageMist ("Mist colour and density", Vector) = (0,0,0,0)
        [HideInInspector] _MistHeight ("Low mist height", Float) = 1
        _MainTex ("Paint", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Surface ("Surface", Float) = 0
        _PlayingZ ("Playing area depth", Float) = 0
        _DepthWrite ("Depth write", Float) = 1
        _Desaturation ("Desaturation", Range(0,1)) = 0
        _CutoutThreshold ("Cutout threshold", Range(0,1)) = .025
        _Walk ("Walk pose", Vector) = (0,0,0,0)
        [HideInInspector] _MiniaturePainted ("Miniature illustration", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        CGINCLUDE
            #include "UnityCG.cginc"
            #include "../Stagecraft/ScenicPaint.cginc"
            #include "../Stagecraft/MiniaturePaint.cginc"
            #include "../Stagecraft/RidingFoam.cginc"
            #include "../Stagecraft/StageLighting.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST, _Color, _FireLight, _Walk, _RigWaveCel;
            float _Surface, _FlameTime, _FireRange, _BackEdge, _Desaturation, _CutoutThreshold, _ScenePaperCrop;
            float _MiniaturePainted;
            // See ServiceStage.Surface. Paper actors and merchandise always keep their art.
            #define PAPER_PROP 9
            #define STOCK 10
            struct vertex { float4 pos:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; };
            struct fragment { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; float3 normal:TEXCOORD2; float2 card:TEXCOORD3; };
            fragment vert(vertex v)
            {
                fragment o;
                if (_Surface == 4) // Only the top of the flame moves; the logs stay planted.
                    v.pos.x += pow(saturate(v.uv.y),2) * (.019*sin(_FlameTime*6+v.uv.y*8)+.012*sin(_FlameTime*9-v.uv.y*5));
                if (_Walk.z != 0)
                    v.pos.xy += GaitOffset(v.uv, _Walk);
                o.pos = UnityObjectToClipPos(v.pos);
                o.uv = TRANSFORM_TEX(v.uv,_MainTex);
                o.card = v.pos.xy + .5;
                o.world = mul(unity_ObjectToWorld,v.pos).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                return o;
            }
            half4 frag(fragment i):SV_Target
            {
                if (_ScenePaperCrop > .5) clip(min(i.card.y, 1 - i.card.y));
                if (_Surface == 3) // soft contact shadow
                    return half4(.021,.014,.018, _Color.a * (1-smoothstep(.08,1,length(i.uv*2-1))));
                if (_Surface == 5) // translucent amber atmosphere and rising sparks
                {
                    float2 p = i.uv;
                    float bloom = exp(-dot((p-float2(.5,.38))*float2(5,6),(p-float2(.5,.38))*float2(5,6)));
                    float sparks=0;
                    [unroll] for (int j=0;j<8;j++)
                    {
                        float t=frac(_FlameTime*(.32+.021*j)+j*.618);
                        float x=.5+.11*sin(j*13.7)+.08*t*sin(t*7+j);
                        float2 d=(p-float2(x,.28+t*.66))*float2(1,.85);
                        sparks+= (1-smoothstep(.001,.006,length(d)))*sin(t*3.14159);
                    }
                    return half4(1,.26+.34*saturate(sparks),.055,saturate(.20*bloom*_FireLight.w+sparks));
                }
                half4 artwork = tex2D(_MainTex, i.uv);
                if (_Surface == 0)
                    return half4(MiniatureSky(artwork.rgb, i.uv), artwork.a * _Color.a);
                float4 wave = _RigWaveCel.x > 0 ? _RigWaveCel : _MainTex_ST;
                float2 waterUV = _RigWaveCel.x > 0 ? i.card * wave.xy + wave.zw : i.uv;
                half4 ink = WithRidingFoam(artwork, waterUV, wave) * _Color;
                half luminance = dot(ink.rgb, half3(.299,.587,.114));
                ink.rgb = lerp(ink.rgb, half3(luminance,luminance,luminance), _Desaturation);
                bool mini = _Surface != 2 && _Surface != STOCK;
                if (mini)
                {
                    if (_MiniaturePainted > .5)
                    {
                        // Preserve the coloured backing of the extruded town cutouts.
                        if (_Surface != PAPER_PROP) ink.rgb = lerp(artwork.rgb, ink.rgb, .22);
                    }
                    else if (_Surface == 8 || _Surface == PAPER_PROP)
                        ink.rgb = MiniatureFlat(ink.rgb, _MainTex, i.uv, _MainTex_ST);
                    else
                    {
                        half3 paint = MiniatureGouache(MiniatureRGB(ink.rgb));
                        if (_Surface == 1)
                            paint = MiniatureBevel(paint, (i.uv - _MainTex_ST.zw) / max(abs(_MainTex_ST.xy), .0001));
                        ink.rgb = MiniatureInk(paint);
                    }
                }
                else if (_Surface == 8 || _Surface == STOCK) ink = SawnFlat(ink, _MainTex, i.uv);
                else if (_Surface == 1) ink.rgb = ScenicPigment(ink.rgb, i.uv);
                clip(ink.a-_CutoutThreshold);
                if (_Surface == 4) return half4(StageAir(ink.rgb, i.world), ink.a);
                bool paper = _Surface == 2 || _Surface == PAPER_PROP || _Surface == 8 || _Surface == STOCK;
                float3 n=paper ? float3(0,0,-1) : normalize(i.normal);
                float2 edgeDirection = mul((float3x3)unity_WorldToObject, BackLamp() - i.world).xy;
                half rim = paper ? CutEdge(_MainTex, i.uv, _MainTex_ST,
                    edgeDirection / max(.001, length(edgeDirection)), ink.a) : 0;
                float3 delta=_FireLight.xyz-i.world;
                float dist=length(delta);
                float pool=pow(saturate(1-dist/max(.01,_FireRange)),2)*_FireLight.w;
                float incidence=(_Surface==2 || _Surface==PAPER_PROP) ? .72 : .35+.65*abs(dot(n,delta/max(.01,dist)));
                half3 basePaint = ink.rgb;
                ink.rgb = StageExposure(ink.rgb, i.world, n, paper, rim)
                    + pool*incidence*(ink.rgb*float3(2.8,1.14,.30)+float3(.14,.045,.007));
                if (_Surface == 6)
                {
                    float edge = smoothstep(0,6.5,_BackEdge-i.world.z);
                    ink.rgb *= lerp(float3(.46,.62,.67),float3(1,1,1),edge);
                }
                half3 lit = StageAir(ink.rgb, i.world);
                return half4(mini ? lerp(basePaint, lit, .50) : lit, ink.a);
            }
        ENDCG

        Pass
        {
            Cull Off ZWrite [_DepthWrite] Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            ENDCG
        }

    }
}
