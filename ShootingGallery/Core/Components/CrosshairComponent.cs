using System;
using System.Collections.Generic;
using CoreEssentials.GameSystems.EntitySystems.EntityOOPSystem;
using CoreEssentials.GameSystems.EntitySystems.EntityOOPSystem.Components;
using CoreEssentials.GameSystems.EntitySystems.EntityOOPSystem.Components.BuiltIn;
using CoreEssentials.Utils;
using Microsoft.Xna.Framework;

namespace ShootingGallery.Core;

/// <summary>
/// The player's crosshair as a component: mouse-following and click-to-shoot, plus the
/// random-shot logic for mutated arms. Rendering is handled by the entity's own
/// SpriteComponent declared in the scene XML. The mutated arms themselves live on the
/// sibling MutantArmComponent (first-person, anchored to the screen edges) — this component
/// only tracks the arm count so random shots know how many are available.
/// </summary>
public class CrosshairComponent : EntityComponent
{
    /// <summary>Raised when a shot is fired (player click or random mutated-arm shot).</summary>
    public event EventHandler<ShootEventArgs> OnShoot;

    public class ShootEventArgs : EventArgs
    {
        public Vector2 Position { get; }
        public bool IsRandomShot { get; }
        public int? ArmIndex { get; }

        public ShootEventArgs(Vector2 position, bool isRandomShot = false, int? armIndex = null)
        {
            Position = position;
            IsRandomShot = isRandomShot;
            ArmIndex = armIndex;
        }
    }

    private MutantArmComponent _arms;
    private bool _disabled;
    private bool _subscribed;

    /// <summary>The current number of extra (mutated) arms.</summary>
    public int MutationLevel => _arms?.MutationLevel ?? 0;

    public override void OnAttach()
    {
        // The main crosshair sprite is declared on a SpriteComponent in the scene XML (declared
        // before this component, so its OnAttach has already loaded the asset). We only register it
        // for instanced rendering and set the z-layer — both safe, non-mutating of the component list.
        var mainSprite = Owner.GetComponent<SpriteComponent>()?.Sprite;
        if (mainSprite != null)
        {
            Owner.RegisterForInstancedRendering(mainSprite);
            Owner.SetZLayer(10);
        }

        // Fire OnShoot on a left-mouse click at the cursor position. MouseClickComponent must be
        // declared before this component in the scene XML so it exists by the time we attach.
        var click = Owner.GetComponent<MouseClickComponent>();
        if (click != null && !_subscribed)
        {
            _subscribed = true;
            click.Clicked += HandleClick;
        }

        // The mutated arms live on a sibling component (screen-edge anchored, first person).
        _arms = Owner.GetComponent<MutantArmComponent>();
    }

    /// <summary>Player click handler: ignores input while disabled (e.g. the bomb detonation beat).</summary>
    private void HandleClick(Vector2 position)
    {
        if (_disabled)
            return;
        OnShoot?.Invoke(this, new ShootEventArgs(position));
    }

    /// <summary>Locks out player shooting (used while a bomb is detonating). Random shots are also blocked.</summary>
    public void Disable() => _disabled = true;

    /// <summary>Re-enables player shooting after a disable.</summary>
    public void Enable() => _disabled = false;

    /// <summary>Forwards the mutation level to the screen-edge arm component (0-3 extra arms).</summary>
    public void SetMutationLevel(int level)
    {
        _arms?.SetMutationLevel(level);
    }

    /// <summary>Triggers a random shot aimed at a fully-grown standard target.</summary>
    public void TriggerRandomShot()
    {
        if (_disabled || _arms == null || _arms.MutationLevel <= 0)
            return;

        int randomArm = GameRandom.Next(1, _arms.MutationLevel + 1); // 1..N
        Vector2 shotPosition = GetRandomShotPosition(EntitySystem);

        if (shotPosition.X >= 0 && shotPosition.Y >= 0)
        {
            OnShoot?.Invoke(this, new ShootEventArgs(shotPosition, true, randomArm));
        }
        else
        {
            Console.WriteLine("No fully grown standard targets available for random shot - skipping");
        }
    }

    /// <summary>Finds a random fully-grown standard target; (-1,-1) if none exist.</summary>
    private static Vector2 GetRandomShotPosition(EntitySystem es)
    {
        if (es == null)
            return new Vector2(-1, -1);

        var candidates = new List<Entity>();
        foreach (var entity in es.GetEntitiesByTag("Target"))
        {
            var target = entity.GetComponent<TargetComponent>();
            if (target != null && !target.IsDestroyed &&
                target.Type == TargetComponent.TargetType.Standard && target.IsFullyGrown)
            {
                candidates.Add(entity);
            }
        }

        if (candidates.Count > 0)
            return candidates[GameRandom.Next(candidates.Count)].Position;

        return new Vector2(-1, -1);
    }

}
