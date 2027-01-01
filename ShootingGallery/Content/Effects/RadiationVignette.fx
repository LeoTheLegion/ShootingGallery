// Full-screen radiation vignette — a SCENE ENTITY, not a post pass (CE 0.21.x render pipeline).
//
// It is drawn by a full-screen SpriteComponent (radiationOverlay, 1280x720) at ZLayer -2 — above the
// backdrop (-3), below the radioactive halos (-1) and every target (0). That placement is the whole
// point: because it sits behind the targets in normal scene order, the targets OCCLUDE it pixel-wise —
// a post pass would render on top of everything and tint the targets too. The vignette is a purely
// procedural radial falloff from screen center; it samples no texture. Its edge is feathered and
// warped by slow two-channel value noise driven by `Time`, plus a single traveling radial wave, so the
// border flows and ripples like liquid gas rather than sitting as a static frame. The shader scales
// the shape by `Intensity`
// (0..1) which ScreenFxComponent drives from the current radiation level via the overlay's
// ShaderComponent.
float4x4 Projection;

// 0 = no vignette, 1 = full. Driven by ScreenFxComponent from the director's radiation state.
float Intensity;

// Seconds since the scene loaded, driven by ScreenFxComponent (quantized to 50 ms steps
// there). Drives the domain-warp phase.
float Time;

struct VSInput
{
    float3 Position : POSITION;
    float4 Color : COLOR;
    float2 UV : TEXCOORD0;
};

struct VSOutput
{
    float4 Position : POSITION;
    float2 UV : TEXCOORD0;
};

VSOutput MainVS(VSInput input)
{
    VSOutput output;
    // Promote the 3-component stream position to a full clip-space vector (w = 1, no perspective).
    output.Position = mul(float4(input.Position, 1.0), Projection);
    output.UV = input.UV;
    return output;
}

// Smooth 2D value noise returning two independent channels: hash of the integer
// lattice cells, smoothstep-interpolated. The hash is frac(dot(cell, K) * C) —
// arithmetic only, no sin(). In ps_2_0 each sin() expands to a large polynomial
// (the sin()-hash version compiled to 120 arithmetic slots, over the 64 limit), so
// noise must stay trig-free; the traveling wave in MainPS is the only sin(). Both
// channels share one floor/fract/interpolation, and each hashes the shared dot
// product once with neighbour offsets folded into precomputed constants
// (frac(s*C + offset*C) == frac(frac(s*C) + frac(offset*C))). No loops, no textures.
float2 ValueNoise(float2 p)
{
    float2 ip = floor(p);
    float2 f = p - ip;
    float2 u = f * f * (3.0 - 2.0 * f);
    float2 base = frac(float2(dot(ip, float2(127.1, 311.7)), dot(ip, float2(269.5, 183.3))) * 43758.5453123);
    float4 h0 = frac(base.x + float4(0.0, 0.1091933297, 0.5738439094, 0.6830372401));
    float4 h1 = frac(base.y + float4(0.0, 0.9616648499, 0.3557445901, 0.3174094409));
    return float2(
        lerp(lerp(h0.x, h0.y, u.x), lerp(h0.z, h0.w, u.x), u.y),
        lerp(lerp(h1.x, h1.y, u.x), lerp(h1.z, h1.w, u.x), u.y));
}

float4 MainPS(VSOutput input) : COLOR
{
    // Distance from screen center in UV space (center is 0.5, 0.5). Normalized so the straight-edge
    // midpoint is ~1.0 and the corners reach ~1.41.
    float2 centered = (input.UV - 0.5) * 2.0;

    // Liquid domain warp: two independent noise channels (one shared lattice, two
    // hashes — the cheapest way to afford two warp axes in 64 slots) displace both
    // axes before measuring distance, so the feathered edge flows and ripples like a
    // surface rather than breathing as concentric rings.
    float2 warp = (ValueNoise(input.UV * 4.5 + Time * float2(0.05, 0.03)) - 0.5) * 0.12;
    float dist = length(centered + warp);

    // One slow traveling radial wave on top of the noise warp: ripples the edge outward
    // and inward at ~0.13 Hz. No fade is needed — below the shape's smoothstep band the
    // alpha is zero regardless of the wave, so the inner field is unaffected. Amplitude
    // kept low so the smoothstep feather stays smooth (no hard banding).
    float wave = sin(dist * 6.0 - Time * 0.8) * 0.03;

    // Radial falloff: faint near mid-frame, full toward the corners and outer edge. The wide
    // smoothstep band feather-softens the warped, rippling edge.
    float shape = smoothstep(0.72, 1.12, dist + wave);

    // Scale by the radiation intensity — ScreenFxComponent eases this up/down — and keep
    // the whole effect slightly transparent so the backdrop still shows through.
    float alpha = saturate(shape * Intensity * 0.85);

    // Sickly radioactive green (matches the game's accent hue).
    float3 baseColor = float3(0.35, 1.0, 0.4);

    // PREMULTIPLIED output: CE draws post passes with BlendState.AlphaBlend (One, InverseSourceAlpha),
    // which expects rgb already scaled by alpha. Emitting straight color+alpha instead makes SpriteBatch
    // add the full base color to every pixel regardless of alpha — the earlier full-screen green wash.
    return float4(baseColor * alpha, alpha);
}

technique RadiationVignetteTechnique
{
    pass RadiationVignettePass
    {
        // SM 2.0 profile: the cross-platform target MonoGame DesktopGL/ANGLE compiles to (the
        // WindowsDX-only vs_4_0_level_9_1 profile rejects the COLOR output semantic here).
        VertexShader = compile vs_2_0 MainVS();
        PixelShader  = compile ps_2_0 MainPS();
    }
}
