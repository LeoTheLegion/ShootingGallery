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

## Mutation arms — first-person HUD sprites (future GDD feature)

Design note: the game is **first person**. There is always exactly **one crosshair**
that follows the mouse — never multiple crosshairs. Mutation is shown by **arms growing
out of the screen edges** (bottom, then sides), each in first-person perspective and
holding a revolver. The player starts with one arm (bottom-center/right, holding the
revolver); each mutation adds another arm anchored at the next screen-edge position,
going around the screen perimeter — not near the cursor.

So the needed assets are **first-person arm+revolver sprites anchored at the screen
edge**, not full-body cowboy portraits. Generate each arm variant as a standalone
sprite that will be pinned to a screen edge and rotated/aimed toward targets.

### Arm slot layout (for reference when placing sprites in-game)

```text
  ┌─────────────────────────────────┐
  │  (4) left-upper    (5) right-upper │   <- later mutations
  │  (3) left          ✛ cursor       │   <- side slots
  │        (1) bottom-center          │   <- starting arm
  └─────────────────────────────────┘
```

### Arm 1 — starting arm (bottom-center, first person)

```text
A first-person video-game HUD sprite: a single cartoon western gunslinger's arm and
hand reaching up from the BOTTOM edge of the frame, seen from the player's own
point of view (as if it is the viewer's arm), holding a silver revolver pointed
straight up/forward into the scene. Only the forearm and hand are visible, cropped by
the bottom edge of the image — the arm grows out of the bottom of the screen. Rolled
western sleeve cuff, weathered skin. Stylized western video-game art, vibrant colors,
bold clean outlines, soft cel shading. Square 512x512 canvas, PNG with transparent
background above the arm. Exactly one arm, no fragments of other images, no stray
marks, no checkerboard pattern, no text, no watermark.
```

### Arm 2+ — mutated arm variants (side-anchored, first person)

```text
A first-person video-game HUD sprite: a single cartoon MUTATED western arm and hand
reaching in from the LEFT edge of the frame, seen from the player's own point of view,
holding a small revolver pointed forward into the scene. The arm is grotesque but
comical: extra muscle bulk, faint radioactive green glowing veins and a green glow at
the shoulder where it emerges from off-screen, slight green skin tint. Only the
forearm and hand are visible, cropped by the left edge — the arm grows out of the side
of the screen. Stylized western video-game art, vibrant colors, bold clean outlines,
soft cel shading. Square 512x512 canvas, PNG with transparent background away from the
arm. Exactly one arm, no fragments of other images, no stray marks, no checkerboard
pattern, no text, no watermark.
```

> Generate a mirrored copy of the side arm for the right edge (or flip in-game). For
> upper slots, reuse the side arm rotated, or generate an "upper" variant cropped by
> the top corner.

### Single crosshair (unchanged — one reticle, follows the mouse)

The crosshair prompt in section 6 stays as-is: the game shows **one** crosshair at the
cursor at all times. Do not generate per-arm crosshairs.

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
(source zip: `third-party-assets/UraniumRevolver_Assets.zip`). The old cowboy sprites
in that zip (`cowboy.png`, `cowboy_mutated.png`, `cowboy_extra_arm.png`) are
**obsolete** — the mutation design changed to first-person screen-edge arms (see
above), so regenerate those with the new prompts instead.