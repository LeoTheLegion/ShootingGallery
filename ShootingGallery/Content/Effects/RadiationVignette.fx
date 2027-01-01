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

// Quintic fade 6f^5 - 15f^4 + 10f^3. Its first and second derivatives vanish
// at f = 0 and 1, so the interpolated surface is C2 across lattice-cell
// edges — unlike smoothstep (only C1), it leaves no visible cell-edge steps.
// q''(f) = 60f(2f^2 - 3f + 1) = 60f(1 - f)(1 - 2f).
float Quintic(float f)
{
    float f2 = f * f;
    return f2 * f * (f * (6.0 * f - 15.0) + 10.0);
}

// Shared hash, evaluated on all four lattice corners at once. Arithmetic
// only, no sin(): in ps_2_0 each sin() expands to a large polynomial (the
// sin()-hash version compiled to 120 arithmetic slots, over the 64 limit),
// so the shader is trig-free: the traveling wave in MainPS is a triangle
// wave for the same reason. cx / cy hold the four corner coordinates
// (ip), (ip+(1,0)), (ip+(0,1)),
// (ip+(1,1)) in components x, y, z, w, so each component hashes its own
// integer coordinate; the hash itself is one float4 multiply / add / frac
// per operation, which ps_2_0 counts as a single instruction (four scalar
// hash calls cost 16 slots, the vector form 4). The hash is
// frac(cell.x * k.x + cell.y * k.y): the integer parts of the classic dot
// hash are discarded, so only the fractional residues remain (127.1 /
// 311.7 multiplied by 43758.5453123 reduce to 0.1091933297 /
// 0.5738439094; channel 1 uses the different residues 0.9616648499 /
// 0.3557445901 of the 269.5 / 183.3 dot hash). The products stay O(cell
// magnitude) instead of O(5.5e6 * cell), so no mantissa bits are lost and
// a shared edge evaluates bit-identically from either side, because both
// neighbouring calls run the identical (ip.x + offset) * k + (ip.y +
// offset) * k arithmetic for that corner.
float4 HashCorners(float4 cx, float4 cy, float2 k)
{
    return frac(cx * k.x + cy * k.y);
}

// Two-channel value noise (no texture sampling). The previous closed-form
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
// Both channels share the floor/frac of p. No loops, no textures.
float2 ValueNoise(float2 p)
{
    float2 ip = floor(p);
    float2 f = frac(p);
    float qx = Quintic(f.x);
    float qy = Quintic(f.y);
    // Corner hashes in order: (0,0), (1,0), (0,1), (1,1), per channel.
    // HashCorners evaluates the shared hash on each of the four integer
    // corners; the two channels differ only in the residue pair.
    float4 cx = ip.x + float4(0.0, 1.0, 0.0, 1.0);
    float4 cy = ip.y + float4(0.0, 0.0, 1.0, 1.0);
    float4 h0 = HashCorners(cx, cy, float2(0.1091933297, 0.5738439094));
    float4 h1 = HashCorners(cx, cy, float2(0.9616648499, 0.3557445901));
    float4 xInterp = lerp(float4(h0.x, h1.x, h0.z, h1.z),
                          float4(h0.y, h1.y, h0.w, h1.w), qx);
    float2 noise = lerp(float2(xInterp.x, xInterp.y),
                        float2(xInterp.z, xInterp.w), qy);
    return noise;
}

// Noise-warped distance from the screen center (0.5, 0.5) for one UV sample.
// Liquid domain warp: two noise channels (one shared lattice and hash, two
// residue pairs — the cheapest way to afford two warp axes in 64 slots)
// displace both axes before measuring distance, so the edge flows and
// ripples like a surface rather than breathing as concentric rings.
float NoiseWarpedDistance(float2 uv, float2 centered)
{
    float2 warp = 0.12 * ValueNoise(uv * 4.5 + Time * float2(0.05, 0.03)) - 0.06;
    return length(centered + warp);
}

float4 MainPS(VSOutput input) : COLOR
{
    // Here the wave and feather are applied once. Distance from screen center in UV
    // space is normalized so the straight-edge midpoint is ~1.0 and the
    // corners reach ~1.41.
    float2 centered = 2.0 * input.UV - 1.0;
    float dist = NoiseWarpedDistance(input.UV, centered);

    // One slow traveling radial wave on top of the noise warp: ripples the edge outward
    // and inward at ~0.13 Hz. No fade is needed — below the shape's smoothstep band the
    // alpha is zero regardless of the wave, so the inner field is unaffected. Amplitude
    // kept low so the smoothstep feather stays smooth (no hard banding).
    float wave = 0.03 - 0.06 * abs(frac(dist * 0.95492966 - Time * 0.12732395) * 2.0 - 1.0);

    // Radial falloff: faint near mid-frame, full toward the corners and outer edge. The wide
    // smoothstep band feather-softens the warped, rippling edge.
    float t = clamp((dist + wave - 0.72) * 2.5, 0.0, 1.0);
    float shape = t * t * (t * -2.0 + 3.0);

    // Scale by the radiation intensity — ScreenFxComponent eases this up/down — and keep
    // the whole effect slightly transparent so the backdrop still shows through.
    float alpha = saturate(shape * (Intensity * 0.85));

    // Sickly radioactive green (matches the game's accent hue), written out
    // so the green channel (1.0 * alpha) needs no multiply.

    // PREMULTIPLIED output: CE draws post passes with BlendState.AlphaBlend (One, InverseSourceAlpha),
    // which expects rgb already scaled by alpha. Emitting straight color+alpha instead makes SpriteBatch
    // add the full base color to every pixel regardless of alpha — the earlier full-screen green wash.
    return float4(0.35 * alpha, alpha, 0.4 * alpha, alpha);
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
