using System.Collections.Generic;

namespace ShadowFighter.HorrorGame.Gameplay;

public static class WeaponRegistry
{
    public static readonly WeaponDefinition Fists = new()
    {
        Id            = "fists",
        DisplayName   = "Fists",
        Damage        = 34f,
        Range         = 2.15f,
        SwingDuration = 0.34f,
        HalfAngleDeg  = 50f,
        StaggerMult   = 1f,
    };

    public static readonly WeaponDefinition BaseballBat = new()
    {
        Id            = "baseball_bat",
        DisplayName   = "Baseball Bat",
        Damage        = 55f,
        Range         = 2.60f,
        SwingDuration = 0.42f,
        HalfAngleDeg  = 40f,
        StaggerMult   = 1.6f,
    };

    public static readonly WeaponDefinition Crowbar = new()
    {
        Id            = "crowbar",
        DisplayName   = "Crowbar",
        Damage        = 70f,
        Range         = 2.40f,
        SwingDuration = 0.46f,
        HalfAngleDeg  = 38f,
        StaggerMult   = 1.8f,
    };

    public static readonly WeaponDefinition FireAxe = new()
    {
        Id            = "fire_axe",
        DisplayName   = "Fire Axe",
        Damage        = 95f,
        Range         = 2.70f,
        SwingDuration = 0.54f,
        HalfAngleDeg  = 35f,
        StaggerMult   = 2.2f,
    };

    private static readonly Dictionary<string, WeaponDefinition> All = new(System.StringComparer.OrdinalIgnoreCase)
    {
        [Fists.Id]      = Fists,
        [BaseballBat.Id]= BaseballBat,
        [Crowbar.Id]    = Crowbar,
        [FireAxe.Id]    = FireAxe,
    };

    public static WeaponDefinition Get(string id)
        => All.TryGetValue(id, out var w) ? w : Fists;
}
