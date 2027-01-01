// Full-screen radiation vignette — a SCENE ENTITY, not a post pass (CE 0.21.x render pipeline).
//
// It is drawn by a full-screen SpriteComponent (radiationOverlay, 1280x720) at ZLayer -2 — above the
// backdrop (-3), below the radioactive halos (-1) and every target (0). That placement is the whole
// point: because it sits behind the targets in normal scene order, the targets OCCLUDE it pixel-wise —
// a post pass would render on top of everything and tint the targets too. The vignette is a purely
// procedural radial falloff from screen center; it samples no texture. Its edge is feathered and
// warped by slow two-step domain-warped value noise driven by `Time`, so the
// border flows and churns like liquid gas rather than sitting as a static frame. The shader scales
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

// Shared hash, evaluated on all four lattice corners at once. Arithmetic
// only, no sin(): in ps_2_0 each sin() expands to a large polynomial (the
// sin()-hash version compiled to 120 arithmetic slots, over the 64 limit),
// so the shader is trig-free (no wave term either). cx / cy hold the four corner coordinates
// (ip), (ip+(1,0)), (ip+(0,1)),
// (ip+(1,1)) in components x, y, z, w, so each component hashes its own
// integer coordinate; the hash itself is one float4 multiply / add / frac
// per operation, which ps_2_0 counts as a single instruction (four scalar
// hash calls cost 16 slots, the vector form 4). The hash is
// frac(cell.x * k.x + cell.y * k.y): the integer parts of the classic dot
// hash are discarded, so only the fractional residues remain (127.1 /
// 311.7 multiplied by 43758.5453123 reduce to 0.1091933297 /
// 0.5738439094). The products stay O(cell
// magnitude) instead of O(5.5e6 * cell), so no mantissa bits are lost and
// a shared edge evaluates bit-identically from either side, because both
// neighbouring calls run the identical (ip.x + offset) * k + (ip.y +
// offset) * k arithmetic for that corner.
float4 HashCorners(float4 cx, float4 cy, float2 k)
{
    return frac(mad(cx, k.x, cy * k.y));
}

// Single-channel value noise (no texture sampling). The previous closed-form
// 5-tap cross blur (center plus +/-0.015 UV, applied as a (h^2/5)*(Vxx+Vyy)
// correction from the corner hashes) no longer fits ps_2_0: hashing every
// corner from its own integer coordinate costs more than the single
// per-cell hash it replaces, and restoring the correction puts MainPS at
// 66 of 64 arithmetic slots. The blur is therefore dropped; the quintic
// fade still makes the warp C2 across cell edges, and the smoothstep
// feather in MainPS softens the edge on its own.
//
// Continuity: each of the four lattice corners is hashed from its OWN
// integer coordinate (ip, ip+(1,0), ip+(0,1), ip+(1,1)) through the shared
// HashCorners function. A neighbouring cell therefore computes the
// identical value for the shared edge's corners (the hash uses
// only the fractional residues of the dot coefficients, so the products
// never lose mantissa bits to a large multiplier), and with the quintic
// fade (whose first and second derivatives vanish at f = 0 and 1) the
// surface is C2 across every cell edge. Deriving all four corners from one
// per-cell hash via additive offsets breaks this: frac(base + offset)
// does not reproduce the neighbouring cell's independently rounded hash
// in float32, so the noise jumped at every cell boundary (square boxes).
// No loops, no textures.
float ScalarNoise(float2 p)
{
    float2 ip = floor(p);
    float2 f = frac(p);
    // Quintic fade 6f^5 - 15f^4 + 10f^3 in Horner form: a = 6f - 15,
    // a = f * a + 10, q = f * f * (f * a) = f^3 * (6f^2 - 15f + 10) —
    // 4 vector ops. Its first and second derivatives vanish at f = 0 and
    // 1, so the interpolated surface is C2 across lattice-cell edges.
    float2 a = mad(6.0, f, -15.0);
    a = mad(f, a, 10.0);
    a *= f;
    float2 q = a * f * f;
    // Corner hashes in order: (0,0), (1,0), (0,1), (1,1). HashCorners
    // evaluates the hash on each of the four integer corners at once.
    float4 cx = ip.x + float4(0.0, 1.0, 0.0, 1.0);
    float4 cy = ip.y + float4(0.0, 0.0, 1.0, 1.0);
    float4 h = HashCorners(cx, cy, float2(0.1091933297, 0.5738439094));
    // x-lerp pairs .x/.y and .z/.w, then the y-lerp pairs the two
    // results. Scalar lerps only — no swizzled float2 constructors,
    // which the ps_2_0 compiler turns into extra shuffle arithmetic.
    float bot = lerp(h.x, h.y, q.x);
    float top = lerp(h.z, h.w, q.x);
    return lerp(bot, top, q.y);
}

// Noise-warped distance from the screen center (0.5, 0.5) for one UV sample.
// Liquid domain warp, chained in two steps: the first noise sample (higher
// frequency, drifting one way) displaces the second sample's input at a
// lower frequency, so the second field's large soft blobs fold around the
// first field's finer structure instead of sitting as a static pattern.
// Both samples use the same lattice-continuous ScalarNoise, so the warped
// edge stays C2 across cell edges. The two drifts are slow and in different
// directions (one toward +x/-y, one toward -x/+y) for coherent churning
// rather than jitter. Each layer is centered on 0.5 before use, so the
// combined displacement reaches about +/-0.13 in x and +/-0.14 in y — a
// moderate increase over the old single layer's +/-0.06.
float NoiseWarpedDistance(float2 uv, float2 centered)
{
    float n1 = ScalarNoise(mad(uv, 4.5, Time * float2(0.045, -0.028)));
    float c1 = n1 - 0.5;
    // Second sample at lower frequency, fed by c1 so its field folds
    // around the first layer. Its displacement runs along (0.7, 1.0),
    // over the first layer's (1.0, 0.6) direction, so the edge still
    // deforms in both axes. ScalarNoise for both layers is what keeps
    // the two-step warp inside ps_2_0's 64 arithmetic slots.
    float m = ScalarNoise(mad(c1, 1.4, mad(uv, 2.3, Time * float2(-0.022, 0.031))));
    float2 warp = c1 * float2(0.10, 0.06) + (m - 0.5) * float2(0.09, 0.13);
    float2 d = centered + warp;
    return sqrt(dot(d, d));
}

float4 MainPS(VSOutput input) : COLOR
{
    // Here the warp and feather are applied once. Distance from screen center in UV
    // space is normalized so the straight-edge midpoint is ~1.0 and the
    // corners reach ~1.41.
    float2 centered = mad(2.0, input.UV, -1.0);
    float dist = NoiseWarpedDistance(input.UV, centered);

    // No radial wave term: concentric ripples read as waves, not liquid.
    // The two-step domain warp alone deforms the edge, and dropping the
    // wave also frees arithmetic slots for the second noise evaluation
    // while staying within the ps_2_0 64-slot limit.

    // Radial falloff: faint near mid-frame, full toward the corners and outer edge. The wide
    // smoothstep band feather-softens the warped edge.
    float t = saturate(mad(dist, 2.5, -1.8));
    float shape = t * t * mad(t, -2.0, 3.0);

    // Scale by the radiation intensity — ScreenFxComponent eases this up/down — and keep
    // the whole effect slightly transparent so the backdrop still shows through.
    float alpha = saturate(shape * (Intensity * 0.85));

    // Sickly radioactive green (matches the game's accent hue).
    // PREMULTIPLIED output: CE draws post passes with BlendState.AlphaBlend (One, InverseSourceAlpha),
    // which expects rgb already scaled by alpha. Emitting straight color+alpha instead makes SpriteBatch
    // add the full base color to every pixel regardless of alpha — the earlier full-screen green wash.
    return alpha * float4(0.35, 1.0, 0.4, 1.0);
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
