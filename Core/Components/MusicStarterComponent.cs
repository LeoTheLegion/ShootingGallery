using CoreEssentials.GameSystems.EntitySystems.EntityOOPSystem.Components;
using Microsoft.Xna.Framework;

namespace ShootingGallery.Core;

/// <summary>
/// Starts the persistent background track when the start menu first updates. It lives here (rather than
/// in Program.cs at boot) because CE's AssetManager is only initialized once Run() begins — a pre-Run()
/// PlaySound would throw "AssetManager has not been initialized". By the time this scene's first Update
/// runs, assets are ready. MusicManager then keeps the track alive across every later transition and
/// retunes its pitch per scene; this component only performs the one-time start at menu pitch.
/// </summary>
public class MusicStarterComponent : EntityComponent
{
    private bool _started;

    public override void Update(GameTime gameTime)
    {
        if (_started)
            return;
        _started = true;

        // Start the continuous track at menu pitch (slow + low). Subsequent scenes retune it via MusicManager.
        MusicManager.PlayForScene(MusicManager.MenuOctaves);
    }
}
