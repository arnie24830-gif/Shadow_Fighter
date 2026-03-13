using Microsoft.Xna.Framework;
using ShadowFighter.HorrorGame.Rooms;

namespace ShadowFighter.HorrorGame.Gameplay;

public sealed class ZombieManager
{
    private readonly List<ZombieEnemy> _zombies = [];

    // Per-room zombie lists — preserves HP / death state between room transitions.
    private readonly Dictionary<string, List<ZombieEnemy>> _roomCache  = new();
    // Counts zombies that were fully killed (despawned) per room so we don't
    // exceed the room's zombie budget when the player re-enters.
    private readonly Dictionary<string, int> _roomKilledCount = new();

    private const float ZombieBodyRadius = 0.42f;

    // Static obstacles (table footprints) for the current room.
    private readonly List<(Vector3 Center, float HalfX, float HalfZ)> _obstacles = [];

    public void SetTableObstacles(List<(Vector3 Center, float HalfX, float HalfZ)> obstacles)
    {
        _obstacles.Clear();
        _obstacles.AddRange(obstacles);
    }

    // Spread-out spawn offsets so multiple zombies don't stack on top of each other.
    private static readonly Vector3[] SpawnOffsets =
    [
        new(-2.5f, 0f, -3.5f),
        new( 2.5f, 0f, -3.8f),
        new(-0.5f, 0f, -5.2f),
        new( 3.8f, 0f, -5.0f),
        new(-3.8f, 0f, -5.8f),
    ];

    public IReadOnlyList<ZombieEnemy> Zombies => _zombies;

    /// <summary>Active boss for the current room; null in non-boss rooms.</summary>
    public BossZombie? Boss { get; private set; }

    public bool BossIsAlive => Boss is not null && Boss.IsAlive;

    /// <summary>Clears all cached room state — call when starting a new game.</summary>
    public void ResetAllRooms()
    {
        _roomCache.Clear();
        _roomKilledCount.Clear();
        _zombies.Clear();
        Boss = null;
    }

    public void LoadForRoom(RoomDefinition room)
    {
        _zombies.Clear();
        Boss = null;

        if (room.IsBossRoom)
        {
            var boss = new BossZombie();
            boss.SpawnBoss(room.PlayerSpawnPoint + new Vector3(0f, 0f, -5f));
            Boss = boss;
            _zombies.Add(boss);
            return;
        }

        if (!_roomCache.TryGetValue(room.Id, out var cached))
        {
            cached = new List<ZombieEnemy>();
            _roomCache[room.Id] = cached;
        }

        // Tally and remove any zombies that fully despawned since last visit.
        _roomKilledCount.TryGetValue(room.Id, out var killed);
        killed += cached.Count(z => z.ShouldDespawn);
        _roomKilledCount[room.Id] = killed;
        cached.RemoveAll(z => z.ShouldDespawn);

        // Restore zombies that were alive (or still dying) when we left this room.
        _zombies.AddRange(cached);

        // Only spawn new zombies up to the room's budget minus already-killed ones.
        var variants  = room.ZombieVariants;
        var toSpawn = room.ZombieCount - cached.Count - killed;
        // Mix room identity into the body-type seed so zombies in different rooms
        // that share the same spawn offset still get visually different body types.
        var roomSeed = room.Id.GetHashCode();
        for (var i = 0; i < toSpawn; i++)
        {
            var variantId = variants.Count > 0 ? variants[i % variants.Count] : "shambler";
            var def = ZombieDefinition.Get(variantId);
            var zombie = new ZombieEnemy();
            var offset = SpawnOffsets[i % SpawnOffsets.Length];
            zombie.Spawn(room.PlayerSpawnPoint + offset, def, bodySeed: roomSeed ^ (i * 397));
            _zombies.Add(zombie);
            cached.Add(zombie);
        }
    }

    public void Update(GameTime gameTime, Vector3 playerPosition)
    {
        foreach (var zombie in _zombies)
        {
            zombie.Update(gameTime, playerPosition);
            ResolveZombieObstacles(zombie);

            if (zombie.JustScreamed)
            {
                AlertNearbyZombies(zombie.Position, zombie.ScreamerAlertRadius);
            }
        }

        // After all zombies move, push apart any pair that has closed within minimum spacing so
        // two zombies never perfectly overlap and look like one.
        ResolveZombieSeparation();

        // Boss phase check — on enrage, spawn one extra Shambler as an add.
        if (Boss is not null && Boss.IsAlive)
        {
            var enraged = Boss.TickBossPhase();
            if (enraged)
            {
                var add = new ZombieEnemy();
                add.Spawn(Boss.Position + new Vector3(3f, 0f, 2f), ZombieDefinition.Shambler);
                _zombies.Add(add);
            }
        }

        _zombies.RemoveAll(z => z.ShouldDespawn);
    }

    private void AlertNearbyZombies(Vector3 origin, float radius)
    {
        foreach (var other in _zombies)
        {
            if (other.Variant == ZombieVariant.Screamer || !other.IsAlive)
                continue;

            if (Vector3.Distance(other.Position, origin) <= radius)
                other.SetAlerted(8f);
        }
    }

    public int TryApplyPunchCone(Vector3 attackerPosition, Vector3 attackerForward, float range, float halfAngleCos, float damage, bool isFistAttack = false)
    {
        var hitCount = 0;
        var forward = attackerForward;
        if (forward != Vector3.Zero)
        {
            forward.Normalize();
        }

        foreach (var zombie in _zombies)
        {
            if (!zombie.IsAlive)
            {
                continue;
            }

            var zombieCenter = zombie.Position + new Vector3(0f, 1.1f, 0f);
            var toZombie = zombieCenter - attackerPosition;
            var distance = toZombie.Length();
            if (distance > range || distance <= 0.0001f)
            {
                continue;
            }

            toZombie /= distance;
            var alignment = Vector3.Dot(forward, toZombie);
            if (alignment < halfAngleCos)
            {
                continue;
            }

            zombie.TakePunchHit(attackerPosition, damage, isFistAttack);
            hitCount++;
        }

        return hitCount;
    }

    public (float damage, Vector3 knockback) ConsumeIncomingDamage(Vector3 playerPosition)
    {
        var totalDamage    = 0f;
        var totalKnockback = Vector3.Zero;

        foreach (var zombie in _zombies)
        {
            if (zombie.TryAttack(playerPosition, out var damage, out var knockback))
            {
                totalDamage    += damage;
                totalKnockback += knockback;
            }
        }

        return (totalDamage, totalKnockback);
    }

    /// <summary>Push live zombie pairs apart so they never stack on the same XZ position.</summary>
    private void ResolveZombieSeparation()
    {
        const float MinSeparation = 1.10f;   // metres — wider than two body radii
        for (var i = 0; i < _zombies.Count - 1; i++)
        {
            for (var j = i + 1; j < _zombies.Count; j++)
            {
                var a = _zombies[i];
                var b = _zombies[j];
                if (!a.IsAlive || !b.IsAlive) continue;

                var diff = a.Position - b.Position;
                diff.Y = 0f;
                var distSq = diff.LengthSquared();
                if (distSq >= MinSeparation * MinSeparation || distSq < 0.0001f) continue;

                var dist = MathF.Sqrt(distSq);
                var push = diff * ((MinSeparation - dist) / (2f * dist));
                a.ForcePosition(a.Position + push);
                b.ForcePosition(b.Position - push);
            }
        }
    }

    private void ResolveZombieObstacles(ZombieEnemy zombie)
    {
        if (!zombie.IsAlive || _obstacles.Count == 0) return;
        var pos = zombie.Position;
        foreach (var (center, halfX, halfZ) in _obstacles)
        {
            var dx = pos.X - center.X;
            var dz = pos.Z - center.Z;
            var penX = (halfX + ZombieBodyRadius) - MathF.Abs(dx);
            var penZ = (halfZ + ZombieBodyRadius) - MathF.Abs(dz);
            if (penX <= 0f || penZ <= 0f) continue;  // not overlapping
            // Push out along axis of minimum penetration; extra margin prevents re-entry jitter
            const float Margin = 0.04f;
            if (penX < penZ)
                pos.X += dx < 0f ? -(penX + Margin) : (penX + Margin);
            else
                pos.Z += dz < 0f ? -(penZ + Margin) : (penZ + Margin);
        }
        zombie.ForcePosition(pos);
    }

    public Vector3 ResolvePlayerCollision(Vector3 playerPosition, float playerRadius)    {
        var adjusted = playerPosition;

        foreach (var zombie in _zombies)
        {
            if (!zombie.IsAlive)
            {
                continue;
            }

            var toPlayer = adjusted - zombie.Position;
            toPlayer.Y = 0f;
            var distance = toPlayer.Length();
            var minDistance = ZombieBodyRadius + playerRadius;

            if (distance <= 0.0001f)
            {
                adjusted += new Vector3(minDistance, 0f, 0f);
                continue;
            }

            if (distance >= minDistance)
            {
                continue;
            }

            toPlayer /= distance;
            adjusted = zombie.Position + toPlayer * minDistance;
            adjusted.Y = playerPosition.Y;
        }

        return adjusted;
    }
}
