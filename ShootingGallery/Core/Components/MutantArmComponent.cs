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
/// — never near the cursor. Each arm is a child at LocalPosition Zero of a root pivot
/// entity, so the pivot's Position/Rotation can aim the arm around its shoulder without
/// moving the anchor. AnchorComponent.Update cannot position root entities (it only
/// resolves a canvas up the parent chain), so this component drives pivot Position itself.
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
/// origin is the left edge, below vertical center on the shoulder below the screen,
/// so its X offset shifts it to screen center and the pivot rotation swings the
/// whole arm, while its Y offset still drops the gun tip just below the game area
/// with the sleeve cut off at the screen bottom.
///
/// Recoil: every shot kicks the firing arm along its aim direction and spawns a muzzle
/// flash at the barrel tip. Player clicks fire the base arm; mutated arms fire when a
/// random shot is triggered (CrosshairComponent.ShootEventArgs.ArmIndex 1..N). The arms
/// are still re-anchored every frame in Update, so a recoil is rendered as a temporary
/// Position offset that decays — never by moving the anchor.
/// Aim: each frame the pivot rotates (clamped, dead-zoned, exponentially smoothed)
/// by how far the mouse sits off the barrel's rest line (a linear projection, not
/// a bearing delta, so the rotation tracks smoothly instead of saturating at the
/// clamp), and shifts a few pixels toward it in screen space; the muzzle flash's
/// LocalPosition is re-derived from the pivot rotation because CE adds child
/// offsets unrotated.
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
    // Per arm: root pivot (Position/Rotation driven in Update), arm child,
    // slot, recoil kick state, smoothed aim state, and the cached flash child.
    private readonly List<(Entity Pivot, Entity Arm, ArmSlot Slot, Vector2 KickTarget, float KickSeconds, float CurrentRotation, Vector2 CurrentShift, Entity Flash)> _arms = new();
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

    // Aim tuning: pivot rotation (radians) toward the mouse, clamped per arm and
    // zeroed inside the dead zone; aim shift (screen-space pixels) toward the mouse,
    // zeroed only when the mouse is (nearly) on the pivot itself. Both smooth with the
    // same exponential factor as the kick, so mouse-at-rest (rotation 0, shift zero)
    // is the exact preserved baseline.
    private const float AimDeadZoneRadians = 3f * (MathF.PI / 180f);
    private const float BaseAimMaxRadians = 20f * (MathF.PI / 180f);
    private const float SideAimMaxRadians = 12f * (MathF.PI / 180f);
    // Perpendicular mouse travel (px) that reaches the base arm's full
    // ±20° range; side arms scale it by their smaller clamp.
    private const float AimGainPx = 700f;
    private const float AimShiftMaxX = 10f;
    private const float AimShiftMaxY = 8f;
    private const float AimSmoothRate = 10f;

    // Hand tilt (Effects/ArmTilt): a fake-perspective shear + edge shade driven
    // by the aim delta from rest. The lean is toward the side the mouse has
    // pulled the aim, and 0 at rest — the flat sprite at rotation/shift zero.
    // Values are quantized before SetFloat so nearby aim angles batch into one
    // render run instead of splitting per unique float. The shear is expressed
    // in logical screen pixels (see ArmTilt.fx): the ±20deg base and ±12deg
    // side clamps map to ±18px / ±10.8px via this scale.
    private const float TiltPxPerRadian = 51.6f;
    private const float TiltQuantizePx = 4f;
    private const float ShadePerRadian = 0.5f;
    private const float ShadeQuantizeStep = 0.05f;

    public override void Update(GameTime gameTime)
    {
        TrySubscribeToShots();
        // AnchorComponent only positions entities under a canvas; the pivots are
        // root entities, so resolve their screen-edge positions here every frame.
        // Recoil offsets the resolved position while its kick timer still runs,
        // and the aim shift adds on top — the arm never drifts from its slot once
        // the kick decays and the mouse returns to rest.
        var rect = new Rectangle(0, 0, ScreenWidth, ScreenHeight);
        float elapsed = (float)gameTime.ElapsedGameTime.TotalSeconds;
        float smooth = 1f - MathF.Exp(-AimSmoothRate * elapsed);
        Vector2 mouse = Owner?.Position ?? Vector2.Zero;
        for (int i = 0; i < _arms.Count; i++)
        {
            var (pivot, arm, slot, kickTarget, kickSeconds, currentRotation, currentShift, flash) = _arms[i];
            if (pivot.Destroyed || arm.Destroyed)
                continue;

            var rest = AnchorComponent.ResolvePosition(AnchorComponent.ToVector2(slot.Preset), slot.Offset, rect);
            Vector2 recoil = Vector2.Zero;
            float newKickSeconds = kickSeconds;
            if (kickSeconds > 0f)
            {
                var remaining = kickSeconds - elapsed;
                newKickSeconds = remaining;
                var progress = 1f - Math.Clamp(remaining / KickDecaySeconds, 0f, 1f);
                // KickTarget is the peak; EaseOutBack overshoots past 1 mid-decay.
                recoil = (kickTarget - rest) * (1f - EaseOutBack(progress));
            }

            // Aim: lean the pivot by how far the mouse sits to one side of the
            // barrel's rest line (from RawTipOffset, since no arm points
            // horizontally: ~-49deg base, ~-24..-35deg side arms; mirrors
            // X-flip the art, so their rest direction is pi - art angle).
            // A bearing-based delta saturates at the clamp for almost the whole
            // play field because the pivot sits at the screen edge, so instead
            // project the mouse displacement onto the axis perpendicular to the
            // rest direction and scale by AimGainPx: linear and smooth across
            // the field, 0 on the line of fire, and the same screen-space lean
            // for mirrored arms (no mirroring adjustment: the draw transform
            // is R(theta) * F * art for a mirrored child, and RotatedOffset
            // applies the same flip-then-rotate).
            Vector2 toMouse = mouse - rest;
            float artAngle = MathF.Atan2(RawTipOffset(i).Y, RawTipOffset(i).X);
            float restDirection = slot.Mirror ? MathF.PI - artAngle : artAngle;
            var perpendicular = new Vector2(-MathF.Sin(restDirection), MathF.Cos(restDirection));
            float maxRadians = i == 0 ? BaseAimMaxRadians : SideAimMaxRadians;
            // Perpendicular travel for the full base-arm range; side arms scale
            // proportionally so the whole field maps into their smaller clamp.
            float fullTravel = AimGainPx * maxRadians / BaseAimMaxRadians;
            float target = Math.Clamp(
                Vector2.Dot(toMouse, perpendicular) / fullTravel * maxRadians,
                -maxRadians, maxRadians);
            if (MathF.Abs(target) <= AimDeadZoneRadians)
                target = 0f;

            // Aim shift is screen-space only (mouse above shifts the arm up,
            // regardless of mirroring) and keys off the raw aim distance rather
            // than the rotation dead zone, so it tracks the mouse smoothly
            // instead of jumping when the angle crosses 3deg.
            Vector2 targetShift = toMouse.Length() <= 2f
                ? Vector2.Zero
                : new Vector2(Math.Clamp(toMouse.X, -AimShiftMaxX, AimShiftMaxX),
                    Math.Clamp(toMouse.Y, -AimShiftMaxY, AimShiftMaxY));

            currentRotation += (target - currentRotation) * smooth;
            currentShift += (targetShift - currentShift) * smooth;
            _arms[i] = (pivot, arm, slot, kickTarget, newKickSeconds, currentRotation, currentShift, flash);

            // Tilt the hand with the aim: the shear scales with the smoothed
            // rotation, so the lean grows as the pivot eases toward the mouse
            // and settles back to flat at rest. Mirrored arms lean the same
            // screen-space way — Tilt uses UV.x of the drawn (already flipped)
            // quad, so no mirror adjustment here either.
            var shader = arm.GetComponent<ShaderComponent>();
            if (shader != null)
            {
                float tiltPx = MathF.Round(currentRotation * TiltPxPerRadian / TiltQuantizePx) * TiltQuantizePx;
                float shade = MathF.Round(currentRotation * ShadePerRadian / ShadeQuantizeStep) * ShadeQuantizeStep;
                shader.SetFloat("Tilt", tiltPx);
                shader.SetFloat("DepthShade", shade);
            }

            pivot.Position = rest + recoil + currentShift;
            pivot.Rotation = currentRotation;

            // Re-derive the flash offset each frame: CE adds child offsets
            // unrotated, so the flash must be rotated about the pivot here.
            if (flash != null && !flash.Destroyed)
                flash.LocalPosition = RotatedOffset(RawTipOffset(i), currentRotation, slot.Mirror);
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
        foreach (var (pivot, arm, _, _, _, _, _, _) in _arms)
        {
            // Destroying the pivot destroys its arm child; destroy the arm
            // explicitly too when it somehow outlives the pivot.
            if (!pivot.Destroyed)
                pivot.Destroy();
            if (!arm.Destroyed)
                arm.Destroy();
        }
        _arms.Clear();

        var es = EntitySystem;
        if (es == null)
            return;

        if (_baseArmSprite == null)
            _baseArmSprite = AssetManager.LoadAsset<Sprite>(BaseArmSpriteAsset);
        if (_extraArmSprite == null)
            _extraArmSprite = AssetManager.LoadAsset<Sprite>(ExtraArmSpriteAsset);

        // Base arm: bottom-center, gun tip just below the game area. The sprite's
        // origin is its left edge, 164 source px below vertical center (see
        // mutant_arm_extra_sprite.xml), so the -141 X offset centers the 512px-wide
        // art on screen (640 - 141 = 499) and the +70 Y offset lands the origin —
        // the shoulder — at y 790, below the screen. Rotating about the shoulder
        // swings the whole arm; the drop still puts the gun tip at y ~565, just
        // below the spawn area's bottom edge (550), with the sleeve cut off at
        // the screen bottom.
        SpawnAnchoredArm(es, new ArmSlot(AnchorPreset.BottomCenter, new Vector2(-141, 70), false), _baseArmSprite);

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

    /// <summary>World px the base arm's origin sits below vertical center:
    /// (420 - 256) source px at ArmScale 0.55. Mirrors the shoulder drop in
    /// mutant_arm_extra_sprite.xml when measuring from the origin.</summary>
    private const float BaseArmShoulderDropPx = 90.2f;

    /// <summary>Unrotated tip offset (tip + hand setback) in art space, before the
    /// slot's mirror flip. <see cref="TipOffset"/> applies that flip; Update
    /// rotates the raw vector about the pivot for the current rotation.</summary>
    private static Vector2 RawTipOffset(int armIndex)
    {
        Vector2 offset = armIndex switch
        {
            // Base arm: barrel tip is centered on the sprite horizontally
            // (x ~205 of 512) and starts at y ~24 of 512 (CSS y ~554 at rest,
            // i.e. world y ~572). Measured from the shoulder origin (0, 420),
            // the offset from the resolved BottomCenter anchor (499, 790) is
            // (+113, -218.2) in world px.
            0 => new Vector2(113f, -128f - BaseArmShoulderDropPx),
            // Bottom-left: barrel tip is at the hand end of the reach.
            1 => new Vector2(210f, -120f),
            // Right edge: hand end; X flips for the mirrored slot.
            2 => new Vector2(210f, -120f),
            // Left edge: hand end, reaching right.
            _ => new Vector2(210f, -120f),
        };

        // Pull the flash back toward the hand so it sits behind the barrel.
        var hand = Vector2.Normalize(FlashSetbackDirection(armIndex));
        offset += hand * FlashSetbackPx;
        return offset;
    }

    /// <summary>Unrotated tip offset as before: the raw art-space offset, X-flipped
    /// for mirrored slots (used at spawn).</summary>
    private static Vector2 TipOffset(int armIndex, ArmSlot slot)
    {
        var offset = RawTipOffset(armIndex);
        return slot.Mirror ? new Vector2(-offset.X, offset.Y) : offset;
    }

    /// <summary>World-space flash offset about the pivot: X-flip first if mirrored
    /// (so the pre-flip art space maps to screen space), then rotate by the
    /// pivot's current rotation. At rotation 0 this equals
    /// <see cref="TipOffset"/> exactly.</summary>
    private static Vector2 RotatedOffset(Vector2 raw, float rotation, bool mirrored)
    {
        var v = mirrored ? new Vector2(-raw.X, raw.Y) : raw;
        float cos = MathF.Cos(rotation);
        float sin = MathF.Sin(rotation);
        return new Vector2(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos);
    }

    private void HandleShot(object sender, CrosshairComponent.ShootEventArgs e)
    {
        if (EntitySystem == null)
            return;

        int armIndex = e.ArmIndex ?? 0; // player clicks fire the base arm
        if (armIndex < 0 || armIndex >= _arms.Count)
            return;

        // Fast-path: kick the pivot and spawn the flash, then let Update
        // re-derive the pivot's position from its anchor + the remaining kick
        // (+ aim shift) each frame.
        var (pivot, arm, slot, _, _, currentRotation, currentShift, flash) = _arms[armIndex];
        if (pivot.Destroyed || arm.Destroyed)
            return;

        var rect = new Rectangle(0, 0, ScreenWidth, ScreenHeight);
        var rest = AnchorComponent.ResolvePosition(AnchorComponent.ToVector2(slot.Preset), slot.Offset, rect);
        var direction = KickDirections[armIndex];
        if (slot.Mirror)
            direction = new Vector2(-direction.X, direction.Y);
        _arms[armIndex] = (pivot, arm, slot, rest + direction * RecoilDistance, KickDecaySeconds,
            currentRotation, currentShift, flash);

        // Muzzle flash behind the barrel: the flash is a child of the arm at
        // the (pivot-rotated) tip offset, so it follows kick and aim. Restart
        // its clip and restore full alpha; it hides itself again when the clip
        // completes. Prefer the cached flash; fall back to the Children scan
        // if the cache is stale.
        Entity flashEntity = flash != null && !flash.Destroyed ? flash : null;
        if (flashEntity == null)
        {
            foreach (var child in arm.Children)
            {
                if (child.GetComponent<AnimatorComponent>()?.HasState("Pop") == true)
                {
                    flashEntity = child;
                    break;
                }
            }
        }

        if (flashEntity != null)
        {
            var animator = flashEntity.GetComponent<AnimatorComponent>();
            if (animator != null && animator.HasState("Pop"))
            {
                animator.Play("Pop");
                var sprite = flashEntity.GetComponent<SpriteComponent>();
                if (sprite != null)
                    sprite.Color = Color.White;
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
        // Root pivot owns Position/Rotation; the arm child sits at LocalPosition
        // Zero so the pivot's rotation aims the sprite around the shoulder
        // without moving the anchor. The flash remains a child of the ARM, so
        // it still inherits the pivot (and kick) via the arm.
        var pivot = es.CreateEntity<GameObjectEntity>();
        var arm = es.CreateEntity<GameObjectEntity>();
        pivot.AddChild(arm);
        arm.LocalPosition = Vector2.Zero;

        // Game-only fake-perspective tilt (Effects/ArmTilt), driven from Update:
        // the hand leans toward the mouse beyond the pivot rotation alone.
        // Declared BEFORE the SpriteComponent: SpriteComponent auto-creates a
        // basic ShaderComponent on attach when none exists (and an AddComponent
        // after would collide with it), and the effect resolves in OnAttach,
        // so the asset must be set before attach. SetFloat initial values so
        // the first frame is flat before Update runs.
        var tilt = new ShaderComponent { EffectAsset = "Effects/ArmTilt" };
        tilt.SetFloat("Tilt", 0f);
        tilt.SetFloat("DepthShade", 0f);
        arm.AddComponent(tilt);
        arm.AddComponent(new SpriteComponent(armSprite));
        if (slot.Mirror)
            arm.Scale = new Vector2(-ArmScale, ArmScale);
        else
            arm.Scale = new Vector2(ArmScale);

        arm.RegisterForInstancedRendering(armSprite);
        arm.SetZLayer(ArmZLayer);

        var flash = AttachMuzzleFlash(es, arm, slot);

        _arms.Add((pivot, arm, slot, Vector2.Zero, 0f, 0f, Vector2.Zero, flash));
    }

    // Persistent muzzle flash, parented to the arm so it inherits the pivot
    // (and recoil). Hidden until the first shot; HandleShot restarts its clip.
    // Returns the flash entity so Update can cache its reference.
    private Entity AttachMuzzleFlash(EntitySystem es, Entity arm, ArmSlot slot)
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

        return flash;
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

        foreach (var (pivot, arm, _, _, _, _, _, _) in _arms)
        {
            if (!pivot.Destroyed)
                pivot.Destroy();
            if (!arm.Destroyed)
                arm.Destroy();
        }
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
