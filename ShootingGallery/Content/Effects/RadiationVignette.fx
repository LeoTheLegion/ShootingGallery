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

// Second-derivative kernel for the blur correction below. The exact
// Quintic'' (60f(1 - f)(1 - 2f)) and this linear form share the sign and
// the zero at f = 0.5, and both are bounded by ~6; the correction itself
// is only ~0.007 in noise, so the kernel only needs to be qualitatively
// right, and the linear form costs two slots instead of six. The factor 4
// is folded into the 0.003645 coefficient at the use site.
float QuinticSecond(float f)
{
    return 1.0 - 2.0 * f;
}

// Two-channel value noise, blurred over a 5-tap cross (center plus +/-0.015
// UV on each axis, i.e. +/-0.0675 in noise coordinates at the caller's 4.5
// scale; no texture sampling). Re-evaluating the full hash at five points
// compiles to 227 of 64 arithmetic slots, so the tap average of the warped
// distance is applied at the noise level instead, in closed form. For a
// surface V, the symmetric cross average expands as
//   avg = V + (h^2 / 5) * (Vxx + Vyy) + O(h^4),  h = 0.0675,
// and the O(h^4) remainder is ~1e-4 in the fade (q'''' <= 360, h^4 = 2e-5).
// Vxx / Vyy follow from the corner hashes and QuinticSecond: Vxx is
// QuinticSecond(fx) times the bottom-row x-difference of the corners (the
// top row changes the correction by at most ~0.004 in noise), and vice
// versa for Vyy. Blurring the warp (hence the distance and feathered mask)
// this way keeps one hash evaluation in budget, unlike the literal
// five-tap re-evaluation (227 of 64 arithmetic slots) or the
// separable-fade factorisation (111 slots). The hash is
// frac(dot(cell, K) * C) — arithmetic only, no sin(); in ps_2_0 each sin()
// expands to a large polynomial (the sin()-hash version compiled to 120
// arithmetic slots, over the 64 limit), so the shader is trig-free: the
// traveling wave in MainPS is a triangle wave for the same reason. Both
// channels share one floor/frac, and each hashes the shared dot product
// once with neighbour offsets folded into precomputed constants
// (frac(s*C + offset*C) == frac(frac(s*C) + frac(offset*C))).
// No loops, no textures.
float2 ValueNoise(float2 p)
{
    float2 ip = floor(p);
    float2 f = frac(p);
    float qx = Quintic(f.x);
    float qy = Quintic(f.y);
    float base = frac((ip.x * 127.1 + ip.y * 311.7) * 43758.5453123);
    float4 h0 = frac(base + float4(0.0, 0.1091933297, 0.5738439094, 0.6830372401));
    float4 h1 = frac(base + float4(0.5, 0.4616648499, 0.8557445901, 0.8174094409));
    float4 xInterp = lerp(float4(h0.x, h1.x, h0.z, h1.z),
                          float4(h0.y, h1.y, h0.w, h1.w), qx);
    float2 noise = float2(lerp(xInterp.x, xInterp.z, qy),
                          lerp(xInterp.y, xInterp.w, qy));
    // 5-tap cross average, closed form: V += (h^2/5) * (Vxx + Vyy),
    // h^2/5 = 0.00091125 for h = 0.0675. The corner differences use the
    // bottom/left rows only (the q-interpolation between rows changes the
    // correction by at most ~0.004 in noise, below the correction itself).
    float2 dxx = QuinticSecond(f.x) * float2(h0.y - h0.x, h1.y - h1.x);
    float2 dyy = QuinticSecond(f.y) * float2(h0.z - h0.x, h1.z - h1.x);
    return noise + (dxx + dyy) * 0.003645;
}

// Noise-warped distance from the screen center (0.5, 0.5) for one UV sample.
// Liquid domain warp: two noise channels (one shared lattice and hash, two
// offset tables — the cheapest way to afford two warp axes in 64 slots)
// displace both axes before measuring distance, so the edge flows and
// ripples like a surface rather than breathing as concentric rings.
float NoiseWarpedDistance(float2 uv, float2 centered)
{
    float2 warp = 0.12 * ValueNoise(uv * 4.5 + Time * float2(0.05, 0.03)) - 0.06;
    return length(centered + warp);
}

float4 MainPS(VSOutput input) : COLOR
{
    // The warp's 5-tap blur (center plus +/-0.015 UV on each axis, applied
    // inside ValueNoise in closed form) softens the warped edge; here the
    // wave and feather are applied once. Distance from screen center in UV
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
