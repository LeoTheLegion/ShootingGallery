// This file uses nullable reference-type annotations; the project doesn't enable them globally, so
// opt in per-file to keep CS8632 away without touching the rest of the codebase.
#nullable enable
using System;
using CoreEssentials.Audio;
using CoreEssentials.GameSystems.EntitySystems.EntityOOPSystem.Components;
using CoreEssentials.GameSystems.EntitySystems.EntityOOPSystem.Components.BuiltIn;
using CoreEssentials.Scenes;
using Microsoft.Xna.Framework;

namespace ShootingGallery.Core;

/// <summary>
/// Self-contained background-music driver. Lives on a single scene-persistent entity (tagged
/// <c>persist</c>, see CE docs/PersistentEntities.md) so the SAME instance is carried across every
/// LoadScene transition instead of being torn down and restarted — which is what removes the need for
/// an app-level static "MusicManager" shim. The component reads which scene is active each frame and
/// glides its pitch toward that scene's target (slow menu → normal play → very-slow game-over), so
/// transitions ease instead of snapping (the snap read as "audio cuts").
/// </summary>
public class MusicComponent : EntityComponent
{
    // Pitch targets in MonoGame OCTAVES. A negative value lowers pitch AND slows playback (MonoGame ties
    // speed to pitch) — exactly the slow-menu / very-slow-game-over effect. Gameplay stays at 0.
    private const float MenuOctaves     = -0.5f;
    private const float GameplayOctaves =  0.0f;
    private const float GameOverOctaves = -1.0f;

    // Glide tuning: how fast pitch eases toward its target (higher = snappier, ~4 settles in ~0.6s) and
    // the settle threshold that stops per-frame SetInstancePitch churn once close enough.
    private const float GlideRate = 4f;
    private const float Epsilon   = 0.002f;

    // The one persistent instance that actually drives audio. start_menu is both the startup scene and a
    // return target, so returning to it instantiates a fresh MusicComponent beside the carried one — exactly
    // one may play (dedup via this pointer), the rest stay inert. This mirrors the single _id the old shim
    // used; it's an active-instance reference, not a state bag.
    private static MusicComponent? _active;

    private AudioSourceComponent? _source;
    private bool _ensured;
    private float _currentOctaves;

    public override void OnAttach()
    {
        base.OnAttach();
        _source = Owner.GetComponent<AudioSourceComponent>();
    }

    public override void Update(GameTime gameTime)
    {
        if (!_ensured || _source == null)
            EnsureActiveSource();

        // Only the active instance glides/steers. (A duplicate that failed to become active destroys
        // itself in EnsureActiveSource, so a live component here is always the active one.)
        if (_active != this || _source == null) return;

        float target = TargetOctavesFor(Game?.SceneManager.CurrentScene);
        GlideToward(target, (float)gameTime.ElapsedGameTime.TotalSeconds);
    }

    // Runs once per component. Starts the looping track on the FIRST instance only, or destroys a
    // DUPLICATE. start_menu is both startup and a return target, so returning to it re-parses a fresh
    // music entity while the carried one is re-adopted — exactly one may own the track (dedup via the
    // static pointer); any extra self-destructs so nothing leaks or doubles the audio. Runs in Update
    // (not OnAttach) because CE's AssetManager is initialized once Run() begins.
    private void EnsureActiveSource()
    {
        _ensured = true;

        if (_source == null || string.IsNullOrWhiteSpace(_source.SoundAsset)) return;

        // We're a return-to-menu duplicate: another instance already owns the (still-playing) track.
        // Destroy our own entity — it is inert, never started an instance, so its OnDetach stops nothing.
        if (_active != null && _active != this)
        {
            Owner.Destroy();
            return;
        }

        _active = this;
        _source.Pitch = RatioFromOctaves(MenuOctaves);
        _currentOctaves = MenuOctaves;
        _source.Play(); // PlayOnAttach=false, so this is the single start.
    }

    // Exponential approach: framerate-independent and eases out naturally. No-op once settled.
    private void GlideToward(float targetOctaves, float dt)
    {
        float diff = targetOctaves - _currentOctaves;
        if (Math.Abs(diff) < Epsilon)
        {
            if (_currentOctaves != targetOctaves)
            {
                _currentOctaves = targetOctaves;
                SetPitch(targetOctaves);
            }
            return;
        }

        float t = 1f - (float)Math.Exp(-GlideRate * dt);
        _currentOctaves += diff * t;
        SetPitch(_currentOctaves);
    }

    private void SetPitch(float octaves)
    {
        if (_source?.InstanceId != null)
            AudioManager.Instance.SetInstancePitch(_source.InstanceId, RatioFromOctaves(octaves));
    }

    // Convert MonoGame pitch (octaves) to the ratio CE's SetInstancePitch expects. CE computes 12*log2(ratio)
    // and hands it to MonoGame as octaves, so to land on target T we need ratio = 2^(T/12). Kept in one place
    // so the unit conversion isn't repeated. Clamped to ±0.97: MonoGame hard-bounds SoundEffectInstance.Pitch
    // to [-1, +1] octaves and THROWS outside it; right at the boundary a float round-trip can overshoot ±1.0
    // and throw, so we keep a safe margin while still giving ~half speed (effectively "very slow").
    // Public so the one-shot SFX path (GameDirectorComponent.PlaySfx) can reuse the exact same
    // octaves→ratio conversion + clamp, keeping the unit math in one place.
    public static float RatioFromOctaves(float octaves)
    {
        octaves = Math.Clamp(octaves, -0.97f, 0.97f);
        return (float)Math.Pow(2.0, octaves / 12.0);
    }

    private static float TargetOctavesFor(Scene? scene)
    {
        var asset = (scene as DataDrivenScene)?.AssetName ?? "";
        return asset switch
        {
            _ when asset.EndsWith("game_scene.xml") => GameplayOctaves,
            _ when asset.EndsWith("game_over.xml")  => GameOverOctaves,
            _                                        => MenuOctaves, // menu + loading default to slow/low
        };
    }
}

