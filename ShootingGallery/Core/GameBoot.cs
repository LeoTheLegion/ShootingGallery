using CoreEssentials;
using CoreEssentials.Audio;

namespace ShootingGallery.Core;

/// <summary>
/// Shared boot setup common to every deployment head (Desktop, and the Web head
/// added later). Each head creates its own <see cref="MainGame"/>, sets its
/// window size, then calls <see cref="Configure"/> before <c>Run()</c> /
/// <c>RunAsync()</c>.
///
/// The static constructor force-loads this assembly: CE discovers XML component
/// types by scanning <c>AppDomain.CurrentDomain.GetAssemblies()</c>, which only
/// sees assemblies already loaded. A head that references no
/// <c>ShootingGallery.Core</c> type directly (e.g. the Web head, which only
/// touches <see cref="GameBoot"/> through this method) would otherwise never
/// load the library, and scene XML naming game components would fail to resolve.
/// </summary>
public static class GameBoot
{
    static GameBoot()
    {
        // Force-load the shared library assembly (see class summary).
        _ = typeof(GameBoot).Assembly.FullName;
    }

    /// <summary>
    /// Wires the data-driven boot: scene manifest, loading scene, and the
    /// startup scene (the first <c>&lt;GameScenes&gt;</c> entry in the manifest).
    /// Background music is owned by a scene-persistent entity declared in
    /// start_menu.xml (a MusicComponent on an AudioSourceComponent, tagged
    /// persist); it starts itself on its first Update — not here — because
    /// CE's AssetManager is only initialized once Run() begins. Being
    /// <c>persist</c>-tagged, the SAME instance is carried across every
    /// LoadScene transition and self-retunes per scene (slow menu → normal
    /// play → very slow game-over) by reading the active scene. See
    /// ShootingGallery/Core/Components/MusicComponent.cs.
    /// </summary>
    public static void Configure(MainGame game)
    {
        // WebGL2 blocks audio until a user gesture; resume paused instances on the first
        // press (AudioSourceComponent.ResumeOnFirstGesture defaults true per source).
        AudioManager.Instance.ResumeOnFirstGesture = true;
        game.SceneManager.SetManifestAsset("Scenes/scenes.xml");
        game.SceneManager.SetLoadingScene("Scenes/loading.xml");
        game.SceneManager.LoadScene("Scenes/start_menu.xml");
    }
}
