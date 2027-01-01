# Black vignette

An always-present vignette that darkens the screen edges toward black. It is
unrelated to radiation: it is on at a fixed strength from the moment the game
scene loads and nothing in the game eases it up or down.

## Where it is defined

| Piece | Path |
| --- | --- |
| Shader | `ShootingGallery/Content/Effects/BlackVignette.fx` (registered in `Content.mgcb`) |
| Carrier sprite | `ShootingGallery/Content/Sprites/black_vignette_sprite.xml` |
| Scene entity | `blackVignette` in `ShootingGallery/Content/Scenes/game_scene.xml` |

The effect is a **scene entity**, not a post pass, following the same pattern
as the radiation vignette (`radiationOverlay`): a full-screen 1280×720
`SpriteComponent` at the screen centre with a `ShaderComponent` on top. The
shader is procedural from screen-space UV and samples no texture; the carrier
reuses the radiation overlay's 1280×720 texture, which only supplies the quad.

## Z-layer

`ZLayer -2` — above the backdrop (`-3`), and below the radioactive halos
(`-1`), targets (`0`), crosshair (`10`) and arms (`11`). Because it draws
behind the targets, they occlude it pixel-wise.

It shares ZLayer `-2` with `radiationOverlay`. That is safe only because
both entities use the same carrier texture: they land in one render group
and the stable registration-order tie-break draws `blackVignette` first
(it is declared first in `game_scene.xml`) and the radiation green over it.
Do not give the black vignette its own texture without also separating its
ZLayer, or the two overlays may swap draw order frame to frame.

## Tuning strength

Change the single `EffectParameter` on the `blackVignette` entity in
`game_scene.xml`:

```xml
<EffectParameter Name="Strength" Value="0.75" />
```

`Strength` is the peak (corner/edge-midpoint) opacity: `0` = invisible,
`1` = fully opaque black. The falloff itself is fixed in the shader:
transparent through the inner frame, feathered from about 60% of the
half-width out to the screen edge. No code drives this parameter, so a
scene edit is the only way to change it — and the radiation vignette's
`Intensity`/`Time` are untouched.
