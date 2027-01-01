// Full-screen radiation vignette — a SCENE ENTITY, not a post pass (CE 0.21.x render pipeline).
//
// It is drawn by a full-screen SpriteComponent (radiationOverlay, 1280x720) at ZLayer -2 — above the
// backdrop (-3), below the radioactive halos (-1) and every target (0). That placement is the whole
// point: because it sits behind the targets in normal scene order, the targets OCCLUDE it pixel-wise —
// a post pass would render on top of everything and tint the targets too. The vignette is a purely
// procedural radial falloff from screen center; it samples no texture. Its edge is feathered and
// gently warped by a low-frequency domain warp driven by `Time`, so the border flows and ripples
// like liquid gas rather than sitting as a static frame. The shader scales the shape by `Intensity`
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

float4 MainPS(VSOutput input) : COLOR
{
    // Distance from screen center in UV space (center is 0.5, 0.5). Normalized so the straight-edge
    // midpoint is ~1.0 and the corners reach ~1.41.
    float2 centered = (input.UV - 0.5) * 2.0;

    // Liquid domain warp: displace the centered UV before measuring distance, so the feathered
    // edge flows and ripples like a surface rather than breathing as concentric rings. Three
    // slow, low-amplitude sine/cosine terms at different directions and frequencies (<= 2.2
    // cycles across the frame, drift <= 0.29/s) displace both axes; each trig result is reused
    // for both axes to stay inside the ps_2_0 64-instruction limit.
    float w1 = sin(dot(centered, float2(1.6, 0.9)) + Time * 0.22);
    float w2 = cos(dot(centered, float2(-1.1, 1.4)) - Time * 0.15);
    float w3 = sin(dot(centered, float2(2.2, -1.7)) - Time * 0.29);
    float2 warp = float2(0.055, 0.040) * w1
                + float2(-0.045, 0.055) * w2
                + float2(0.025, -0.025) * w3;
    float dist = length(centered + warp);

    // Radial falloff: faint near mid-frame, full toward the corners and outer edge. The wide
    // smoothstep band feather-softens the warped edge.
    float shape = smoothstep(0.72, 1.12, dist);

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
