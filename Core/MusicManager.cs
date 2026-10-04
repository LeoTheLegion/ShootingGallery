using System;
using CoreEssentials.Audio;
using Microsoft.Xna.Framework;

namespace ShootingGallery.Core;

/// <summary>
/// Owns the single continuous background track that plays across every scene. CE has no
/// persist-across-scenes entity, so each scene's own AudioSourceComponent restarted the music from
/// t=0 on entry (the "it resets" bug). Instead this manager starts ONE looping instance through the
/// global AudioManager singleton — which outlives scene unload — so the track keeps playing at its
/// current position across every transition. Per scene we only retune its pitch (applied live),
/// turning the reset into a feature: low in the menu, normal in-game, very slow at game-over.
/// </summary>
public static class MusicManager
{
    // Both "music" clips are the same recording, so one persistent track covers all scenes; only its
    // pitch changes per scene. The descriptor's <Loop>true</Loop> + AudioManager's auto-restart keep it alive.
    private const string Track = "Audio/music_gameplay_sound.xml";

    // Pitch targets in OCTAVES (MonoGame's native unit). MonoGame hard-bounds SoundEffectInstance.Pitch
    // to [-1, +1] and THROWS outside it, so every value we pass must stay in that range. A negative value
    // lowers pitch AND slows playback (MonoGame ties speed to pitch), which is exactly the "slow menu /
    // very slow game-over" effect. Gameplay stays at 0 (normal).
    public const float MenuOctaves     = -0.5f; // slow + low (a fifth down, ~70% speed)
    public const float GameplayOctaves =  0.0f; // normal speed/pitch
    public const float GameOverOctaves = -1.0f; // very slow (max: half speed, an octave down)

    // How fast the pitch glides toward its target (higher = snappier). ~4 settles in roughly 0.6s.
    private const float GlideRate = 4f;
    // Stop nudging once within this many octaves of target — avoids endless sub-precision SetInstancePitch calls.
    private const float Epsilon = 0.002f;

    private static string _id;
    private static bool _started;
    private static float _targetOctaves;   // where the pitch is headed
    private static float _currentOctaves;  // what's actually applied right now

    /// <summary>
    /// Converts a MonoGame pitch in octaves to the ratio CE's SetInstancePitch expects. CE computes
    /// 12*log2(ratio) and hands it to MonoGame as octaves, so to land on target octave T we need
    /// ratio = 2^(T/12). Kept in one place so this unit conversion isn't repeated (and misread).
    /// </summary>
    public static float RatioFromOctaves(float octaves)
    {
        // Keep a margin inside MonoGame's hard [-1,+1] Pitch bounds: the ratio round-trips through a
        // float, and right at the boundary that precision loss can push CE's 12*log2(ratio) just past
        // ±1.0 and throw (ArgumentOutOfRangeException). Clamping to ±0.97 stays safely in range while
        // still giving ~half speed at -0.97 — effectively "very slow".
        octaves = Math.Clamp(octaves, -0.97f, 0.97f);
        return (float)Math.Pow(2.0, octaves / 12.0);
    }

    /// <summary>
    /// Starts the track on first use (snapping straight to the given pitch — no glide into a fresh start),
    /// then, on every later call, only RETARGETS it: the actual move is a smooth glide done in Update, so
    /// scene transitions ease between pitches instead of snapping. Safe to call on every transition:
    /// playback position is preserved because the instance lives in the global AudioManager — only its
    /// speed/pitch changes.
    /// </summary>
    /// <param name="octaves">MonoGame pitch in octaves, -1..+1 (negative = lower + slower).</param>
    public static void PlayForScene(float octaves)
    {
        if (!_started)
        {
            _started = true;
            _id = AudioManager.Instance.PlaySound(Track, AudioChannel.Music);
            _currentOctaves = octaves;   // first start: be there immediately
            _targetOctaves  = octaves;
            AudioManager.Instance.SetInstancePitch(_id, RatioFromOctaves(octaves));
            return;
        }

        _targetOctaves = octaves;   // Update() glides toward it each frame
    }

    /// <summary>
    /// Drives the pitch glide — must be called once per frame (a MusicGlideComponent in each scene does
    /// this). Exponential approach keeps it framerate-independent and easing out naturally; no-op once
    /// settled. The state lives here (static) so the glide is continuous even as scenes swap components.
    /// </summary>
    public static void Update(GameTime gameTime)
    {
        if (!_started || _id == null)
            return;

        float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        float diff = _targetOctaves - _currentOctaves;

        if (Math.Abs(diff) < Epsilon)
        {
            // Snap exactly to target once close enough, then stop touching the instance.
            if (_currentOctaves != _targetOctaves)
            {
                _currentOctaves = _targetOctaves;
                AudioManager.Instance.SetInstancePitch(_id, RatioFromOctaves(_currentOctaves));
            }
            return;
        }

        float t = 1f - (float)Math.Exp(-GlideRate * dt);
        _currentOctaves += diff * t;
        AudioManager.Instance.SetInstancePitch(_id, RatioFromOctaves(_currentOctaves));
    }
}
