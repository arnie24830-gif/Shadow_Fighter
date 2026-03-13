using Microsoft.Xna.Framework;

namespace ShadowFighter.HorrorGame.Gameplay;

public class ZombieEnemy
{
    public Vector3 Position { get; private set; }

    public ZombieAnimState CurrentAnimState => _animState.CurrentState;

    public string CurrentAnimClip => _animState.CurrentClip;

    public float AnimStateTime => _animState.StateTime;

    public float MoveSpeed { get; set; } = 1.00f;

    public float HitPoints { get; private set; } = 100f;

    public bool IsAlive => HitPoints > 0f;

    public bool ShouldDespawn => !IsAlive && _deathDespawnTimer <= 0f;

    public ZombieVariant Variant { get; private set; }

    /// <summary>Body-shape archetype — drives silhouette proportions in the renderer.</summary>
    public ZombieBodyType BodyType { get; private set; }

    /// <summary>Uniform scale factor for rendering; driven by <see cref="ZombieDefinition"/>.</summary>
    public float ScaleFactor { get; private set; } = 1f;

    /// <summary>Alert radius for Screamers; 0 for all other variants.</summary>
    public float ScreamerAlertRadius { get; private set; }

    /// <summary>True for exactly one Update frame when a Screamer first detects the player.</summary>
    public bool JustScreamed { get; private set; }

    public bool IsStaggered => _staggerTimer > 0f;

    private float _attackCooldownTimer;
    private float _staggerTimer;
    private Vector3 _staggerVelocity;
    private float _deathDespawnTimer;
    private readonly ZombieAnimationStateMachine _animState = new();

    // Per-instance stats applied from ZombieDefinition on Spawn
    private float _baseSpeed            = 1.00f;
    private float _alertSpeedMult       = 1f;
    private float _alertTimer           = 0f;
    private float _attackRange          = 1.2f;
    private float _attackDamage         = 12f;
    private float _attackCooldownMax    = 1.1f;
    private float _fistDamageMultiplier = 1f;
    private float _knockbackStrength    = 0f;
    private bool  _hasScreamed          = false;

    public void Spawn(Vector3 spawnPoint, ZombieDefinition? def = null, int bodySeed = 0)
    {
        def ??= ZombieDefinition.Shambler;

        Variant               = def.Variant;
        ScaleFactor           = def.ScaleFactor;
        ScreamerAlertRadius   = def.ScreamerAlertRadius;
        _baseSpeed            = def.Speed;
        MoveSpeed             = def.Speed;
        _attackRange          = def.AttackRange;
        _attackDamage         = def.AttackDamage;
        _attackCooldownMax    = def.AttackCooldown;
        _fistDamageMultiplier = def.FistDamageMultiplier;
        _knockbackStrength    = def.KnockbackStrength;

        Position             = spawnPoint;
        HitPoints            = def.MaxHp;

        // Deterministic body-type from spawn position + per-room seed so zombies in different
        // rooms look distinct even when spawned at the same relative offset.
        var posHash = Math.Abs((int)(spawnPoint.X * 73856093f) ^ (int)(spawnPoint.Z * 19349663f) ^ (bodySeed * 2654435761));
        BodyType = (ZombieBodyType)(posHash % 5);
        _attackCooldownTimer = 0f;
        _staggerTimer        = 0f;
        _staggerVelocity     = Vector3.Zero;
        _deathDespawnTimer   = 0f;
        _alertSpeedMult      = 1f;
        _alertTimer          = 0f;
        _hasScreamed         = false;
        JustScreamed         = false;
        _animState.TransitionTo(ZombieAnimState.Idle, force: true);
    }

    /// <summary>Called by ZombieManager when a nearby Screamer alerts this zombie.</summary>
    public void SetAlerted(float duration = 8f)
    {
        _alertTimer     = duration;
        _alertSpeedMult = 1.8f;
    }

    /// <summary>Used by ZombieManager to push the zombie clear of static obstacles.</summary>
    internal void ForcePosition(Vector3 pos) => Position = pos;

    public void Update(GameTime gameTime, Vector3 playerPosition)
    {
        var elapsed = (float)gameTime.ElapsedGameTime.TotalSeconds;
        _animState.Tick(elapsed);

        JustScreamed = false;

        if (!IsAlive)
        {
            _deathDespawnTimer = MathF.Max(0f, _deathDespawnTimer - elapsed);
            return;
        }

        _attackCooldownTimer = MathF.Max(0f, _attackCooldownTimer - elapsed);

        if (_alertTimer > 0f)
        {
            _alertTimer = MathF.Max(0f, _alertTimer - elapsed);
            if (_alertTimer <= 0f)
                _alertSpeedMult = 1f;
        }

        if (_staggerTimer > 0f)
        {
            _staggerTimer = MathF.Max(0f, _staggerTimer - elapsed);
            Position += _staggerVelocity * elapsed;
            _staggerVelocity *= 0.86f;
            _animState.TransitionTo(ZombieAnimState.Hit, lockDuration: 0.14f);
            return;
        }

        var direction = playerPosition - Position;
        if (direction == Vector3.Zero)
        {
            _animState.TransitionTo(ZombieAnimState.Idle);
            return;
        }

        var distance = direction.Length();

        // Screamer: signal once when player enters alert radius; never attacks.
        if (Variant == ZombieVariant.Screamer)
        {
            if (!_hasScreamed && ScreamerAlertRadius > 0f && distance <= ScreamerAlertRadius)
            {
                JustScreamed = true;
                _hasScreamed = true;
            }

            if (distance <= _attackRange + 0.5f)
            {
                _animState.TransitionTo(ZombieAnimState.Idle);
                return;
            }
        }
        else if (distance <= _attackRange)
        {
            _animState.TransitionTo(ZombieAnimState.Idle);
            return;
        }

        direction.Normalize();
        Position += direction * (_baseSpeed * _alertSpeedMult) * elapsed;
        _animState.TransitionTo(ZombieAnimState.Walk);
    }

    public bool TryAttack(Vector3 playerPosition, out float damage, out Vector3 knockback)
    {
        damage    = 0f;
        knockback = Vector3.Zero;

        if (!IsAlive || IsStaggered || _attackCooldownTimer > 0f || Variant == ZombieVariant.Screamer)
            return false;

        var distance = Vector3.Distance(Position, playerPosition);
        if (distance > _attackRange)
            return false;

        _attackCooldownTimer = _attackCooldownMax;
        damage = _attackDamage;

        if (_knockbackStrength > 0f)
        {
            var pushDir = playerPosition - Position;
            pushDir.Y = 0f;
            if (pushDir != Vector3.Zero) pushDir.Normalize();
            knockback = pushDir * _knockbackStrength;
        }

        _animState.TransitionTo(ZombieAnimState.Attack, lockDuration: 0.25f);
        return true;
    }

    public void TakePunchHit(Vector3 attackerPosition, float damage, bool isFistAttack = false)
    {
        if (!IsAlive)
            return;

        if (isFistAttack)
            damage *= _fistDamageMultiplier;

        HitPoints = MathF.Max(0f, HitPoints - damage);



        if (!IsAlive)
        {
            _deathDespawnTimer = 2.2f;
            _staggerTimer = 0f;
            _staggerVelocity = Vector3.Zero;
            _animState.TransitionTo(ZombieAnimState.Death, lockDuration: 2.2f, force: true);
            return;
        }

        var pushDir = Position - attackerPosition;
        pushDir.Y = 0f;
        if (pushDir != Vector3.Zero)
        {
            pushDir.Normalize();
        }
        else
        {
            pushDir = Vector3.Forward;
        }

        _staggerTimer = 0.30f;
        _staggerVelocity = pushDir * 3.6f;
        _animState.TransitionTo(ZombieAnimState.Hit, lockDuration: 0.18f, force: true);
    }

    /// <summary>Applies new combat stats mid-game (e.g. boss enrage).</summary>
    protected void SetCombatStats(float speed, float damage, float cooldown)
    {
        _baseSpeed         = speed;
        MoveSpeed          = speed;
        _attackDamage      = damage;
        _attackCooldownMax = cooldown;
    }
}
