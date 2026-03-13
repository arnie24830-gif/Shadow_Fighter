using Microsoft.Xna.Framework;

namespace ShadowFighter.HorrorGame.Gameplay;

/// <summary>
/// The Level 1 Security Guard boss.
/// Phase 1: standard behaviour with boss stats.
/// Phase 2 (enrage at 50% HP): 1.6× speed, 1.5× damage, tighter cooldown.
///          Also signals ZombieManager to spawn one extra Shambler.
/// </summary>
public sealed class BossZombie : ZombieEnemy
{
    /// <summary>1 = normal, 2 = enraged (≤50% HP).</summary>
    public int  Phase         { get; private set; } = 1;
    public bool IsEnraged     => Phase == 2;

    /// <summary>HP at time of spawn; used by the HUD bar and enrage check.</summary>
    public float MaxHp        { get; private set; }

    /// <summary>True once Phase 2 has been triggered; lets ZombieManager know to spawn an add.</summary>
    public bool PhaseJustChanged { get; private set; }

    private float _phase1Speed;
    private float _phase1Damage;

    public void SpawnBoss(Vector3 position)
    {
        var def = ZombieDefinition.Get(ZombieVariant.Boss);
        Spawn(position, def);
        MaxHp             = HitPoints;
        Phase             = 1;
        PhaseJustChanged  = false;
        _phase1Speed      = def.Speed;
        _phase1Damage     = def.AttackDamage;
    }

    /// <summary>
    /// Call once per Update after <see cref="ZombieEnemy.Update"/>.
    /// Returns true on the single frame when enrage is triggered.
    /// </summary>
    public bool TickBossPhase()
    {
        PhaseJustChanged = false;

        if (!IsAlive || Phase == 2)
            return false;

        if (HitPoints > MaxHp * 0.5f)
            return false;

        // Transition to Phase 2
        Phase            = 2;
        PhaseJustChanged = true;
        SetCombatStats(
            speed:   _phase1Speed  * 1.6f,
            damage:  _phase1Damage * 1.5f,
            cooldown: 0.95f);
        return true;
    }
}
