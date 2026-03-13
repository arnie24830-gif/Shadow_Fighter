using System.Collections.Generic;

namespace ShadowFighter.HorrorGame.Gameplay;

public sealed class PlayerInventory
{
    public List<string>      HeldKeyIds    { get; } = [];
    public WeaponDefinition  CurrentWeapon { get; private set; } = WeaponRegistry.Fists;

    public bool HasKey(string keyId)
        => HeldKeyIds.Contains(keyId, System.StringComparer.OrdinalIgnoreCase);

    public void AddKey(string keyId)
    {
        if (!HasKey(keyId))
        {
            HeldKeyIds.Add(keyId);
        }
    }

    public void SetWeapon(WeaponDefinition weapon)
        => CurrentWeapon = weapon;

    public void Reset()
    {
        HeldKeyIds.Clear();
        CurrentWeapon = WeaponRegistry.Fists;
    }
}
