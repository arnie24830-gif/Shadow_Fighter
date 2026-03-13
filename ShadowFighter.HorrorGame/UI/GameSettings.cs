using Microsoft.Xna.Framework.Input;
using System;
using System.IO;
using System.Text.Json;

namespace ShadowFighter.HorrorGame.UI;

public sealed class GameSettings
{
    // -- Audio --
    public float MasterVolume { get; set; } = 0.8f;
    public float MusicVolume  { get; set; } = 0.7f;
    public float SfxVolume    { get; set; } = 0.9f;

    // -- Video --
    public int  ResolutionWidth  { get; set; } = 1600;
    public int  ResolutionHeight { get; set; } = 900;
    public bool Fullscreen       { get; set; } = false;
    public bool VSync            { get; set; } = true;

    // -- Graphics --
    public float LightFlickerIntensity { get; set; } = 1.0f;
    public float ZombieWetness         { get; set; } = 0.42f;

    // -- Mouse --
    public float MouseSensitivity { get; set; } = 0.0032f;
    public bool  InvertMouseY     { get; set; } = false;

    // -- Controls (stored as XNA Keys int values) --
    public int KeyForward  { get; set; } = (int)Keys.W;
    public int KeyBack     { get; set; } = (int)Keys.S;
    public int KeyLeft     { get; set; } = (int)Keys.A;
    public int KeyRight    { get; set; } = (int)Keys.D;
    public int KeyInteract { get; set; } = (int)Keys.E;
    public int KeyRun      { get; set; } = (int)Keys.LeftShift;

    public static readonly (int W, int H)[] SupportedResolutions =
    [
        (1280, 720),
        (1600, 900),
        (1920, 1080),
        (2560, 1440),
    ];

    private static string SavePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ShadowFighter", "settings.json");

    public static GameSettings Load()
    {
        try
        {
            var path = SavePath;
            if (File.Exists(path))
            {
                var loaded = JsonSerializer.Deserialize<GameSettings>(
                    File.ReadAllText(path),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                return loaded ?? new GameSettings();
            }
        }
        catch { }
        return new GameSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SavePath)!);
            File.WriteAllText(SavePath, JsonSerializer.Serialize(this,
                new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}
