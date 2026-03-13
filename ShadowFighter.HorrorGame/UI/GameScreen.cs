namespace ShadowFighter.HorrorGame.UI;

public enum GameScreen
{
    MainMenu,
    Playing,
    Paused,
    SettingsRoot,
    AudioSettings,
    VideoSettings,
    GraphicsSettings,
    ControlsSettings,
    MouseSettings,
    LoadGameMenu,
    SaveGameMenu,
    ConfirmNewGame,
    LevelComplete,
}

public enum MenuAction
{
    None,
    StartNewGame,
    LoadGame,
    SaveGame,
    ExitGame,
    ExitToMainMenu,
    ResumeGame,
    ApplySettings,
}
