using CoreEssentials.GameSystems.EntitySystems.EntityOOPSystem.Components;
using CoreEssentials.GameSystems.EntitySystems.EntityOOPSystem.Components.BuiltIn;
using Microsoft.Xna.Framework;

namespace ShootingGallery.Core;

/// <summary>
/// Dev-only: spawns the "TargetBreak" effect prefab at each left-mouse click so the
/// bullseye-break animation can be observed in isolation, without the game flow.
/// Used by Content/Scenes/dev_target_break.xml during effect verification.
/// </summary>
public class TargetBreakDevComponent : EntityComponent
{
    public string PrefabName { get; set; } = "TargetBreak";

    private bool _subscribed;

    public override void OnAttach()
    {
        base.OnAttach();
        var click = Owner.GetComponent<MouseClickComponent>();
        if (click != null && !_subscribed)
        {
            _subscribed = true;
            click.Clicked += HandleClick;
        }
    }

    private void HandleClick(Vector2 position)
    {
        InstantiatePrefab(PrefabName, position);
    }
}
