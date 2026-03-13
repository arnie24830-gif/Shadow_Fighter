namespace ShadowFighter.HorrorGame.Gameplay;

/// <summary>Per-variant stats loaded once at startup.</summary>
public sealed class ZombieDefinition
{
    public ZombieVariant Variant            { get; init; }
    public float MaxHp                      { get; init; }
    public float Speed                      { get; init; }
    public float AttackDamage               { get; init; }
    public float AttackRange                { get; init; }
    public float AttackCooldown             { get; init; }
    public float ScaleFactor                { get; init; }
    /// <summary>Multiplier applied to incoming damage when hit with fists (Armoured = 0.25).</summary>
    public float FistDamageMultiplier       { get; init; }
    /// <summary>Player push strength per attack (Brute = 4.5, others = 0).</summary>
    public float KnockbackStrength          { get; init; }
    /// <summary>Radius within which a Screamer triggers an alert; 0 for all other variants.</summary>
    public float ScreamerAlertRadius        { get; init; }

    public static readonly ZombieDefinition Shambler = new()
    {
        Variant              = ZombieVariant.Shambler,
        MaxHp                = 100f,
        Speed                = 1.00f,
        AttackDamage         = 12f,
        AttackRange          = 1.2f,
        AttackCooldown       = 1.1f,
        ScaleFactor          = 1.00f,
        FistDamageMultiplier = 1.00f,
        KnockbackStrength    = 0f,
        ScreamerAlertRadius  = 0f,
    };

    public static readonly ZombieDefinition Runner = new()
    {
        Variant              = ZombieVariant.Runner,
        MaxHp                = 60f,
        Speed                = 2.20f,
        AttackDamage         = 8f,
        AttackRange          = 1.1f,
        AttackCooldown       = 0.9f,
        ScaleFactor          = 0.90f,
        FistDamageMultiplier = 1.00f,
        KnockbackStrength    = 0f,
        ScreamerAlertRadius  = 0f,
    };

    public static readonly ZombieDefinition Brute = new()
    {
        Variant              = ZombieVariant.Brute,
        MaxHp                = 250f,
        Speed                = 0.70f,
        AttackDamage         = 22f,
        AttackRange          = 1.4f,
        AttackCooldown       = 1.8f,
        ScaleFactor          = 1.35f,
        FistDamageMultiplier = 1.00f,
        KnockbackStrength    = 4.5f,
        ScreamerAlertRadius  = 0f,
    };

    public static readonly ZombieDefinition Armoured = new()
    {
        Variant              = ZombieVariant.Armoured,
        MaxHp                = 180f,
        Speed                = 0.90f,
        AttackDamage         = 14f,
        AttackRange          = 1.2f,
        AttackCooldown       = 1.3f,
        ScaleFactor          = 1.05f,
        FistDamageMultiplier = 0.25f,
        KnockbackStrength    = 0f,
        ScreamerAlertRadius  = 0f,
    };

    public static readonly ZombieDefinition Screamer = new()
    {
        Variant              = ZombieVariant.Screamer,
        MaxHp                = 40f,
        Speed                = 0.50f,
        AttackDamage         = 0f,
        AttackRange          = 0f,
        AttackCooldown       = 0f,
        ScaleFactor          = 0.95f,
        FistDamageMultiplier = 1.00f,
        KnockbackStrength    = 0f,
        ScreamerAlertRadius  = 7.0f,
    };

    public static readonly ZombieDefinition Boss = new()
    {
        Variant              = ZombieVariant.Boss,
        MaxHp                = 500f,
        Speed                = 0.65f,
        AttackDamage         = 25f,
        AttackRange          = 1.6f,
        AttackCooldown       = 1.8f,
        ScaleFactor          = 1.60f,
        FistDamageMultiplier = 1.00f,
        KnockbackStrength    = 5.0f,
        ScreamerAlertRadius  = 0f,
    };

    public static ZombieDefinition Get(ZombieVariant variant) => variant switch
    {
        ZombieVariant.Runner   => Runner,
        ZombieVariant.Brute    => Brute,
        ZombieVariant.Armoured => Armoured,
        ZombieVariant.Screamer => Screamer,
        ZombieVariant.Boss     => Boss,
        _                      => Shambler,
    };

    public static ZombieDefinition Get(string id) => id.ToLowerInvariant() switch
    {
        "runner"   => Runner,
        "brute"    => Brute,
        "armoured" => Armoured,
        "screamer" => Screamer,
        "boss"     => Boss,
        _          => Shambler,
    };
}
