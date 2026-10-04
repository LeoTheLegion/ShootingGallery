using CoreEssentials.GameSystems.EntitySystems.EntityOOPSystem.Components;
using Microsoft.Xna.Framework;

namespace ShootingGallery.Core;

/// <summary>
/// Ticks the persistent music's pitch glide once per frame. Present in every scene (including the
/// loading screen) so the slow→normal→slower pitch changes ease smoothly across transitions instead
/// of snapping — an instant snap at a transition reads as "the audio got cut". The actual state and
/// math live in MusicManager; this component only forwards Update, so swapping it between scenes never
/// restarts or interrupts the track.
/// </summary>
public class MusicGlideComponent : EntityComponent
{
    public override void Update(GameTime gameTime)
        => MusicManager.Update(gameTime);
}
