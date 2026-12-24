using System.Runtime.Versioning;
using MonoGame.Runtime.Browser.WebGL2;
using ShootingGallery.Core;

namespace ShootingGallery.Web;

[SupportedOSPlatform("browser")]
internal static class Program
{
    private static async Task Main()
    {
        var game = new WebGame();
        game.Graphics.PreferredBackBufferWidth = 1280;
        game.Graphics.PreferredBackBufferHeight = 720;
        game.Graphics.ApplyChanges();

        // Shared boot setup (manifest, loading scene, startup scene) — the same
        // GameBoot the desktop head uses. Web has no command line, so it always
        // boots the default scene.
        //
        // Audio note: browsers only allow audio after a user gesture, so the
        // persist music entity's first Play() may be blocked until the player
        // clicks (e.g. START MUTATION); SFX triggered by clicks play normally.
        GameBoot.Configure(game);

        await BrowserGame.RunAsync(game);
    }
}
