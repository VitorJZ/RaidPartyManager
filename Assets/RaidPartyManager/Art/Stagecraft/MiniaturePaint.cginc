#ifndef RPM_MINIATURE_PAINT
#define RPM_MINIATURE_PAINT

// Set globally, never as a material property. The same set may stay alive during a scene roll.
float _RPMChildrenMode;

// Paint swatches below use perceptual RGB. Convert only at the edges of the paint pass.
half3 MiniatureRGB(half3 paint)
{
    #ifndef UNITY_COLORSPACE_GAMMA
        return LinearToGammaSpace(paint);
    #else
        return paint;
    #endif
}
half3 MiniatureInk(half3 rgb)
{
    #ifndef UNITY_COLORSPACE_GAMMA
        return GammaToLinearSpace(saturate(rgb));
    #else
        return saturate(rgb);
    #endif
}

half3 MiniatureSky(half3 ink, float2 uv)
{
    // Use the painting's coordinates (including the cloth offset), so lights travel
    // with their windows during a camera move, rather than sliding across the screen.
    float t = _Time.y;
    half lamp = smoothstep(.54, .93, ink.r) * smoothstep(.15, .48, ink.g - ink.b);
    half pulse = sin(t * 1.55 + dot(uv, float2(32, 9))) * .65 + sin(t * 2.4 + 7 * uv.y) * .35;
    ink += lamp * half3(.060, .047, .019) * pulse;

    // A handful of gold, four-point motes in the painted distance.
    float2 cells = uv * float2(15, 8);
    float2 id = floor(cells);
    float seed = frac(52.982 * frac(dot(id, float2(.06711056, .00583715))));
    float time = t * (.58 + .47 * seed) + seed * 43;
    float2 offset = .19 * sin(float2(time * .43, time * .67) + float2(seed * 31, 1.7));
    float2 p = abs(frac(cells) - .5 - offset) * float2(1.42, .94);
    float glint = smoothstep(.12, .95, sin(time)) * step(.82, seed);
    float ray = 1 - smoothstep(.022, .067, p.x + p.y + 70 * p.x * p.y);
    float glow = .17 * (1 - smoothstep(.015, .16, length(p)));
    return lerp(ink, half3(1, .88, .56), glint * (.87 * ray + glow));
}

// Compress busy texture grain into broad, softly stepped bands of opaque gouache.
// Warm midtones belong to wood, cooler ones to slate and oxidised metal.
half3 MiniatureGouache(half3 rgb)
{
    half y = dot(rgb, half3(.26, .58, .16));
    half warm = smoothstep(-.01, .12, rgb.r - rgb.b);
    half3 mid = lerp(half3(.28,.53,.62), half3(.81,.43,.21), warm);
    half3 light = lerp(half3(.77,.96,.96), half3(1,.84,.48), warm);
    half3 paint = lerp(half3(.105,.105,.215), mid, smoothstep(.035, .39, y));
    paint = lerp(paint, light, smoothstep(.34, .79, y));
    return lerp(paint, rgb * 1.13 + (rgb - y) * .52, .48);
}

// Signed distance in pixels to the nearest sides of a face. Suppress accents on
// thin mesh strips that would otherwise be entirely occupied by a bevel.
half3 MiniatureBevel(half3 paint, float2 uv)
{
    float2 d = max(fwidth(uv), .0001);
    float2 edge = min(uv, 1 - uv) / d;
    float border = min(edge.x, edge.y);
    float width = step(.00011, min(d.x, d.y)) * (1 - smoothstep(.065, .19, max(d.x, d.y)));
    float facing = saturate(.52 + (uv.y - uv.x) * .8);
    float stripe = (1 - smoothstep(1.3, 3.4, border)) * width;
    paint = lerp(paint, half3(1,.83,.50), stripe * facing * .51);
    return lerp(paint, half3(.085,.078,.17), (1 - smoothstep(.12, 1.3, border)) * width * .70);
}

// Two pairs of opposite taps locate the silhouette and pick out lit details.
// Constrain sampling to the current cel on animated strips.
half3 MiniatureFlat(half3 ink, sampler2D sheet, float2 uv, float4 bounds)
{
    float2 extent = abs(bounds.xy);
    float2 pixel = min(fwidth(uv), extent * .017);
    float2 lo = min(bounds.zw, bounds.zw + bounds.xy) + pixel * .5;
    float2 hi = lo + extent - pixel;
    float2 dx = float2(pixel.x * 1.6, 0);
    float2 dy = float2(0, pixel.y * 1.6);
    half4 left = tex2D(sheet, clamp(uv - dx, lo, hi));
    half4 right = tex2D(sheet, clamp(uv + dx, lo, hi));
    half4 top = tex2D(sheet, clamp(uv + dy, lo, hi));
    half4 bottom = tex2D(sheet, clamp(uv - dy, lo, hi));
    half outside = 1 - min(min(left.a, right.a), min(top.a, bottom.a));
    half diff = dot(top.rgb + left.rgb - bottom.rgb - right.rgb, half3(.13,.29,.08));
    half3 paint = MiniatureGouache(MiniatureRGB(ink));
    paint += half3(.24,.17,.08) * saturate(diff * 2.5);
    paint *= 1 - .26 * smoothstep(.08, .32, -diff);
    return MiniatureInk(lerp(paint, half3(.105,.088,.20), outside * .92));
}

half3 MiniatureVelvet(half light, half trim)
{
    half3 fabric = lerp(half3(.072,.105,.24), half3(.044,.43,.47), smoothstep(.31,.76,light));
    fabric = lerp(fabric, half3(.23,.72,.68), smoothstep(.73,1.11,light));
    half3 gold = lerp(half3(.71,.34,.13), half3(1,.86,.47), saturate(light));
    return lerp(fabric, gold, trim);
}
#endif
