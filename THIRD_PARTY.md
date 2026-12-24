# Third-party assets

All third-party content is **CC0 (public domain)** — no attribution required, but credited here for good hygiene.

| Asset | Source | Used for |
|---|---|---|
| Crosshair Pack (`ShootingGallery/Content/Sprites/crosshairs.png`) | [Kenney — Crosshair Pack](https://kenney.nl/assets/crosshair-pack) (CC0 1.0). File: `PNG/Light/crosshair-013.png`. | Player aiming reticle. |
| Particle Pack (`ShootingGallery/Content/Sprites/hit_ring.png`) | [Kenney — Particle Pack](https://kenney.nl/assets/particle-pack) (CC0 1.0). File: `PNG (Transparent)/star_03.png`. | Hit-flash impact ring on any target. |
| Particle Pack (`ShootingGallery/Content/Sprites/explosion_fireball.png`) | [Kenney — Particle Pack](https://kenney.nl/assets/particle-pack) (CC0 1.0). File: `PNG (Transparent)/muzzle_03.png`. | Bomb detonation fireball. |
| Board Game Icons (`ShootingGallery/Content/Sprites/target_bomb.png`, skull portion) | [Kenney — Board Game Icons](https://kenney.nl/assets/board-game-icons) (CC0 1.0). File: `PNG/Default (64px)/skull.png`. | White skull baked into the bomb target's center. |
| Font (`ShootingGallery/Content/Fonts/base.ttf`, `base.spritefont`) | [Roboto](https://github.com/googlefonts/roboto-classic) (SIL Open Font License 1.1, see `ShootingGallery/Content/Fonts/base-LICENSE.txt`). | GUI text via CE 0.23.1 entity GUI (`Fonts/base`). |

Note: `ShootingGallery/Content/Sprites/target_bomb.png` is a **composite** — the red bullseye (`target.png`) tinted red with the CC0 skull drawn on top, generated offline via System.Drawing. The source sprites are credited above; the composite itself is derived from them.

Known gap: Kenney has no radiation/biohazard glyph in any pack (only `skull.png`), so the radioactive target stays distinguished by its green tint rather than a distinct icon.
