// Full-screen black vignette as a scene entity, not a post pass: drawn behind targets so
// they occlude it, and always on at fixed Strength. See docs/black-vignette.md.
float4x4 Projection;

// Peak edge opacity (0-1); fixed in game_scene.xml.
float Strength;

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
    output.Position = mul(float4(input.Position, 1.0), Projection); // w=1, no perspective.
    output.UV = input.UV;
    return output;
}

float4 MainPS(VSOutput input) : COLOR
{
    // Distance from UV center: 0 at center, ~1.0 at edge midpoints, ~1.41 at corners.
    float2 centered = mad(2.0, input.UV, -1.0);
    float dist = sqrt(dot(centered, centered));

    // Smoothstep falloff: transparent below 0.6, full by 1.0.
    float t = saturate(mad(dist, 2.5, -1.5));
    float shape = t * t * mad(t, -2.0, 3.0);

    float alpha = saturate(shape * Strength);

    // Premultiplied black; alpha gates backdrop darkening under AlphaBlend.
    return float4(0.0, 0.0, 0.0, alpha);
}

technique BlackVignetteTechnique
{
    pass BlackVignettePass
    {
        // SM 2.0: cross-platform DesktopGL/ANGLE target; higher profiles reject COLOR here.
        VertexShader = compile vs_2_0 MainVS();
        PixelShader  = compile ps_2_0 MainPS();
    }
}
