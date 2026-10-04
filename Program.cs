
using CoreEssentials;
using ShootingGallery.Core;

using var game = new MainGame();

game.Window.Title = "Shooting Gallery";
game.Graphics.PreferredBackBufferWidth = 1280;
game.Graphics.PreferredBackBufferHeight = 720;
game.Graphics.ApplyChanges();

// Boot purely from data files (CE 0.20.0 scene-as-data). The loading screen and every scene are
// strict-format XML assets staged into Content/ — no C# LoadingScene or scene subclass. The scene
// manifest gates all name-based loads; the first <GameScenes> entry (start_menu.xml) is startup.
game.SceneManager.SetManifestAsset("Scenes/scenes.xml");
game.SceneManager.SetLoadingScene("Scenes/loading.xml");
game.SceneManager.LoadScene("Scenes/start_menu.xml");

// Background music is owned by a scene-persistent entity declared in start_menu.xml (a MusicComponent on
// an AudioSourceComponent, tagged persist). It starts itself on its first Update — not here — because
// CE's AssetManager is only initialized once Run() begins. Being `persist`-tagged, the SAME instance is
// carried across every LoadScene transition and self-retunes per scene (slow menu → normal play → very
// slow game-over) by reading the active scene. See Core/Components/MusicComponent.cs.

game.Run();
