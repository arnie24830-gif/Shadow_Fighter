using Microsoft.Xna.Framework;
using ShadowFighter.HorrorGame.Rooms;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShadowFighter.HorrorGame.Gameplay;

public sealed class ItemManager
{
    private readonly List<WorldItem> _items;

    public IReadOnlyList<WorldItem> Items => _items;

    public ItemManager(RoomDefinition room)
    {
        _items = room.Items
            .Select(data => new WorldItem
            {
                ItemId      = data.ItemId,
                DisplayName = data.DisplayName,
                Type        = Enum.Parse<ItemType>(data.Type, ignoreCase: true),
                Position    = new Vector3(data.Position[0], data.Position[1], data.Position[2]),
                PickupRadius = data.PickupRadius,
            })
            .ToList();
    }

    /// <summary>Picks up any item within range, updating the inventory.</summary>
    public string? TryPickup(Vector3 playerPos, PlayerInventory inventory)
    {
        foreach (var item in _items)
        {
            if (item.IsPickedUp) continue;
            if (Vector3.Distance(playerPos, item.Position) > item.PickupRadius) continue;

            item.IsPickedUp = true;

            if (item.Type == ItemType.Key)
            {
                inventory.AddKey(item.ItemId);
            }
            else if (item.Type == ItemType.Weapon)
            {
                inventory.SetWeapon(WeaponRegistry.Get(item.ItemId));
            }

            return item.DisplayName;
        }

        return null;
    }

    /// <summary>Dynamically adds a loot drop item (e.g. boss death drops).</summary>
    public void SpawnDrop(string itemId, string displayName, ItemType type, Vector3 position)
    {
        _items.Add(new WorldItem
        {
            ItemId      = itemId,
            DisplayName = displayName,
            Type        = type,
            Position    = position,
            PickupRadius = 1.4f,
        });
    }

    /// <summary>Returns the nearest un-picked item within <paramref name="maxDist"/>, or null.</summary>
    public WorldItem? GetNearestPickup(Vector3 playerPos, float maxDist)
        => _items
            .Where(i => !i.IsPickedUp && Vector3.Distance(playerPos, i.Position) <= maxDist)
            .OrderBy(i => Vector3.Distance(playerPos, i.Position))
            .FirstOrDefault();
}
