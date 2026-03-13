using Microsoft.Xna.Framework;

namespace ShadowFighter.HorrorGame.Gameplay;

public sealed class WorldItem
{
    public required string   ItemId       { get; init; }
    public required string   DisplayName  { get; init; }
    public required ItemType Type         { get; init; }
    public required Vector3  Position     { get; init; }
    public float             PickupRadius { get; init; } = 1.2f;
    public bool              IsPickedUp   { get; set; }
}
