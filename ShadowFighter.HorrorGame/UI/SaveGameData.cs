using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace ShadowFighter.HorrorGame.UI;

public sealed class SaveGameData
{
    public string CurrentRoomId    { get; set; } = "room_001";
    public string RoomDisplayName  { get; set; } = "Security Office";
    public float  PlayerHealth     { get; set; } = 100f;
    public float  PlayerX          { get; set; }
    public float  PlayerY          { get; set; }
    public float  PlayerZ          { get; set; }
    public DateTime SaveTime       { get; set; } = DateTime.Now;

    public List<string> HeldKeyIds    { get; set; } = [];
    public string       CurrentWeaponId { get; set; } = "fists";

    public string DisplayLabel =>
        $"{RoomDisplayName}  |  HP: {(int)PlayerHealth}  |  {SaveTime:MMM dd, HH:mm}";

    private static string GetSlotPath(int slot) => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ShadowFighter", "saves", $"save{slot}.json");

    public static SaveGameData? Load(int slot)
    {
        try
        {
            var path = GetSlotPath(slot);
            if (File.Exists(path))
                return JsonSerializer.Deserialize<SaveGameData>(
                    File.ReadAllText(path),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch { }
        return null;
    }

    public void Save(int slot)
    {
        try
        {
            var path = GetSlotPath(slot);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(this,
                new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    public static void Delete(int slot)
    {
        try
        {
            var path = GetSlotPath(slot);
            if (File.Exists(path)) File.Delete(path);
        }
        catch { }
    }
}
