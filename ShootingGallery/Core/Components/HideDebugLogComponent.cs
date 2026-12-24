using CoreEssentials.Debugging;
using CoreEssentials.GameSystems.EntitySystems.EntityOOPSystem.Components;

namespace ShootingGallery.Core;

/// <summary>
/// Hides the on-screen debug sticky log. CE's StickyLog is an entity-component overlay
/// (CanvasComponent + GridComponent) pumped by MainGame; its IsVisible setter only takes
/// effect once the overlay root exists, so setting it before Run() is a no-op. This
/// component attaches after that point and hides the log for the whole session: the
/// overlay is a global element that scene transitions don't recreate, so hiding it once
/// is enough. Attached to the start menu's HUD root in Content/Scenes/start_menu.xml.
/// </summary>
public class HideDebugLogComponent : EntityComponent
{
    public override void OnAttach()
    {
        base.OnAttach();
        Debug.StickyLog.IsVisible = false;
    }
}
