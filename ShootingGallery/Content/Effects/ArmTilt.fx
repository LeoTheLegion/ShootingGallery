// Fake-perspective tilt for a single sprite (CE 0.21.0 render pipeline).
//
// Game-only effect: no CE/engine changes and no true perspective divide. The tilt is faked
// with a vertex shear along Y (see MainVS) plus edge shading (see MainPS), so the quad reads
// as leaning / receding without any projective transform.
//
// Applied to the mutated-arm sprites by MutantArmComponent (a ShaderComponent added in code).
// Effects are applied at SpriteBatch.Begin, so the render pipeline groups entities by effect
// and opens a dedicated Begin/End for this shader. MutantArmComponent quantizes Tilt to 4px,
// DepthShade to 0.05 steps, and Foreshorten to 0.02 rad steps, so arms at similar aim angles
// batch together.
//
// Tilt = 0, DepthShade = 0, and Foreshorten = 0 renders identical to the flat sprite: the
// vertex displacement is exactly zero and the pixel shade factor is exactly 1 (and RGB is
// passed through unscaled).
//
// Convention (see docs/RenderPipeline.md): the render pipeline auto-syncs a `Projection` matrix
// whenever an effect exposes one, using the same orthographic convention MonoGame's own
// SpriteEffect uses. The sprite texture is bound by SpriteBatch to sampler slot 0, so we
// sample it explicitly.
float4x4 Projection;

// Signed fake-tilt shear, in logical screen (pixel) units of input.Position. 0 = no tilt.
// Positive Tilt moves UV.x < 0.5 vertices toward -Y and UV.x > 0.5 vertices toward +Y
// (left edge up, right edge down in screen coords); negative Tilt reverses the lean.
float Tilt;

// Signed edge shading. 0 = no shading. UV.x = 0 is scaled by (1 - DepthShade) and
// UV.x = 1 by (1 + DepthShade), clamped to [0, 1.5].
float DepthShade;

// Signed yaw angle in radians: the horizontal foreshortening (depth-turn) amount.
// 0 = no foreshortening. The quad's X is squashed toward the UV.x = 0 (shoulder)
// edge by k = cos(Foreshorten), so the hand and gun narrow as the arm turns
// toward the side it aims at while the shoulder stays fixed. See MainVS.
float Foreshorten;

sampler ArmTiltTex;

struct VSInput
{
    float3 Position : POSITION;
    float4 Color : COLOR;
    float2 UV : TEXCOORD0;
};

struct VSOutput
{
    float4 Position : POSITION;
    float4 Color : COLOR;
    float2 UV : TEXCOORD0;
};

VSOutput MainVS(VSInput input)
{
    VSOutput output;

    // Fake keystone tilt: shear Y by an amount linear in UV.x. The displacement is applied
    // to input.Position BEFORE the Projection multiply, in the same camera-transformed
    // logical screen coordinates that input.Position arrives in. Tilt is already expressed
    // in those units (pixels), so no viewport/zoom/texture-size conversion is applied: the
    // displacement is exactly (UV.x - 0.5) * Tilt. UV.x in [0, 1] bounds the displacement
    // to |Tilt| / 2, and the linear form is smooth across the quad. Tilt = 0 leaves
    // input.Position unchanged exactly.
    float3 pos = input.Position;
    // Horizontal foreshortening (depth turn): squash X toward the UV.x = 0
    // shoulder edge by k = cos(Foreshorten) (Foreshorten in radians). Applied
    // before the Projection multiply, like the Tilt shear, and on top of it.
    // Both arm sprites are 512 source px wide drawn at ArmScale 0.55, so the
    // drawn quad is 281.6 px wide: a vertex at UV.x sits that many px out from
    // the shoulder edge, and scaling that offset by k moves it by
    // (k - 1) * UV.x * 281.6. UV.x = 0 is exactly fixed, and Foreshorten = 0
    // gives k = 1, i.e. zero displacement.
    float k = cos(Foreshorten);
    pos.x += (k - 1.0) * input.UV.x * 281.6;
    pos.y += (input.UV.x - 0.5) * Tilt;

    // Promote the 3-component stream position to a full clip-space vector (w = 1, no perspective).
    output.Position = mul(float4(pos, 1.0), Projection);
    output.Color = input.Color;
    output.UV = input.UV;
    return output;
}

float4 MainPS(VSOutput input) : COLOR
{
    float4 tex = tex2D(ArmTiltTex, input.UV);

    // The sprite texture is premultiplied-alpha. Gate the final color by the source alpha so fully
    // transparent pixels stay exactly (0,0,0,0) — otherwise an edge-shading term would bleed a faint
    // box around the sprite's bounding rectangle.
    float a = tex.a * input.Color.a;
    float3 base = tex.rgb * input.Color.rgb;      // original (premultiplied) color

    // Darken/lift the far edge: UV.x = 0 shades by -DepthShade, UV.x = 0.5 by 0, and
    // UV.x = 1 by +DepthShade, before alpha gating. DepthShade = 0 gives a shade of
    // exactly 1, i.e. no change.
    float shade = clamp(1.0 + DepthShade * (input.UV.x - 0.5) * 2.0, 0.0, 1.5);
    float3 c = base * shade;

    // No extra `* a` on RGB (unlike GlowRadioactive's premultiplied gate): the
    // SpriteBatch AlphaBlend path is straight-alpha, so scaling RGB by alpha
    // would darken semi-transparent/antialiased pixels versus the flat sprite.
    return float4(c, a);
}

technique ArmTiltTechnique
{
    pass ArmTiltPass
    {
        // SM 2.0 profile: the cross-platform target MonoGame DesktopGL/ANGLE compiles to (the
        // WindowsDX-only vs_4_0_level_9_1 profile rejects the COLOR output semantic + tex2D here).
        VertexShader = compile vs_2_0 MainVS();
        PixelShader  = compile ps_2_0 MainPS();
    }
}
