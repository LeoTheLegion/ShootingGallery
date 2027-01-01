// Full-screen radiation vignette — a SCENE ENTITY, not a post pass (CE 0.21.x render pipeline).
//
// It is drawn by a full-screen SpriteComponent (radiationOverlay, 1280x720) at ZLayer -2 — above the
// backdrop (-3), below the radioactive halos (-1) and every target (0). That placement is the whole
// point: because it sits behind the targets in normal scene order, the targets OCCLUDE it pixel-wise —
// a post pass would render on top of everything and tint the targets too. The vignette shape is a
// radial falloff from screen center; the carrier art (radiation_overlay.png) is only a soft modulator
// for its rad symbols and smoke. The shader scales the shape by a slow radial wave and by `Intensity`
// (0..1) which ScreenFxComponent drives from the current radiation level via the overlay's
// ShaderComponent. The wave breathes the border in and out with `Time` so the radiation reads as living
// gas rather than a static frame.
float4x4 Projection;

// 0 = no vignette, 1 = full. Driven by ScreenFxComponent from the director's radiation state.
float Intensity;

// Seconds since the scene loaded, driven by ScreenFxComponent. Drives the wave phase.
float Time;

// UV offset applied to the carrier-art sample only (default 0,0). The radial vignette
// itself stays centered on the unshifted input.UV (0.5, 0.5), so the shape remains symmetric.
// A negative x shifts the art's sampled position leftward; game_scene.xml sets -0.0086
// (~11 px on a 1280x720 screen).
float2 TexOffset = float2(0.0, 0.0);

sampler VignetteTex;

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

float4 MainPS(VSOutput input) : COLOR
{
    // Distance from screen center in UV space (center is 0.5, 0.5). Normalized so the straight-edge
    // midpoint is ~1.0 and the corners reach ~1.41.
    float2 centered = input.UV - 0.5;
    float dist = length(centered * 2.0);

    // Sample the carrier art with the shifted UV (the radial term above still uses the
    // unshifted input.UV, so the vignette shape stays centered at 0.5, 0.5). Clamp for
    // the fetch so an out-of-range coordinate stays in-bounds; inBounds records whether
    // the unclamped shifted UV was inside [0, 1] on both axes.
    float2 shiftedUV = input.UV + TexOffset;
    float2 sampleUV = clamp(shiftedUV, 0.0, 1.0);
    float inBounds = step(0.0, shiftedUV.x) * step(shiftedUV.x, 1.0)
                   * step(0.0, shiftedUV.y) * step(shiftedUV.y, 1.0);
    float4 src = tex2D(VignetteTex, sampleUV);

    // Radial falloff: faint near mid-frame, full toward the corners and outer edge. The carrier
    // art (binary-ish alpha) only soft-modulates the shape, so its hard step no longer sets the edge.
    // Where the shifted sample falls outside the texture (e.g. the left edge for a negative
    // TexOffset.x, whose clamped texel is in the PNG's transparent left columns), use the radial
    // term alone instead of the texture alpha so the left edge stays fully covered. The right
    // edge samples inside the texture, where the PNG is fully opaque.
    float shape = smoothstep(0.7, 1.05, dist) * lerp(1.0, src.a, 0.35 * inBounds);

    // Slow radial wave: rings of stronger/weaker green travel outward from the center, so
    // the border breathes instead of sitting as a static frame. 0.65..1.0 keeps the wave
    // a shimmer, not a blink.
    float wave = 0.65 + 0.35 * (0.5 + 0.5 * sin(dist * 14.0 - Time * 3.0));

    // Scale by the radiation intensity — ScreenFxComponent eases this up/down — and keep
    // the whole effect slightly transparent so the backdrop still shows through.
    float alpha = saturate(shape * wave * Intensity * 0.85);

    // Sickly radioactive green (matches the game's accent hue), faintly tinted by the
    // carrier art's own green so the gas keeps its smoky character.
    float3 baseColor = float3(0.35, 1.0, 0.4) * (0.85 + 0.3 * dot(src.rgb, float3(0.299, 0.587, 0.114)));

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
        // WindowsDX-only vs_4_0_level_9_1 profile rejects the COLOR output semantic + tex2D here).
        VertexShader = compile vs_2_0 MainVS();
        PixelShader  = compile ps_2_0 MainPS();
    }
}
