namespace ShadowFighter.HorrorGame.Gameplay;

public sealed class WeaponDefinition
{
    public required string Id              { get; init; }
    public required string DisplayName     { get; init; }
    public float           Damage          { get; init; }
    public float           Range           { get; init; }
    public float           SwingDuration   { get; init; }
    public float           HalfAngleDeg    { get; init; }
    public float           StaggerMult     { get; init; } = 1f;
}
