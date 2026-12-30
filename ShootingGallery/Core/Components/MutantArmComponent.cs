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
///   level 1:          + bottom-left corner, rising up beside the base hand
///   level 2:          + right edge, reaching left (mirrored)
///   level 3:          + left edge, reaching right
///
/// The extra mutation arms are authored reaching in from the LEFT edge with their origin
/// at the left edge, vertically centered; right-side slots mirror them with a negative
/// X scale. No rotation anywhere: the art has a hard cut at the sleeve (~38px in from
/// the sprite's left edge at this scale), so every slot offsets its anchor past the
/// screen edge in the direction the cut faces — left-facing cuts get a negative X
/// offset, the mirrored right arm's cut faces right so it gets a positive one. The
/// seam stays off-screen and the arm reads as growing out of the screen. The base arm
/// is a centered first-person gun view (Sprites/mutant_arm_extra_sprite.xml) whose
/// origin is the left edge, vertically centered, so its X offset shifts it to screen
/// center and its Y offset drops the gun tip just below the game area while the sleeve
/// stays cut off at the screen bottom.
///
/// Recoil: every shot kicks the firing arm along its aim direction and spawns a muzzle
/// flash at the barrel tip. Player clicks fire the base arm; mutated arms fire when a
/// random shot is triggered (CrosshairComponent.ShootEventArgs.ArmIndex 1..N). The arms
/// are still re-anchored every frame in Update, so a recoil is rendered as a temporary
/// Position offset that decays — never by moving the anchor.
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

    /// <summary>One screen-edge slot: anchor preset, pixel offset, and whether to mirror.</summary>
    private readonly record struct ArmSlot(AnchorPreset Preset, Vector2 Offset, bool Mirror);

    // Order matters: slot i appears when mutation level reaches i+1.
    private static readonly ArmSlot[] Slots =
    {
        // Level 1: bottom-left corner, rising up beside the base hand. The -50 X offset
        // pushes the cut sleeve past the left screen edge.
        new ArmSlot(AnchorPreset.BottomLeft, new Vector2(-50, 0), false),
        // Level 2: right edge, reaching left (mirrored). The mirrored cut faces RIGHT,
        // so the +60 X offset pushes it past the right screen edge (a negative offset
        // would pull the seam into view).
        new ArmSlot(AnchorPreset.MiddleRight, new Vector2(60, -60), true),
        // Level 3: left edge, reaching right. The -50 X offset pushes the cut sleeve
        // past the left screen edge.
        new ArmSlot(AnchorPreset.MiddleLeft, new Vector2(-50, -60), false),
    };

    private int _mutationLevel;
    private readonly List<(Entity Arm, ArmSlot Slot, Vector2 KickTarget, float KickSeconds)> _arms = new();
    private Sprite _baseArmSprite;
    private Sprite _extraArmSprite;
    private Sprite _muzzleFlashSprite;

    /// <summary>The current number of extra (mutated) arms (0-3).</summary>
    public int MutationLevel => _mutationLevel;

    /// <summary>Total arms visible (base arm + mutated arms).</summary>
    public int TotalArmCount => _mutationLevel + 1;

    public override void OnAttach()
    {
        // The base arm is the cowboy's own: visible from the very start of the round.
        RebuildArms();

        // Recoil + muzzle flash on every shot (player clicks and mutated random shots).
        TrySubscribeToShots();
    }

    private void TrySubscribeToShots()
    {
        if (_subscribed)
            return;

        // MutantArmComponent is declared BEFORE CrosshairComponent in game_scene.xml
        // (CrosshairComponent.OnAttach needs us first), so on the first pass the
        // crosshair does not exist yet — retry from Update until it does.
        var crosshair = Owner?.GetComponent<CrosshairComponent>();
        if (crosshair != null)
        {
            _subscribed = true;
            crosshair.OnShoot += HandleShot;
        }
    }

    public override void Update(GameTime gameTime)
    {
        TrySubscribeToShots();
        // AnchorComponent only positions entities under a canvas; these arms are root
        // entities, so resolve their screen-edge positions here every frame. A recoil
        // offsets the resolved position while its kick timer still runs, so the arm
        // never drifts from its slot once the kick decays.
        var rect = new Rectangle(0, 0, ScreenWidth, ScreenHeight);
        for (int i = 0; i < _arms.Count; i++)
        {
            var arm = _arms[i].Arm;
            if (arm.Destroyed)
                continue;

            var (_, slot, kickTarget, kickSeconds) = _arms[i];
            var rest = AnchorComponent.ResolvePosition(AnchorComponent.ToVector2(slot.Preset), slot.Offset, rect);
            if (kickSeconds > 0f)
            {
                var remaining = kickSeconds - (float)gameTime.ElapsedGameTime.TotalSeconds;
                _arms[i] = (_arms[i].Arm, slot, kickTarget, remaining);
                var progress = 1f - Math.Clamp(remaining / KickDecaySeconds, 0f, 1f);
                arm.Position = rest + (kickTarget - rest) * (1f - EaseOutBack(progress));
            }
            else
            {
                arm.Position = rest;
            }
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
        foreach (var (arm, _, _, _) in _arms)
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
        SpawnAnchoredArm(es, new ArmSlot(AnchorPreset.BottomCenter, new Vector2(-141, -20), false), _baseArmSprite);

        // Mutated arms: one per unlocked slot, going around the perimeter.
        for (int i = 0; i < _mutationLevel && i < Slots.Length; i++)
            SpawnAnchoredArm(es, Slots[i], _extraArmSprite);
    }

    // Recoil tuning. KickDecaySeconds is the total kick duration; the peak
    // (KickTarget) is applied immediately and overshoots are eased back to rest.
    private const float KickDecaySeconds = 0.35f;
    private const float RecoilDistance = 32f;

    // Kick direction per arm index: base arm kicks up, bottom-left kicks up-left,
    // right-edge arm kicks left, left-edge arm kicks right. Mirror arms flip X.
    private static readonly Vector2[] KickDirections =
    {
        new Vector2(0, -1),    // base arm: gun points straight up
        new Vector2(-0.5f, -1), // bottom-left: reaches up-right, so kicks up-left
        new Vector2(1, 0),     // right edge: arm reaches left, so kicks left (mirrored)
        new Vector2(1, 0),     // left edge: reaches right, so kicks right
    };

    private bool _subscribed;

    // Barrel-tip anchor offset (in world px, relative to the arm's resolved Position)
    // for the muzzle flash, one per arm index. The arm art is 512px wide at 0.55 scale
    // (~282px) with the barrel tip centered horizontally on the base arm and at the
    // hand end on the side arms; tips live above the hand, about 135px (base) / 120px
    // (side arms) above the origin. Right-edge arms are mirrored, so their tip offset
    // flips in X. The base arm's gun tip is centred at rest X + 113.
    //
    // The flash is drawn BEHIND the gun (below the arm's ZLayer, set in
    // SpawnMuzzleFlash), so the tip itself still covers the sprite's center —
    // the flash is therefore pulled back along the aim axis by
    // FlashSetbackPx from the tip so its bright core sits just behind the
    // barrel mouth instead of in front of the gun.
    private const float FlashSetbackPx = 40f;

    // Tip -> hand direction (art-space, unmirrored) per arm index: where "behind
    // the gun" lies. The base arm's hand is below the tip; the side arms reach
    // right, so their hand is left of the tip; the bottom-left arm reaches
    // up-right, so its hand is down-left of the tip.
    private static Vector2 FlashSetbackDirection(int armIndex) => armIndex switch
    {
        0 => new Vector2(0, 1),
        1 => new Vector2(-0.5f, 1),
        _ => new Vector2(-1, 0),
    };

    private static Vector2 TipOffset(int armIndex, ArmSlot slot)
    {
        Vector2 offset = armIndex switch
        {
            // Base arm: barrel tip is centered on the sprite horizontally
            // (x ~205 of 512) and starts at y ~24 of 512 (CSS y ~554 at rest,
            // i.e. world y ~572), so the offset from the resolved BottomCenter
            // anchor (499, 700) is (+113, -128) in world px.
            0 => new Vector2(113f, -128f),
            // Bottom-left: barrel tip is at the hand end of the reach.
            1 => new Vector2(210f, -120f),
            // Right edge: hand end; X flips for the mirrored slot.
            2 => new Vector2(210f, -120f),
            // Left edge: hand end, reaching right.
            _ => new Vector2(210f, -120f),
        };

        // Pull the flash back toward the hand so it sits behind the barrel;
        // mirrored arms flip both the tip offset and the setback in X.
        var hand = Vector2.Normalize(FlashSetbackDirection(armIndex));
        offset += hand * FlashSetbackPx;
        return slot.Mirror ? new Vector2(-offset.X, offset.Y) : offset;
    }

    private void HandleShot(object sender, CrosshairComponent.ShootEventArgs e)
    {
        if (EntitySystem == null)
            return;

        int armIndex = e.ArmIndex ?? 0; // player clicks fire the base arm
        if (armIndex < 0 || armIndex >= _arms.Count)
            return;

        // Fast-path: kick the arm and spawn the flash, then let Update re-derive
        // the arm's position from its anchor + the remaining kick each frame.
        var (arm, slot, _, _) = _arms[armIndex];
        if (arm.Destroyed)
            return;

        var rect = new Rectangle(0, 0, ScreenWidth, ScreenHeight);
        var rest = AnchorComponent.ResolvePosition(AnchorComponent.ToVector2(slot.Preset), slot.Offset, rect);
        var direction = KickDirections[armIndex];
        if (slot.Mirror)
            direction = new Vector2(-direction.X, direction.Y);
        _arms[armIndex] = (arm, slot, rest + direction * RecoilDistance, KickDecaySeconds);

        // Muzzle flash behind the barrel: the flash is a child of the arm at the
        // tip offset, so it follows the kick automatically. Restart its clip and
        // restore full alpha; it hides itself again when the clip completes.
        foreach (var child in arm.Children)
        {
            var animator = child.GetComponent<AnimatorComponent>();
            if (animator != null && animator.HasState("Pop"))
            {
                animator.Play("Pop");
                var sprite = child.GetComponent<SpriteComponent>();
                if (sprite != null)
                    sprite.Color = Color.White;
                break;
            }
        }
    }

    // Drawn UNDER the arms so the flash peeks out behind the barrel.
    private const int FlashZLayer = ArmZLayer - 1;


    // Ease-out-back with overshoot, in progress terms (0 = just fired, 1 = settled).
    // Returns 0 at fire time, overshoots past 1 mid-decay (the arm dips slightly past
    // its rest position), and settles back to 1 at the end of the kick.
    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float x = Math.Clamp(t, 0f, 1f);
        return (float)(c3 * Math.Pow(x - 1f, 3f) + c1 * Math.Pow(x - 1f, 2f));
    }

    private void SpawnAnchoredArm(EntitySystem es, ArmSlot slot, Sprite armSprite)
    {
        var arm = es.CreateEntity<GameObjectEntity>();

        arm.AddComponent(new SpriteComponent(armSprite));
        if (slot.Mirror)
            arm.Scale = new Vector2(-ArmScale, ArmScale);
        else
            arm.Scale = new Vector2(ArmScale);

        arm.RegisterForInstancedRendering(armSprite);
        arm.SetZLayer(ArmZLayer);

        AttachMuzzleFlash(es, arm, slot);

        _arms.Add((arm, slot, Vector2.Zero, 0f));
    }

    // Persistent muzzle flash, parented to the arm so it inherits the recoil.
    // Hidden until the first shot; HandleShot restarts its clip.
    private void AttachMuzzleFlash(EntitySystem es, Entity arm, ArmSlot slot)
    {
        if (_muzzleFlashSprite == null)
            _muzzleFlashSprite = AssetManager.LoadAsset<Sprite>("Sprites/muzzle_flash_sprite.xml");

        // Instantiate at 0,0, then parent and set the local tip offset: the world's
        // Position getter derives from the parent, so the flash rides the arm.
        // OnAttach loads the prefab's controller (PlayOnAttach=false parks it).
        var flash = es.Instantiate("MuzzleFlash", Vector2.Zero);
        arm.AddChild(flash);
        flash.LocalPosition = TipOffset(_arms.Count, slot);
        flash.SetZLayer(FlashZLayer);

        var sprite = flash.GetComponent<SpriteComponent>();
        if (sprite != null)
            flash.RegisterForInstancedRendering(sprite.Sprite ?? _muzzleFlashSprite);

        var animator = flash.GetComponent<AnimatorComponent>();
        if (animator != null)
        {
            // Park it invisible until the first shot. PlayOnAttach=false in the
            // prefab means OnAttach does not start playback.
            animator.Stop();
            if (sprite != null)
                sprite.Color = Color.Transparent;
            animator.ClipCompleted += (_, _) =>
            {
                animator.Stop();
                if (sprite != null)
                    sprite.Color = Color.Transparent;
            };
        }
    }

    public override void OnDetach()
    {
        if (_subscribed)
        {
            _subscribed = false;
            var crosshair = Owner?.GetComponent<CrosshairComponent>();
            if (crosshair != null)
                crosshair.OnShoot -= HandleShot;
        }

        foreach (var (arm, _, _, _) in _arms)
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
