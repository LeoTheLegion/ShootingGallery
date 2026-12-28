# Art Asset Generation Prompts — Uranium Revolver

ChatGPT (image generation) prompts for every sprite the game loads. Each prompt is
self-contained: paste one prompt per generation. All assets are **PNG with a transparent
background** unless noted otherwise.

## Global style block

Prepend this to every prompt when you want a consistent look across the set:

> Stylized western video-game art, vibrant saturated colors, exaggerated cartoon
> proportions, bold clean outlines, hand-painted look with soft cel shading. Radioactive
> green (#7CFC00) as the accent color for anything radiation-related. No text, no
> letters, no numbers, no watermark, no signature.

## Hard rules (added after reviewing the first generation)

The first batch had three failure modes — bake these into every regeneration:

1. **Bleed / extra content**: assets contained fragments of other images, stray blobs
   at the edges, or baked-in checkerboard "transparency" patterns. Every prompt below
   now ends with an explicit isolation clause — keep it.
2. **Fake transparency**: image models often paint a checkerboard pattern instead of
   producing real alpha. If an output shows a checkerboard, regenerate — or ask for a
   flat solid magenta (#FF00FF) background and key it out afterward.
3. **Unreadable text**: models garble lettering. If a prompt ever needs signage or
   labels, demand "large, bold, high-contrast, correctly spelled" — but the default is
   always **no text at all**.

## Technical constraints per asset

| Asset | File | Size | Notes |
|---|---|---|---|
| Background | `Sprites/background.png` | 1280x720 | Opaque, full-bleed |
| Radiation overlay | `Sprites/radiation_overlay.png` | 1280x720 | Mostly transparent, edges only |
| Target | `Sprites/target.png` | 256x256 | Transparent background |
| Bomb target | `Sprites/target_bomb.png` | 256x256 | Red + skull baked in |
| Halo carrier | `Sprites/halo_carrier.png` | 256x256 | Transparent background |
| Crosshairs | `Sprites/crosshairs.png` | 512x512 | 2x2 grid of 4 variants |
| Hit ring | `Sprites/hit_ring.png` | 128x128 | Soft glow, transparent |
| Explosion fireball | `Sprites/explosion_fireball.png` | 256x256 | Soft edges, transparent |
| UI button | `Sprites/ui_button.png` | 192x64 | 9-slice friendly |
| UI panel | `Sprites/ui_panel.png` | 192x64 | 9-slice friendly |

---

## 1. Background — radioactive western shooting range

```text
A wide 1280x720 game background painting of an old-timey western shooting gallery
range in a desert at golden hour. Weathered wooden counter and support posts in the
foreground bottom edge, sand-covered frontier town buildings (saloon, general store,
water tower) in the mid-distance, mesas and buttes on the horizon. One ominous detail:
a glowing radioactive green barrel and a faded radiation trefoil sign leaning against
a post, subtly contaminating the scene. Stylized western video-game art, vibrant
saturated colors, hand-painted look with soft cel shading, bold clean outlines.
Flat, uncluttered composition with clear empty space in the upper two-thirds where
game targets will appear. Exactly one single image, one scene, edge to edge — no
panels, no borders, no fragments of other pictures, no characters, no text, no
letters, no watermark.
```

## 2. Radiation overlay — full-screen vignette

```text
A 1280x720 game overlay image on a flat solid magenta (#FF00FF) background — do NOT
draw a checkerboard transparency pattern. The magenta will be keyed out later. The
image is a radioactive green vignette: the entire central area is flat solid magenta
(no green at all), becoming a dense glowing toxic-green haze only toward the outer
edges and corners, with faint film-grain speckles and a few subtle radiation-trefoil
shapes barely visible in the corner fog. One single image, no panels, no borders, no
fragments of other pictures, no text, no watermark.
```

> After generation: replace the magenta with real transparency (e.g. an ImageMagick
> `-transparent` / color-key pass), or ask the model for a true transparent PNG and
> verify no checkerboard was painted.

## 3. Classic bullseye target

```text
A single classic shooting-gallery bullseye target, front view, perfectly centered in
a square 256x256 canvas, PNG with transparent background outside the circle. Old
western fairground style: painted wooden disc with chipped paint, concentric rings in
cream, black, and faded red, a small brass pin at the center. Stylized western
video-game art, vibrant colors, bold clean outlines, soft cel shading. Slight
weathering and dust. Exactly one object, perfectly centered with clear transparent
margin on all sides — no fragments of other images, no stray marks at the edges, no
checkerboard pattern, no text, no watermark, nothing else in the image.
```

## 4. Bomb target (red bullseye with skull)

```text
A single dangerous shooting-gallery target, front view, perfectly centered in a
square 256x256 canvas, PNG with transparent background outside the circle. A vivid
RED bullseye disc with a white cartoon skull baked into the center instead of the
bullseye dot, with two small crossed bones behind the skull. Ominous but cartoonish,
not gory. Thin black hazard stripes on the outer ring. Stylized western video-game
art, vibrant colors, bold clean outlines, soft cel shading. Exactly one object,
perfectly centered with clear transparent margin on all sides — no fragments of other
images, no stray marks at the edges, no checkerboard pattern, no text, no watermark,
nothing else in the image.
```

## 5. Halo carrier (rare bonus target)

```text
A single rare bonus game target, front view, centered in a square 256x256 canvas, PNG
with transparent background. A cartoon golden horseshoe target disc with a glowing
white halo ring floating above it and tiny sparkles, styled like a western carnival
prize wheel. Radiant, inviting, clearly special compared to ordinary targets.
Stylized western video-game art, vibrant colors, bold clean outlines, soft cel
shading. Exactly one object, perfectly centered with clear transparent margin on all
sides — no fragments of other images, no stray marks at the edges, no checkerboard
pattern, no text, no watermark, nothing else in the image.
```

## 6. Crosshairs — 2x2 sprite sheet

```text
A 512x512 sprite sheet on a flat solid magenta (#FF00FF) background — do NOT draw a
checkerboard transparency pattern. The sheet is divided into an exact 2x2 grid of four
256x256 cells separated by clean straight magenta gutters. Each cell contains exactly
one centered western-style gun crosshair reticle, drawn in thin dark iron with a
glowing radioactive-green center dot: (top-left) classic revolver sight — a simple
ring with a front sight post; (top-right) a four-prong scope reticle with fine tick
marks; (bottom-left) a radiation-trefoil shaped reticle; (bottom-right) a compact
dot-and-circle quick reticle. Each reticle must fit entirely inside its own cell with
margin and must not cross into any other cell. No text, no watermark.
```

> After generation: key out the magenta to real transparency, then slice into four
> 256x256 cells (or keep as one sheet if the gutters are clean).

## 7. Hit ring — impact flash

```text
A single soft impact flash effect on a square 128x128 canvas, PNG with transparent
background: a glowing pale-yellow/white ring expanding outward, bright at the ring
edge and fading to fully transparent both inside and outside it, with a few tiny
spark particles. Clean, simple, readable at small size. Exactly one effect, centered,
no solid black areas, no fragments of other images, no stray marks at the edges, no
checkerboard pattern, no text, no watermark.
```

## 8. Explosion fireball

```text
A single cartoon explosion fireball on a square 256x256 canvas, PNG with transparent
background: a radial fireball with a bright yellow-white core, orange and red flames
billowing outward in rounded cartoon lobes, soft feathered edges fading to fully
transparent, a few dark smoke puffs and embers at the outer edge. Stylized western
video-game art, vibrant colors. Exactly one fireball, centered with clear transparent
margin on all sides — no fragments of other images, no stray blobs at the edges, no
checkerboard pattern, no text, no watermark.
```

## 9. UI button (9-slice)

```text
A 192x64 game UI button, PNG with transparent background. Old western saloon style:
a warm wooden plank with iron nail studs at the corners and a subtle brass trim,
slightly rounded ends, gently beveled so the center is flat and uniform for 9-slice
stretching. Empty face — no text, no letters, no icon. Exactly one button filling the
canvas edge to edge — no fragments of other images, no stray marks, no checkerboard
pattern, no watermark.
```

## 10. UI panel (9-slice)

```text
A 192x64 game UI panel background, PNG with transparent background. Old western
wanted-poster style: aged parchment/paper with slightly darker worn edges and small
nail heads in the corners, flat and uniform in the center for 9-slice stretching.
Empty — no text, no letters, no icon. Exactly one panel filling the canvas edge to
edge — no fragments of other images, no stray marks, no checkerboard pattern, no
watermark.
```

---

## Optional: cowboy + mutation arms (future GDD features)

The GDD's mutation mechanic (extra arms with revolvers) isn't in the current build yet,
but if you implement it, these prompts cover the characters:

### Cowboy (base)

```text
A cartoon western gunslinger cowboy, front-facing, full body, centered in a square
512x512 canvas, PNG with transparent background. Exaggerated caricature proportions:
big shoulders, small legs, duster hat, bandana, gun belt with a single revolver in a
holster, one hand raised holding the revolver pointed at the viewer. Confident smirk.
Stylized western video-game art, vibrant colors, bold clean outlines, soft cel
shading. Exactly one character, fully inside the canvas with clear transparent margin
on all sides — no fragments of other images, no stray marks at the edges, no
checkerboard pattern, no text, no watermark.
```

### Mutated cowboy (extra arms)

```text
The same cartoon western gunslinger cowboy as before, now mutated by radiation: three
extra grotesque-but-comical arms sprouting from his torso and shoulders, each arm
ending in a hand gripping a revolver, all arms pointed in different directions.
Faint radioactive green glow and small green wisps around the mutation seams, a
slight green tint on his skin. Exaggerated, funny, not horror-gory. Stylized western
video-game art, vibrant colors, bold clean outlines, soft cel shading. Square 512x512
canvas, PNG with transparent background. Exactly one character, fully inside the
canvas with clear transparent margin on all sides — no fragments of other images, no
stray marks at the edges, no checkerboard pattern, no text, no watermark.
```

### Extra arm only (sprite for attaching)

```text
A single cartoon mutated arm sprite, side view, centered in a square 256x256 canvas,
PNG with transparent background: a muscular arm in a rolled western sleeve, faint
radioactive green glow at the shoulder joint where it attaches, hand gripping a small
revolver pointed to the right. Stylized western video-game art, vibrant colors, bold
clean outlines. Exactly one arm, fully inside the canvas with clear transparent margin
on all sides — no fragments of other images, no stray marks at the edges, no
checkerboard pattern, no text, no watermark.
```

## After generating

1. Save each image into `ShootingGallery/Content/Sprites/` using the exact file names
   from the table above (ChatGPT output sizes often differ — resize/crop to the listed
   dimensions; the `.mgcb` pipeline imports them as-is).
2. Rebuild — the existing `Content.mgcb` entries and `*_sprite.xml` descriptors already
   reference these file names, so no project changes are needed.
3. For the crosshair sheet, either keep it as one 512x512 sheet or split it into four
   256x256 PNGs and update `crosshair_sprite.xml` accordingly.

## Status

Generated assets have been applied on branch `feature/uranium-revolver-art-assets`
(source zip: `third-party-assets/UraniumRevolver_Assets.zip`). The cowboy/mutation
sprites (`cowboy.png`, `cowboy_mutated.png`, `cowboy_extra_arm.png`) are in the zip
but not yet wired into Content — they're for the future mutation mechanic.