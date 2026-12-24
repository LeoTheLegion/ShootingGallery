
using CoreEssentials;
using ShootingGallery.Core;

using var game = new MainGame();

game.Window.Title = "Shooting Gallery";
game.Graphics.PreferredBackBufferWidth = 1280;
game.Graphics.PreferredBackBufferHeight = 720;
game.Graphics.ApplyChanges();

// Boot purely from data files (CE scene-as-data). The loading screen and every scene are
// strict-format XML assets staged into Content/ — no C# LoadingScene or scene subclass. The
// shared boot setup (manifest, loading scene, startup scene) lives in GameBoot so the Web
// head can reuse it; see Core/GameBoot.cs.
GameBoot.Configure(game);

game.Run();
