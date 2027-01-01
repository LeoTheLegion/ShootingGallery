using System;
using System.Linq;
using CoreEssentials.Assets;
using CoreEssentials.GameSystems.EntitySystems.EntityOOPSystem.Components;
using CoreEssentials.GameSystems.EntitySystems.EntityOOPSystem.Components.BuiltIn;
using CoreEssentials.Tweening;
using Microsoft.Xna.Framework;
using ShootingGallery.Core;

namespace ShootingGallery.Core;

/// <summary>
/// All target gameplay (growth, hit testing, scoring, radiation, bomb fade) as a single
/// composable component. The entity itself is a plain GameObjectEntity declared in the
/// target template XML; this component owns the sprite and all behavior.
/// Sprite/tween setup is deferred to the first Update because template instantiation
/// applies XML-settable properties (e.g. <see cref="Type"/>) only after OnAttach.
/// </summary>
public class TargetComponent : EntityComponent
{
    /// <summary>The kind of target this component behaves as.</summary>
    public enum TargetType { Standard, Radioactive, Bomb }

    // Which target behavior to run (set from template XML).
    public TargetType Type { get; set; } = TargetType.Standard;

    // Events (consumed by the director component)
    public event EventHandler<TargetScoreEventArgs> OnScore;
    public event EventHandler OnGameOver;
    public event EventHandler<TargetRadiationEventArgs> OnRadiationChange;
    public event EventHandler<Vector2> OnDestroyed;

    public class TargetScoreEventArgs : EventArgs
    {
        public int Score { get; }
        public Vector2 Position { get; }
        public TargetScoreEventArgs(int score, Vector2 position)
        {
            Score = score;
            Position = position;
        }
    }

    public class TargetRadiationEventArgs : EventArgs
    {
        public float RadiationAmount { get; }
        public TargetRadiationEventArgs(float radiationAmount)
        {
            RadiationAmount = radiationAmount;
        }
    }

    // Balance configuration resolved by tag in OnAttach (declared on the "GameConfig" entity in
    // game_scene.xml). No statics — every value is declarative data.
    private GameConfigComponent _config;

    // State
    private bool _initialized;
    private float _scale;
    private SpriteComponent _spriteComponent;
    private TweenFloat _growthTween;
    private Color _tintColor = Color.White;
    private double _lifeTime;
    private bool _isDestroyed;

    public bool IsDestroyed => _isDestroyed;

    /// <summary>True once the growth tween has reached full size (scale >= large threshold).</summary>
    public bool IsFullyGrown => _config != null && _scale >= _config.TargetGrowthLarge;

    /// <summary>
    /// The rendered + hit-testable scale. Radioactive targets are drawn smaller (RadioactiveTargetScale)
    /// so their high score is a precision reward rather than an easy-to-see freebie; regular/bomb use the
    /// raw growth value. Scoring tiers still key off the raw _scale, so this only affects size/hitbox.
    /// </summary>
    private float EffectiveScale =>
        Type == TargetType.Radioactive && _config != null ? _scale * _config.RadioactiveTargetScale : _scale;

    /// <summary>
    /// Component creation (sprite + tween) happens here, outside the entity's per-frame
    /// component enumeration — adding a component from within Update would mutate the
    /// collection being enumerated and throw. Only the tint depends on the XML-set
    /// <see cref="Type"/> property, so that part is deferred to the first Update.
    /// </summary>
    public override void OnAttach()
    {
        base.OnAttach();

        // Resolve balance configuration by tag (declared on the "GameConfig" entity in scene XML).
        // The config entity is already in the scene, and this target has its system reference set
        // before OnAttach runs, so the lookup succeeds here.
        _config = EntitySystem?.GetEntitiesByTag("GameConfig")
            .Select(e => e.GetComponent<GameConfigComponent>())
            .FirstOrDefault(c => c != null);
        if (_config == null)
            return;

        _scale = _config.TargetDefaultScale;

        // The SpriteComponent and TweenComponent are declared in the target prefab XML (declared
        // before this component), so we grab them here rather than adding components to the entity
        // — adding a component from within OnAttach would mutate the collection CE is enumerating.
        var sprite = AssetManager.LoadAsset<Sprite>("Sprites/target_sprite.xml");
        _spriteComponent = Owner.GetComponent<SpriteComponent>();
        if (_spriteComponent != null && _spriteComponent.Sprite == null)
            _spriteComponent.Sprite = sprite;

        Owner.RegisterForInstancedRendering(sprite);
        Owner.SetZLayer(0);

        var tweenComponent = Owner.GetComponent<TweenComponent>();
        if (tweenComponent != null)
            _growthTween = tweenComponent.TweenToFloat(0f, 1f, _config.TimeToFullSize);
    }

    public override void Update(GameTime gameTime)
    {
        if (Owner == null || Owner.Destroyed)
            return;

        EnsureInitialized();

        // Growth: tween 0 -> 1 drives the scale (same as the old entity's Update)
        if (_growthTween != null)
        {
            _scale = _growthTween.GetValue();
            Owner.Scale = new Vector2(EffectiveScale);
        }

        // Bomb lifetime fade
        if (Type == TargetType.Bomb)
        {
            _lifeTime += gameTime.ElapsedGameTime.TotalSeconds;
            if (_lifeTime > _config.BombFadeStartTime)
            {
                float fadeProgress = (float)((_lifeTime - _config.BombFadeStartTime) / _config.BombFadeDuration);
                float alpha = Math.Max(0, 1.0f - fadeProgress);
                byte alphaByte = (byte)Math.Round(alpha * 255);
                // Fade a WHITE tint: the red is already baked into target_bomb.png, so multiplying
                // a red tint over it would double-darken. Alpha alone gives the warning pulse.
                _tintColor = new Color((byte)255, (byte)255, (byte)255, alphaByte);
                if (_spriteComponent != null)
                    _spriteComponent.Color = _tintColor;

                if (alpha <= 0)
                    Destroy();
            }
        }
    }

    /// <summary>
    /// One-time tint setup. Deferred from OnAttach because template XML applies the
    /// <see cref="Type"/> property only after attach.
    /// </summary>
    private void EnsureInitialized()
    {
        if (_initialized)
            return;
        _initialized = true;

        switch (Type)
        {
            case TargetType.Radioactive:
                _tintColor = new Color(0, 255, 0);
                break;
            case TargetType.Bomb:
                // Red + skull are baked into the bomb texture (target_bomb.png), so a white resting
                // tint keeps them true; the pre-death warning pulse fades this alpha (see Update).
                _tintColor = Color.White;
                break;
        }

        if (_spriteComponent != null)
            _spriteComponent.Color = _tintColor;

        Owner.Scale = new Vector2(_scale);
    }

    /// <summary>
    /// Called by the director when a shot lands. Hit if the shot is within
    /// TargetRadius * current scale of the target center.
    /// </summary>
    public void HandleShot(Vector2 shotPosition)
    {
        // Duplicate shots can arrive before the destroyed entity is swept; ignore them.
        if (_isDestroyed)
            return;

        float distanceToShot = Vector2.Distance(Owner.Position, shotPosition);

        if (_config != null && distanceToShot < _config.TargetRadius * EffectiveScale)
            ProcessHit();
    }

    private void ProcessHit()
    {
        switch (Type)
        {
            case TargetType.Standard:
                ReportScore(CalculateScore(_config.ScoreRegularLarge,
                                           _config.ScoreRegularMedium,
                                           _config.ScoreRegularSmall));
                OnRadiationChange?.Invoke(this, new TargetRadiationEventArgs(_config.RadiationRegular));
                SpawnBreak(Color.White);
                SpawnEffect("TargetShatter");
                Destroy();
                break;

            case TargetType.Radioactive:
                ReportScore(CalculateScore(_config.ScoreRadioactiveLarge,
                                           _config.ScoreRadioactiveMedium,
                                           _config.ScoreRadioactiveSmall));
                OnRadiationChange?.Invoke(this, new TargetRadiationEventArgs(_config.RadiationRadioactive));
                // Radioactive breaks/shatter read green: tint the break sprite, and
                // use the green shatter variant instead of the white-hot one.
                SpawnBreak(Color.FromNonPremultiplied(80, 230, 80, 255));
                SpawnEffect("TargetShatterGreen");
                Destroy();
                break;

            case TargetType.Bomb:
                // Big fireball first so it plays during the game-over transition, then end the round.
                SpawnEffect("BombEffect");
                OnGameOver?.Invoke(this, EventArgs.Empty);
                break;
        }
    }

    /// <summary>
    /// Spawns a transient effect prefab at this target's position. The effect is an independent entity
    /// that self-destructs via its own EffectComponent lifetime, so it keeps playing after this target
    /// (or the whole round) is torn down.
    /// </summary>
    private void SpawnEffect(string prefabName)
    {
        InstantiatePrefab(prefabName, Owner.Position);
    }

    /// <summary>
    /// Spawns the bullseye break effect, tinting its sprite with <paramref name="tint"/>
    /// (white for standard targets, green for radioactive ones). The tint is poked
    /// right after instantiation, before the effect's first Update, so
    /// EffectComponent.EnsureInitialized picks it up.
    /// </summary>
    private void SpawnBreak(Color tint)
    {
        var effect = InstantiatePrefab("TargetBreak", Owner.Position)
            ?.GetComponent<EffectComponent>();
        if (effect != null)
            effect.Tint = tint;
    }

    private int CalculateScore(int large, int medium, int small)
    {
        if (_scale >= _config.TargetGrowthLarge)
            return large;
        if (_scale >= _config.TargetGrowthMedium)
            return medium;
        return small;
    }

    private void ReportScore(int score)
    {
        // Unity-style: instantiate the "Popup" prefab; its XML defaults (duration 2s, white,
        // scale 1.3) apply — only the text varies per hit.
        var popup = InstantiatePrefab("Popup", Owner.Position)?.GetComponent<FloatingPopUpComponent>();
        if (popup != null)
            popup.Text = score.ToString();

        OnScore?.Invoke(this, new TargetScoreEventArgs(score, Owner.Position));
    }

    /// <summary>Destroys the owning entity and fires OnDestroyed with its final position.</summary>
    public void Destroy()
    {
        if (_isDestroyed)
            return;

        _isDestroyed = true;
        Vector2 position = Owner.Position;
        Owner.Destroy();
        OnDestroyed?.Invoke(this, position);
    }
}
