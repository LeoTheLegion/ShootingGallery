# Audio

All audio for ShootingGallery lives here. The current files are **procedural placeholders**,
so the full CE audio pipeline is testable end-to-end right now. They're intentionally simple —
swap in real recordings when ready.

## How it's wired (CE two-layer pipeline)

Each clip has **two** files:

1. A raw **`.wav`** → compiled to a `SoundEffect` by MonoGame (`WavImporter` + `SoundEffectProcessor`,
   declared in `ShootingGallery/Content/Content.mgcb`).
2. A **`*_sound.xml`** descriptor (a `<SoundData>` block) that points at the compiled key via
   `<Source>`. This is `/copy:`'d into content, not processed.

At runtime, an `AudioSourceComponent.SoundAsset = "Audio/<name>_sound.xml"` resolves through:
`AudioClip` parses the XML → loads the compiled `SoundEffect` named by `<Source>`.

```
gunshot.wav  +  gunshot_sound.xml   <Source>Audio/gunshot</Source>
```

## Where each clip plays

| Clip | Trigger | Wired in |
|------|---------|----------|
| `gunshot` | every shot (player or mutated random) | `GameDirectorComponent.HandleShot` |
| `hit` | standard target killed | `GameDirectorComponent` (`OnScore`, non-radioactive) |
| `radioactive` | radioactive target killed (Geiger beep) | `GameDirectorComponent` (`OnScore`, radioactive) |
| `bomb` | bomb hit → detonation beat | `GameDirectorComponent.StartDetonation` |
| `gameover` | round ends | `GameDirectorComponent.EndRound` |
| `music_gameplay` | loops across scenes (Music channel) | `start_menu.xml` `AudioSourceComponent` (persist entity) |

SFX fire one-shot on the **`Sfx`** channel; music loops on the **`Music`** channel, so they can be
ducked independently.

## Swapping in real audio (Kenney CC0)

The placeholders are stand-ins for licensed content. For a toxic/dark-western gunslinger vibe,
[Kenny](https://kenney.nl) is all **CC0** (no attribution required):

- **SFX** → [Impact Sounds](https://kenney.nl/assets/impact-sounds) (130 files: gunshots, explosions,
  hits) and/or [RPG Audio](https://kenney.nl/assets/rpg-audio) (weapons/foley).
- **Music** → Kenney has no strong dark-western track; you'll likely want a licensed western/outlaw
  loop for `music_gameplay`.

To swap: replace the `.wav` file with your recording, keeping the **same filename**. The descriptor
XML and all wiring stay untouched. If you prefer `.ogg`, change that one clip's `/importer:WavImporter`
to `/importer:OggImporter` in `ShootingGallery/Content/Content.mgcb` (the `<Source>` key is extension-agnostic).
