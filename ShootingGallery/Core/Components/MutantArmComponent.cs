using System;
using System.Collections.Generic;
using CoreEssentials.Assets;
using CoreEssentials.GameSystems.EntitySystems.EntityOOPSystem;
using CoreEssentials.GameSystems.EntitySystems.EntityOOPSystem.Components;
using CoreEssentials.GameSystems.EntitySystems.EntityOOPSystem.Components.BuiltIn;
using Microsoft.Xna.Framework;

namespace ShootingGallery.Core;

/// <summary>
/// Owns the player's first-person mutated arms. The game is first person: there is always
/// exactly ONE crosshair (on the crosshair entity); mutation is shown by arms growing out of
/// the SCREEN EDGES, each positioned from the screen rect via AnchorComponent.ResolvePosition
/// — never near the cursor. Arms are root entities, so AnchorComponent.Update cannot position
/// them (it only resolves a canvas up the parent chain); this component drives Position itself.
///
/// Slot layout (going around the screen perimeter):
///   level 0 (start):  base arm, bottom-center, gun tip just below the game area
///                     (the cowboy's own arm)
///   level 1:          + bottom edge, rising up beside the base hand (rotated -90 deg)
///   level 2:          + right edge, reaching left (mirrored)
///   level 3:          + bottom-left corner, reaching right
///
/// The extra mutation arms are authored reaching in from the LEFT edge with their origin
/// at the left edge, vertically centered; right-side slots mirror them with a negative
/// X scale, and the bottom slot rotates them -90 deg so the arm rises from the bottom
/// edge. The art has a hard cut at the sleeve (~38px in from the sprite's left edge at
/// this scale), so every slot offsets its anchor past the screen edge in the direction
/// the cut faces — the seam stays off-screen and the arm reads as growing out of the
/// screen. The base arm is a centered first-person gun view (Sprites/
/// mutant_arm_extra_sprite.xml) whose origin is the left edge, vertically centered, so
/// its X offset shifts it to screen center and its Y offset drops the gun tip just
/// below the game area while the sleeve stays cut off at the screen bottom.
/// This component is declared on the crosshair entity (it needs the same OnShoot plumbing)
/// but the arms are scene-level siblings, not children of the crosshair.
/// </summary>
public class MutantArmComponent : EntityComponent
{
    // Arm sprite descriptors + draw scale. The art is 512x512; ~0.55 keeps the arms from
    // crowding the play area on a 1280x720 screen. The base arm uses the clean gunslinger
    // art; the extra mutation slots use the green-veined mutant art.
    private const string BaseArmSpriteAsset = "Sprites/mutant_arm_extra_sprite.xml";
    private const string ExtraArmSpriteAsset = "Sprites/mutant_arm_sprite.xml";
    private const float ArmScale = 0.55f;

    // Drawn above targets (0) and the crosshair (10).
    private const int ArmZLayer = 11;

    // Screen size in world units (matches GameDirectorComponent's WorldWidth/WorldHeight).
    private const int ScreenWidth = 1280;
    private const int ScreenHeight = 720;

    // Maximum number of EXTRA (mutated) arms; the base arm is always present.
    private const int MaxMutationLevel = 3;

    /// <summary>One screen-edge slot: anchor preset, pixel offset, mirror flag, and rotation.</summary>
    private readonly record struct ArmSlot(AnchorPreset Preset, Vector2 Offset, bool Mirror, float Rotation);

    // Order matters: slot i appears when mutation level reaches i+1.
    private static readonly ArmSlot[] Slots =
    {
        // Level 1: bottom edge, rising up beside the base hand. Rotated -90 deg so the
        // left-authored arm points up; the +50 Y offset pushes the cut sleeve past the
        // screen bottom (the cut faces down after rotation).
        new ArmSlot(AnchorPreset.BottomCenter, new Vector2(-260, 50), false, -MathHelper.PiOver2),
        // Level 2: right edge, reaching left (mirrored). The -60 X offset pulls the
        // shoulder left and pushes the mirrored cut edge past the right screen edge.
        new ArmSlot(AnchorPreset.MiddleRight, new Vector2(-60, -60), true, 0f),
        // Level 3: bottom-left corner, reaching right. The -50 X offset pushes the cut
        // edge past the left screen edge.
        new ArmSlot(AnchorPreset.BottomLeft, new Vector2(-50, 0), false, 0f),
    };

    private int _mutationLevel;
    private readonly List<(Entity Arm, ArmSlot Slot)> _arms = new();
    private Sprite _baseArmSprite;
    private Sprite _extraArmSprite;

    /// <summary>The current number of extra (mutated) arms (0-3).</summary>
    public int MutationLevel => _mutationLevel;

    /// <summary>Total arms visible (base arm + mutated arms).</summary>
    public int TotalArmCount => _mutationLevel + 1;

    public override void OnAttach()
    {
        // The base arm is the cowboy's own: visible from the very start of the round.
        RebuildArms();
    }

    public override void Update(GameTime gameTime)
    {
        // AnchorComponent only positions entities under a canvas; these arms are root
        // entities, so resolve their screen-edge positions here every frame.
        var rect = new Rectangle(0, 0, ScreenWidth, ScreenHeight);
        foreach (var (arm, slot) in _arms)
        {
            if (arm.Destroyed)
                continue;
            arm.Position = AnchorComponent.ResolvePosition(AnchorComponent.ToVector2(slot.Preset), slot.Offset, rect);
        }

        // OnAttach can run before the EntitySystem is wired up, leaving _arms empty;
        // retry until the base arm exists so it is always visible.
        if (_arms.Count == 0 && EntitySystem != null)
            RebuildArms();
    }

    /// <summary>Rebuilds the mutated arms for the given extra-arm level (0-3).</summary>
    public void SetMutationLevel(int level)
    {
        _mutationLevel = Math.Clamp(level, 0, MaxMutationLevel);
        RebuildArms();
    }

    private void RebuildArms()
    {
        foreach (var (arm, _) in _arms)
            arm.Destroy();
        _arms.Clear();

        var es = EntitySystem;
        if (es == null)
            return;

        if (_baseArmSprite == null)
            _baseArmSprite = AssetManager.LoadAsset<Sprite>(BaseArmSpriteAsset);
        if (_extraArmSprite == null)
            _extraArmSprite = AssetManager.LoadAsset<Sprite>(ExtraArmSpriteAsset);

        // Base arm: bottom-center, gun tip just below the game area. The sprite's
        // origin is its left edge, vertically centered, so the -141 X offset centers
        // the 512px-wide art on screen (640 - 141 = 499, the sprite's horizontal
        // center at scale 0.55) and the -20 Y offset puts the gun tip (top of the
        // sprite, ~135px above the origin at this scale) at y ~565, just below the
        // spawn area's bottom edge (550), with the sleeve cut off at the screen bottom.
        SpawnAnchoredArm(es, new ArmSlot(AnchorPreset.BottomCenter, new Vector2(-141, -20), false, 0f), _baseArmSprite);

        // Mutated arms: one per unlocked slot, going around the perimeter.
        for (int i = 0; i < _mutationLevel && i < Slots.Length; i++)
            SpawnAnchoredArm(es, Slots[i], _extraArmSprite);
    }

    private void SpawnAnchoredArm(EntitySystem es, ArmSlot slot, Sprite armSprite)
    {
        var arm = es.CreateEntity<GameObjectEntity>();

        arm.AddComponent(new SpriteComponent(armSprite));
        if (slot.Mirror)
            arm.Scale = new Vector2(-ArmScale, ArmScale);
        else
            arm.Scale = new Vector2(ArmScale);
        arm.Rotation = slot.Rotation;

        arm.RegisterForInstancedRendering(armSprite);
        arm.SetZLayer(ArmZLayer);

        _arms.Add((arm, slot));
    }

    public override void OnDetach()
    {
        foreach (var (arm, _) in _arms)
            arm.Destroy();
        _arms.Clear();

        if (_baseArmSprite != null)
        {
            AssetManager.UnloadAsset<Sprite>(_baseArmSprite.Name);
            _baseArmSprite = null;
        }
        if (_extraArmSprite != null)
        {
            AssetManager.UnloadAsset<Sprite>(_extraArmSprite.Name);
            _extraArmSprite = null;
        }
    }
}