using ShootingGallery.Core;

namespace ShootingGallery.Web;

/// <summary>
/// Web entry point: the shared <see cref="CoreEssentials.MainGame"/> with no
/// desktop-only setup. Rendering, scene loading and GUI all come from the core
/// and the shared ShootingGallery library.
/// </summary>
public sealed class WebGame : CoreEssentials.MainGame
{
    static WebGame()
    {
        // Force-load the shared ShootingGallery assembly: scene XML discovers
        // component types via AppDomain.CurrentDomain.GetAssemblies(), which
        // only sees assemblies already loaded. Nothing else in this head
        // references a ShootingGallery type, so without this touch the game
        // components (GameDirectorComponent, TargetComponent, ...) would never
        // be found at scene load.
        _ = typeof(GameBoot).Assembly.FullName;
    }
}
