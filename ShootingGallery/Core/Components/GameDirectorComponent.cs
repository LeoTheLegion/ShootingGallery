using System;
using System.Collections.Generic;
using System.Linq;
using CoreEssentials.Audio;
using CoreEssentials.GameSystems.EntitySystems.EntityOOPSystem;
using CoreEssentials.GameSystems.EntitySystems.EntityOOPSystem.Components;
using CoreEssentials.GameSystems.EntitySystems.EntityOOPSystem.Components.BuiltIn;
using CoreEssentials.Inputs;
using CoreEssentials.Utils;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ShootingGallery.Core;

/// <summary>
/// The round "director": timer, score, time multiplier, target grid, spawning, shot
/// resolution, radiation/mutation, and game-over detection — all as one component on a
/// hidden GameObjectEntity declared in the scene XML. Replaces the old GameManager and
/// RadiationManager entities. All references (labels, crosshair) are resolved lazily on the
/// first Update via FindById/tag lookups, so the scene file is pure data.
/// </summary>
public class GameDirectorComponent : EntityComponent
{
    // Balance configuration resolved by tag in Bootstrap (declared on the "GameConfig" entity in
    // game_scene.xml). All tuning lives in that data component — no statics here.
    private GameConfigComponent _config;

    // Radiation / mutation configuration
    private const float MAX_RADIATION = 100f;
    private readonly float[] MUTATION_THRESHOLDS = { 0.25f, 0.5f, 0.75f };

    // SFX asset keys (descriptor XMLs in Content/Audio; see Content/Audio/README.md for the CC0 swap-in).
    private const string SfxGunshot     = "Audio/gunshot_sound.xml";
    private const string SfxHit         = "Audio/hit_sound.xml";
    private const string SfxRadioactive = "Audio/radioactive_sound.xml";
    private const string SfxBomb        = "Audio/bomb_sound.xml";
    private const string SfxGameOver    = "Audio/gameover_sound.xml";

    // Per-shot pitch jitter so repeated SFX don't sound identical: a small random nudge in MonoGame
    // octaves (hard-bounded to [-1, +1]) applied right after the one-shot starts. We stay well inside at
    // [-0.4, +0.4] and convert to CE's ratio via MusicComponent.RatioFromOctaves.
    private static readonly System.Random _sfxRandom = new();

    /// <summary>
    /// Plays a one-shot SFX on the Sfx channel (duckable independently of music) with a small random
    /// pitch nudge so back-to-back plays vary slightly instead of sounding like a metronome.
    /// </summary>
    private static void PlaySfx(string asset)
    {
        var id = AudioManager.Instance.PlayOneShotSound(asset, AudioChannel.Sfx);

        float octaves = -0.4f + (float)_sfxRandom.NextDouble() * 0.8f; // [-0.4, +0.4] octaves
        AudioManager.Instance.SetInstancePitch(id, MusicComponent.RatioFromOctaves(octaves));
    }

    // Unity-style serialized prefab references ([SerializeField] GameObject equivalent):
    // assigned from Content/Scenes/game_scene.xml <Properties>, like dragging prefabs into the
    // inspector. The defaults keep the component runnable even without XML assignment.
    public string RegularTargetTemplate { get; set; } = "Prefabs/target_regular.xml";
    public string RadioactiveTargetTemplate { get; set; } = "Prefabs/target_radioactive.xml";
    public string BombTargetTemplate { get; set; } = "Prefabs/target_bomb.xml";

    // World size — design dimensions, not the window. These are declared explicitly in scene
    // XML <Properties> (see Content/Scenes/game_scene.xml) so there's no hidden fallback: the world can
    // be a different size than what the art shows (e.g. sprites authored for a larger stage).
    public int WorldWidth { get; set; } = 1280;
    public int WorldHeight { get; set; } = 720;

    // World center, derived from the declared size above.
    private Vector2 _worldCenter;

    // Grid state (allocated in Bootstrap once the config's grid dimensions are known)
    private bool[,] _occupiedCells;
    private readonly Dictionary<Vector2, (int Row, int Col)> _targetPositionToCell = new();

    // Round state
    private double _timer;
    private int _score;
    private float _timeMultiplier;
    private double _targetSpawnTimer;
    private bool _roundEnded;

    // Detonation phase: when a bomb is hit, we hold on the scene long enough for the fireball to
    // play out (and show it off) before transitioning to game over. Input is locked during this beat.
    private const double DetonationDuration = 1.0;
    private bool _detonating;
    private double _detonationTimer;

    // Radiation / mutation state
    private float _currentRadiation;
    private int _currentMutationLevel;

    // References resolved lazily on first Update
    private bool _bootstrapped;
    private LabelComponent _scoreUI;
    private LabelComponent _timerUI;
    private LabelComponent _multiplierUI;
    private LabelComponent _radiationUI;
    private LabelComponent _mutationUI;
    private CrosshairComponent _crosshair;
    private ScreenFxComponent _screenFx;

    public GameDirectorComponent()
    {
        _score = 0;
        _targetSpawnTimer = 0;
    }

    public override void Update(GameTime gameTime)
    {
        if (Owner == null || Owner.Destroyed)
            return;

        if (!_bootstrapped)
        {
            Bootstrap();
            if (!_bootstrapped)
                return; // references not ready yet (shouldn't happen)
        }

        // [DEBUG] Press F3 to toggle the entity debugger (bounding boxes + red position markers
        // around every active entity). Lets us see whether a hit/detonation effect ENTITY exists at
        // the impact point even when its sprite is invisible. The config flags default to false, so
        // enable bounds + position markers alongside DebugMode.
        if (Input.Keyboard.IsKeyPressedOnce(Microsoft.Xna.Framework.Input.Keys.F3))
        {
            EntitySystem.DebugMode = !EntitySystem.DebugMode;
            EntitySystem.DebugConfig.ShowEntityBounds = true;
            EntitySystem.DebugConfig.ShowEntityPosition = true;
        }

        if (_detonating)
        {
            UpdateDetonation(gameTime);
            return; // normal gameplay + spawning are frozen while the fireball plays out
        }

        ProcessGameplay(gameTime);
        UpdateTargetSpawning(gameTime);
    }

    /// <summary>
    /// Begins the post-bomb-hit "detonation" beat: input is locked and, after the fireball has had
    /// time to play out, the round ends for real. Called from the bomb's OnGameOver instead of
    /// EndRound directly so we don't cut the effect off mid-animation.
    /// </summary>
    private void StartDetonation()
    {
        if (_roundEnded || _detonating)
            return;

        _detonating = true;
        _detonationTimer = DetonationDuration;
        _crosshair?.Disable();

        // Bomb detonation boom, then spike the full-screen kill-flash over the fireball beat.
        PlaySfx(SfxBomb);
        _screenFx?.TriggerKillFlash();
    }

    /// <summary>Counts down the detonation beat and ends the round once it elapses.</summary>
    private void UpdateDetonation(GameTime gameTime)
    {
        _detonationTimer -= gameTime.ElapsedGameTime.TotalSeconds;
        if (_detonationTimer <= 0)
            EndRound(bombHit: true);
    }

    /// <summary>
    /// One-time wiring: register target templates, resolve label/crosshair references by id/tag,
    /// subscribe to shots, and fill the grid. Deferred to the first Update so every scene entity
    /// already exists (scene XML is fully loaded before any component Update runs).
    /// </summary>
    private void Bootstrap()
    {
        var es = EntitySystem;
        if (es == null)
            return;

        // Resolve balance configuration by tag (declared on the "GameConfig" entity in scene XML).
        // Wait until the loader has applied the XML properties (OnAttach) — snapshotting
        // RoundTime earlier latches the 60s default instead of the authored value.
        _config = es.GetEntitiesByTag("GameConfig")
            .Select(e => e.GetComponent<GameConfigComponent>())
            .FirstOrDefault(c => c != null);
        if (_config == null || !_config.PropertiesApplied)
            return;

        // Seed before the first spawn rolls so a configured RandomSeed reproduces
        // the whole grid (type + cell per target); -1 stays unseeded.
        if (_config.RandomSeed >= 0)
            GameRandom.Seed(_config.RandomSeed);

        // Allocate the grid and seed round state from the config values.
        _occupiedCells = new bool[_config.GridRows, _config.GridCols];
        _timer = _config.RoundTime;
        _timeMultiplier = _config.TimeMultiplierStart;

        // World center comes straight from the declared WorldWidth/WorldHeight (set in scene XML).
        _worldCenter = new Vector2(WorldWidth / 2f, WorldHeight / 2f);

        // Register the serialized target prefabs once (assets assigned in scene XML)
        es.RegisterPrefab("Regular", RegularTargetTemplate);
        es.RegisterPrefab("Radioactive", RadioactiveTargetTemplate);
        es.RegisterPrefab("Bomb", BombTargetTemplate);

        // Resolve HUD labels by id
        _scoreUI = es.FindById("score")?.GetComponent<LabelComponent>();
        _timerUI = es.FindById("timer")?.GetComponent<LabelComponent>();
        _multiplierUI = es.FindById("multiplier")?.GetComponent<LabelComponent>();
        _radiationUI = es.FindById("radiation")?.GetComponent<LabelComponent>();
        _mutationUI = es.FindById("mutation")?.GetComponent<LabelComponent>();

        // Screen-space post passes (radiation vignette + bomb kill-flash).
        _screenFx = es.FindById("screenFx")?.GetComponent<ScreenFxComponent>();

        // Resolve the crosshair by tag
        foreach (var entity in es.GetEntitiesByTag("Crosshair"))
        {
            _crosshair = entity.GetComponent<CrosshairComponent>();
            if (_crosshair != null)
            {
                _crosshair.OnShoot += HandleShot;
                break;
            }
        }

        // Fill the entire grid at round start
        PopulateGrid();

        _bootstrapped = true;
    }

    private void ProcessGameplay(GameTime gameTime)
    {
        float elapsedSeconds = (float)gameTime.ElapsedGameTime.TotalSeconds;

        // Timer + multiplier decay
        _timer -= elapsedSeconds;
        _timeMultiplier = MathHelper.Max(
            _timeMultiplier - (_config.TimeMultiplierDecay * elapsedSeconds),
            _config.TimeMultiplierMin
        );

        // Radiation decays passively, so staying "hot" (high arms / peak scoring) is an ongoing task:
        // you have to keep feeding it with radioactive targets. Without this, 100% was a dead ceiling.
        _currentRadiation = MathHelper.Clamp(
            _currentRadiation - (_config.RadiationDecayPerSecond * elapsedSeconds),
            0f, MAX_RADIATION
        );

        // UI updates
        if (_scoreUI != null)
            _scoreUI.Text = "Score: " + _score.ToString();
        if (_timerUI != null)
            _timerUI.Text = "Time: " + Math.Ceiling(_timer).ToString();
        if (_multiplierUI != null)
            _multiplierUI.Text = $"Multiplier: x{_timeMultiplier:F1}";

        // Radiation UI + mutation check
        if (_radiationUI != null)
            _radiationUI.Text = $"Radiation: {(int)(_currentRadiation / MAX_RADIATION * 100)}%";

        // Drive the radiation vignette from the current fraction (0..1).
        _screenFx?.SetRadiationIntensity(_currentRadiation / MAX_RADIATION);

        CheckForMutation();

        if (_timer <= 0)
        {
            _timer = 0;
            EndRound(bombHit: false);
        }
    }

    private void UpdateTargetSpawning(GameTime gameTime)
    {
        _targetSpawnTimer -= gameTime.ElapsedGameTime.TotalSeconds;
        if (_targetSpawnTimer <= 0)
        {
            SpawnRandomTarget();

            // Aggressive spawn rate, accelerating as the round progresses
            _targetSpawnTimer = (_config.TargetSpawnDelay / 2.0f) + (GameRandom.NextFloat() * _config.TargetSpawnRandomFactor);
            if (_timer < _config.SpawnAccelThreshold1) _targetSpawnTimer *= _config.SpawnAccelMultiplier1;
            if (_timer < _config.SpawnAccelThreshold2) _targetSpawnTimer *= _config.SpawnAccelMultiplier2;
            if (_timer < _config.SpawnAccelThreshold3) _targetSpawnTimer *= _config.SpawnAccelMultiplier3;
        }
    }

    // ---- Radiation / mutation -------------------------------------------------

    private void AddRadiation(float amount)
    {
        _currentRadiation = MathHelper.Clamp(_currentRadiation + amount, 0, MAX_RADIATION);
    }

    private void CheckForMutation()
    {
        float radiationPercentage = _currentRadiation / MAX_RADIATION;
        int newMutationLevel = 0;

        for (int i = 0; i < MUTATION_THRESHOLDS.Length; i++)
        {
            if (radiationPercentage >= MUTATION_THRESHOLDS[i])
                newMutationLevel = i + 1;
            else
                break;
        }

        if (newMutationLevel != _currentMutationLevel)
        {
            _currentMutationLevel = newMutationLevel;
            OnMutationChanged();
        }
    }

    private void OnMutationChanged()
    {
        // Grow the crosshair's mutated arms
        _crosshair?.SetMutationLevel(_currentMutationLevel);

        // Update the mutation HUD label
        if (_mutationUI != null)
            _mutationUI.Text = $"Arms: {_currentMutationLevel + 1}";

        // Celebrate with floating popups (purely presentational)
        if (_currentMutationLevel > 0)
        {
            Vector2 worldCenter = _worldCenter;
            Color messageColor = new Color(0, 255, 0);

            SpawnPopup(EntitySystem, new Vector2(worldCenter.X, 150), $"MUTATION LEVEL {_currentMutationLevel}!", 3f, messageColor, 1.5f, true);

            string detailMessage = $"You've grown {_currentMutationLevel} extra arm{(_currentMutationLevel > 1 ? "s" : "")}!";
            SpawnPopup(EntitySystem, new Vector2(worldCenter.X, 200), detailMessage, 4f, messageColor, 1.2f, true);
        }
    }

    /// <summary>
    /// Spawns a floating popup: instantiates the "Popup" prefab and applies per-popup values.
    /// Values not passed here fall back to the prefab defaults in Content/Prefabs/popup.xml.
    /// </summary>
    private static void SpawnPopup(EntitySystem es, Vector2 position, string text, float duration, Color color, float scale, bool radiationEffect)
    {
        if (es == null)
            return;

        var popup = es.Instantiate("Popup", position)?.GetComponent<FloatingPopUpComponent>();
        if (popup == null)
            return;

        popup.Text = text;
        popup.Duration = duration;
        popup.TextColor = color;
        popup.Scale = scale;
        popup.RadiationEffect = radiationEffect;
    }

    /// <summary>
    /// Ends the round: fires a "GAME OVER!" popup, hands this run's result to the game-over screen
    /// via GameOverSummaryComponent.LastResult (name-based loads can't carry parameters), and
    /// transitions to the data-driven game_over scene. Guarded so it runs at most once.
    /// </summary>
    private void EndRound(bool bombHit)
    {
        if (_roundEnded) return;
        _roundEnded = true;

        // Game-over stinger.
        PlaySfx(SfxGameOver);

        var es = EntitySystem;
        if (es != null)
        {
            Vector2 worldCenter = _worldCenter;
            SpawnPopup(es, new Vector2(worldCenter.X, worldCenter.Y - 50), "GAME OVER!", 5f, Color.Red, 2.0f, false);
        }

        GameOverSummaryComponent.LastResult = new GameOverSummaryComponent.GameOverResult(_score, _currentMutationLevel, bombHit);

        // The persistent music retunes itself to a very slow pitch once the game-over scene is active
        // (MusicComponent reads the current scene each frame) — nothing to do here.
        Game?.SceneManager.LoadScene("Scenes/game_over.xml");
    }

    // ---- Shot resolution ------------------------------------------------------

    private void HandleShot(object sender, CrosshairComponent.ShootEventArgs e)
    {
        var es = EntitySystem;
        if (es == null)
            return;

        // Gunshot SFX — every shot (player or mutated random) fires.
        PlaySfx(SfxGunshot);

        // Shot feedback popup (random shots pulse like radiation, player shots are white).
        SpawnPopup(es, e.Position, "×", 0.5f,
            e.IsRandomShot ? Color.LimeGreen : Color.White,
            e.IsRandomShot ? 1.5f : 1.0f,
            e.IsRandomShot);

        // Spatial query: a target is only hittable within TARGET_RADIUS of the shot.
        // A single shot resolves to ONE target — the closest one (so a bomb near the aim
        // point can't end the game when you're shooting a regular target beside it).
        bool targetHit = false;
        float maxHitRadius = _config.TargetRadius;

        var candidates = es.FindNearby(e.Position, maxHitRadius)
            .Where(entity => entity.GetComponent<TargetComponent>() != null)
            .OrderBy(entity => Vector2.DistanceSquared(entity.Position, e.Position))
            .ToList();

        if (candidates.Count > 0)
        {
            var target = candidates[0].GetComponent<TargetComponent>();
            target.HandleShot(e.Position);
            targetHit = target.IsDestroyed;
        }

        // If a player shot hit something, trigger a random mutated-arm shot
        if (targetHit && !e.IsRandomShot)
            _crosshair?.TriggerRandomShot();
    }

    // ---- Spawning / grid ------------------------------------------------------

    private Entity CreateTargetAt(EntitySystem es, Vector2 position)
    {
        float roll = GameRandom.NextFloat();
        string templateName;
        if (roll < _config.BombChance)
            templateName = "Bomb";
        else if (roll < _config.BombChance + _config.RadioactiveChance)
            templateName = "Radioactive";
        else
            templateName = "Regular";

        return es.Instantiate(templateName, position);
    }

    /// <summary>
    /// Quantizes the spawn row into exactly 3 PerspectiveTilt buckets so
    /// ShaderComponent.Signature stays stable for batching (Tilt 0f/6f/12f,
    /// DepthShade 0f/0.15f/0.3f). Only writes when the current value differs
    /// from the bucket, so the XML 0/0 defaults are untouched for row bucket 0.
    ///
    /// Safe to call here: EntitySystem.Instantiate returns after
    /// EntityPrefabLoader.Instantiate has created every XML component, applied
    /// its properties, and called AttachPendingComponents (which is also why
    /// WireTarget can already dereference TargetComponent unguarded), so the
    /// ShaderComponent is present with EffectAsset set. SetFloat itself is a
    /// pure dictionary store (no Effect access); values are pushed onto the
    /// effect at draw/apply time, so it is safe regardless of whether
    /// ShaderComponent.OnAttach has resolved the asset yet. Radioactive
    /// targets are excluded — they carry their own GlowRadioactive shader.
    /// </summary>
    private static void ApplyRowTilt(Entity targetEntity, int row, int gridRows)
    {
        if (gridRows <= 0 || row < 0)
            return;

        var shader = targetEntity.GetComponent<ShaderComponent>();
        if (shader == null || shader.EffectAsset != "Effects/PerspectiveTilt")
            return;

        int bucket = Math.Min(2, row * 3 / gridRows);
        float tilt = bucket switch { 1 => 6f, 2 => 12f, _ => 0f };
        float depthShade = bucket switch { 1 => 0.15f, 2 => 0.3f, _ => 0f };

        if (shader.Get<float>("Tilt") != tilt)
            shader.SetFloat("Tilt", tilt);
        if (shader.Get<float>("DepthShade") != depthShade)
            shader.SetFloat("DepthShade", depthShade);
    }

    private void WireTarget(Entity targetEntity, Vector2 position, int row, int col)
    {
        _targetPositionToCell[position] = (row, col);

        ApplyRowTilt(targetEntity, row, _config?.GridRows ?? 0);

        var target = targetEntity.GetComponent<TargetComponent>();

        target.OnScore += (s, args) =>
        {
            var t = s as TargetComponent;
            bool radioactive = t != null && t.Type == TargetComponent.TargetType.Radioactive;

            // Radioactive targets earn a bonus that scales with current radiation ("the hotter, the more
            // they pay"), so they stay valuable even at the mutation cap; regular/bomb use plain scoring.
            float baseScore = (float)(args.Score * _timeMultiplier);
            if (radioactive)
                baseScore *= 1f + _config.HotScoreMultiplierScale * (_currentRadiation / MAX_RADIATION);

            _score += (int)baseScore;

            // Kill SFX: a distinct Geiger beep for radioactive targets, a thock otherwise.
            PlaySfx(radioactive ? SfxRadioactive : SfxHit);
        };

        target.OnRadiationChange += (sender, args) => AddRadiation(args.RadiationAmount);

        // A bomb starts the detonation beat: the fireball plays out with input locked, then the
        // round ends (with the bomb flag set for the game-over cause). See StartDetonation.
        target.OnGameOver += (sender, args) => StartDetonation();

        // Free the grid cell when the target dies (no per-frame scan needed)
        target.OnDestroyed += (sender, deadPosition) =>
        {
            if (_targetPositionToCell.TryGetValue(deadPosition, out var cell))
            {
                _occupiedCells[cell.Row, cell.Col] = false;
                _targetPositionToCell.Remove(deadPosition);
            }
        };
    }

    /// <summary>
    /// The center rectangle targets may spawn in, inset from the screen edges by the
    /// configured spawn-area margins so targets never appear over the side posts,
    /// barrels, HUD band, or bottom counter. The grid is laid out inside this rect.
    /// </summary>
    private Rectangle GetSpawnArea()
    {
        return new Rectangle(
            (int)_config.SpawnAreaLeft,
            (int)_config.SpawnAreaTop,
            (int)(WorldWidth - _config.SpawnAreaLeft - _config.SpawnAreaRight),
            (int)(WorldHeight - _config.SpawnAreaTop - _config.SpawnAreaBottom));
    }

    private (Vector2 Position, int Row, int Col)? GetAvailableGridCell()
    {
        if (!HasAvailableCell())
            return null;

        Rectangle area = GetSpawnArea();
        float cellWidth = area.Width / (float)_config.GridCols;
        float cellHeight = area.Height / (float)_config.GridRows;

        for (int attempts = 0; attempts < 100; attempts++)
        {
            int row = GameRandom.Next(_config.GridRows);
            int col = GameRandom.Next(_config.GridCols);
            if (!_occupiedCells[row, col])
                return OccupyCell(row, col, area, cellWidth, cellHeight);
        }

        for (int row = 0; row < _config.GridRows; row++)
        {
            for (int col = 0; col < _config.GridCols; col++)
            {
                if (!_occupiedCells[row, col])
                    return OccupyCell(row, col, area, cellWidth, cellHeight);
            }
        }

        return null;
    }

    private bool HasAvailableCell()
    {
        for (int row = 0; row < _config.GridRows; row++)
        {
            for (int col = 0; col < _config.GridCols; col++)
            {
                if (!_occupiedCells[row, col])
                    return true;
            }
        }
        return false;
    }

    private (Vector2 Position, int Row, int Col) OccupyCell(int row, int col, Rectangle area, float cellWidth, float cellHeight)
    {
        _occupiedCells[row, col] = true;
        Vector2 position = new Vector2(
            area.X + col * cellWidth + (cellWidth / 2),
            area.Y + row * cellHeight + (cellHeight / 2)
        );
        return (position, row, col);
    }

    private void SpawnRandomTarget()
    {
        var cellInfo = GetAvailableGridCell();
        if (cellInfo == null)
            return;

        var (position, row, col) = cellInfo.Value;
        Entity newTarget = CreateTargetAt(EntitySystem, position);
        WireTarget(newTarget, position, row, col);
    }

    private void PopulateGrid()
    {
        Rectangle area = GetSpawnArea();
        float cellWidth = area.Width / (float)_config.GridCols;
        float cellHeight = area.Height / (float)_config.GridRows;

        for (int row = 0; row < _config.GridRows; row++)
        {
            for (int col = 0; col < _config.GridCols; col++)
            {
                Vector2 position = new Vector2(
                    area.X + col * cellWidth + (cellWidth / 2),
                    area.Y + row * cellHeight + (cellHeight / 2)
                );

                _occupiedCells[row, col] = true;
                Entity newTarget = CreateTargetAt(EntitySystem, position);
                WireTarget(newTarget, position, row, col);
            }
        }
    }
}
