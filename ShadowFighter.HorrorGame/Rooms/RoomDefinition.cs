using Microsoft.Xna.Framework;
using System.Collections.Generic;

namespace ShadowFighter.HorrorGame.Rooms;

public sealed class RoomDefinition
{
    public required string Id { get; init; }

    public required string DisplayName { get; init; }

    public required Vector3 PlayerSpawnPoint { get; init; }

    public required Color ClearColor { get; init; }

    public required List<string> ConnectedRoomIds { get; init; }

    public int ZombieCount { get; init; }

    /// <summary>Ordered list of variant ids used when spawning new zombies.</summary>
    public List<string> ZombieVariants { get; init; } = [];

    /// <summary>When true the room is a boss room: locks entry, shows boss HP bar.</summary>
    public bool IsBossRoom { get; init; }

    public required RoomBounds Bounds { get; init; }

    public RoomDoor? Door { get; init; }

    public RoomDoor? BackDoor { get; init; }

    public RoomTransition? Transition { get; init; }

    public List<WorldItemData> Items { get; init; } = [];
}

public sealed class RoomBounds
{
    public required Vector3 Center { get; init; }

    public required Vector3 Size { get; init; }
}

public sealed class RoomDoor
{
    public required Vector3 Position { get; init; }

    public required Vector3 Size { get; init; }

    public required string TargetRoomId { get; init; }

    public float InteractDistance { get; init; } = 2f;

    /// <summary>When true the door starts locked and must be unlocked with E before it can be opened.</summary>
    public bool IsLocked { get; init; }

    /// <summary>Item id in <see cref="PlayerInventory"/> required to unlock. Null means no key needed.</summary>
    public string? RequiredKeyId { get; init; }

    /// <summary>Human-readable key name shown in the locked-door prompt.</summary>
    public string? KeyDisplayName { get; init; }
}

public sealed class RoomTransition
{
    public required Vector3 Min { get; init; }

    public required Vector3 Max { get; init; }

    public required string TargetRoomId { get; init; }
}

public sealed class WorldItemData
{
    public required string   ItemId       { get; init; }
    public required string   Type         { get; init; }  // "Key" | "Weapon" | "HealthShard"
    public string            DisplayName  { get; init; } = "";
    public required float[]  Position     { get; init; }  // [x, y, z]
    public float             PickupRadius { get; init; } = 1.2f;
}
