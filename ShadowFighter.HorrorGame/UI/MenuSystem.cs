using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace ShadowFighter.HorrorGame.UI;

/// <summary>
/// Manages all menu screens: main menu, pause, settings sub-menus, save/load slots.
/// GameHost calls Update() and Draw() each frame when the game is not in the Playing state
/// (or when paused as an overlay).  After Update() runs, check PendingAction and ActionSlot
/// then clear them by calling Update() again the next frame.
/// </summary>
public sealed class MenuSystem
{
    // ── Palette ─────────────────────────────────────────────────────────────
    private static readonly Color BgDark       = new(4,   4,   8);
    private static readonly Color TitleRed      = new(200,  28,  28);
    private static readonly Color SubtitleColor = new(140,  80,  80);
    private static readonly Color ItemBg        = new(22,  18,  32);
    private static readonly Color ItemBgSel     = new(60,  24,  24);
    private static readonly Color ItemText      = new(195, 185, 178);
    private static readonly Color ItemTextSel   = new(255, 200,  70);
    private static readonly Color ValueColor    = new(120, 195, 120);
    private static readonly Color HintColor     = new(75,  65,  65);
    private static readonly Color SliderFill    = new(185,  55,  55);
    private static readonly Color SliderTrack   = new(38,  32,  42);
    private static readonly Color RebindFg      = new(255, 140,   0);
    private static readonly Color ConfirmYes    = new(50,  155,  50);
    private static readonly Color ConfirmNo     = new(155,  50,  50);
    private static readonly Color BorderColor   = new(100,  24,  24);

    // ── State ───────────────────────────────────────────────────────────────
    private GameScreen _screen = GameScreen.MainMenu;
    private GameScreen _settingsReturnScreen  = GameScreen.MainMenu;
    private GameScreen _saveLoadReturnScreen  = GameScreen.MainMenu;
    private int        _selected;
    private KeyboardState _prevKb;
    private MouseState    _prevMouse;

    // ── Viewport size (set each Update call) ─────────────────────────────────
    private int _sw, _sh;

    // ── Item hitbox registry (rebuilt every draw, consumed by mouse update) ──
    private readonly List<(Rectangle Rect, int Index)> _hitBoxes = new();
    private bool _mouseClickThisFrame;

    // ── Key-rebind sub-state ─────────────────────────────────────────────────
    private bool _waitingForRebind;
    private int  _rebindIndex;

    // ── Save-slot cache ──────────────────────────────────────────────────────
    private SaveGameData?[]? _slots;

    // ── Output ───────────────────────────────────────────────────────────────
    public MenuAction PendingAction { get; private set; }
    public int        ActionSlot    { get; private set; }

    // ── Injected resources (set by GameHost after LoadContent) ───────────────
    public SpriteFont? FontLarge { get; set; }
    public SpriteFont? FontSmall { get; set; }
    private Texture2D? _pixel;

    // ── Dependencies ─────────────────────────────────────────────────────────
    private readonly GameSettings _settings;

    public GameScreen CurrentScreen => _screen;

    public MenuSystem(GameSettings settings) => _settings = settings;

    public void SetPixelTexture(Texture2D pixel) => _pixel = pixel;

    // ── Navigation helpers ───────────────────────────────────────────────────
    public void GoToMainMenu()  { _screen = GameScreen.MainMenu; _selected = 0; PendingAction = MenuAction.None; }
    public void GoToPauseMenu() { _screen = GameScreen.Paused;   _selected = 0; PendingAction = MenuAction.None; }

    // ── Public invalidation so host can refresh slot list after a save ────────
    public void InvalidateSaveSlots() => _slots = null;

    // ============================================================
    //  UPDATE
    // ============================================================

    public void Update(KeyboardState kb, MouseState mouse, int sw, int sh, float dt)
    {
        _sw = sw;
        _sh = sh;
        PendingAction = MenuAction.None;

        if (_waitingForRebind)
        {
            HandleRebindKey(kb);
            _prevKb    = kb;
            _prevMouse = mouse;
            return;
        }

        // ── Mouse hover: update _selected when cursor moves over a registered item ──
        bool clicked = mouse.LeftButton == ButtonState.Pressed &&
                       _prevMouse.LeftButton != ButtonState.Pressed;
        _mouseClickThisFrame = clicked;

        var mp = new Point(mouse.X, mouse.Y);
        foreach (var (rect, idx) in _hitBoxes)
        {
            if (rect.Contains(mp))
            {
                _selected = idx;
                break;
            }
        }

        switch (_screen)
        {
            case GameScreen.MainMenu:         UpdateMainMenu(kb);          break;
            case GameScreen.Paused:           UpdatePauseMenu(kb);         break;
            case GameScreen.SettingsRoot:     UpdateSettingsRoot(kb);      break;
            case GameScreen.AudioSettings:    UpdateAudio(kb);             break;
            case GameScreen.VideoSettings:    UpdateVideo(kb);             break;
            case GameScreen.GraphicsSettings: UpdateGraphics(kb);          break;
            case GameScreen.ControlsSettings: UpdateControls(kb);          break;
            case GameScreen.MouseSettings:    UpdateMouse(kb);             break;
            case GameScreen.LoadGameMenu:     UpdateLoadMenu(kb);          break;
            case GameScreen.SaveGameMenu:     UpdateSaveMenu(kb);          break;
            case GameScreen.ConfirmNewGame:   UpdateConfirmNewGame(kb);    break;
        }

        _prevKb    = kb;
        _prevMouse = mouse;
    }

    // ── Per-screen Update helpers ────────────────────────────────────────────

    private void UpdateMainMenu(KeyboardState kb)
    {
        _selected = Nav(_selected, 4, kb);
        if (Enter(kb))
        {
            switch (_selected)
            {
                case 0: PendingAction = MenuAction.StartNewGame;                break;
                case 1: OpenLoad(GameScreen.MainMenu);                          break;
                case 2: OpenSettings(GameScreen.MainMenu);                      break;
                case 3: PendingAction = MenuAction.ExitGame;                    break;
            }
        }
    }

    private void UpdatePauseMenu(KeyboardState kb)
    {
        if (Pressed(kb, Keys.Escape)) { PendingAction = MenuAction.ResumeGame; return; }
        _selected = Nav(_selected, 6, kb);
        if (Enter(kb))
        {
            switch (_selected)
            {
                case 0: PendingAction = MenuAction.ResumeGame;                  break;
                case 1: OpenSave(GameScreen.Paused);                            break;
                case 2: OpenLoad(GameScreen.Paused);                            break;
                case 3: OpenSettings(GameScreen.Paused);                        break;
                case 4: _screen = GameScreen.ConfirmNewGame; _selected = 1;    break;
                case 5: PendingAction = MenuAction.ExitToMainMenu;              break;
            }
        }
    }

    private void UpdateSettingsRoot(KeyboardState kb)
    {
        if (Pressed(kb, Keys.Escape)) { BackFromSettings(); return; }
        _selected = Nav(_selected, 6, kb);
        if (Enter(kb))
        {
            switch (_selected)
            {
                case 0: NavTo(GameScreen.AudioSettings);    break;
                case 1: NavTo(GameScreen.VideoSettings);    break;
                case 2: NavTo(GameScreen.GraphicsSettings); break;
                case 3: NavTo(GameScreen.ControlsSettings); break;
                case 4: NavTo(GameScreen.MouseSettings);    break;
                case 5: BackFromSettings();                 break;
            }
        }
    }

    private void UpdateAudio(KeyboardState kb)
    {
        if (Pressed(kb, Keys.Escape)) { BackToRoot(); return; }
        _selected = Nav(_selected, 4, kb);
        const float step = 0.05f;
        bool changed = false;
        switch (_selected)
        {
            case 0:
                if (Pressed(kb, Keys.Left))  { _settings.MasterVolume = Math.Clamp(_settings.MasterVolume - step, 0f, 1f); changed = true; }
                if (Pressed(kb, Keys.Right)) { _settings.MasterVolume = Math.Clamp(_settings.MasterVolume + step, 0f, 1f); changed = true; }
                break;
            case 1:
                if (Pressed(kb, Keys.Left))  { _settings.MusicVolume = Math.Clamp(_settings.MusicVolume - step, 0f, 1f); changed = true; }
                if (Pressed(kb, Keys.Right)) { _settings.MusicVolume = Math.Clamp(_settings.MusicVolume + step, 0f, 1f); changed = true; }
                break;
            case 2:
                if (Pressed(kb, Keys.Left))  { _settings.SfxVolume = Math.Clamp(_settings.SfxVolume - step, 0f, 1f); changed = true; }
                if (Pressed(kb, Keys.Right)) { _settings.SfxVolume = Math.Clamp(_settings.SfxVolume + step, 0f, 1f); changed = true; }
                break;
            case 3: if (Enter(kb)) BackToRoot(); break;
        }
        if (changed) PendingAction = MenuAction.ApplySettings;
    }

    private void UpdateVideo(KeyboardState kb)
    {
        if (Pressed(kb, Keys.Escape)) { BackToRoot(); return; }
        _selected = Nav(_selected, 4, kb);
        bool changed = false;
        switch (_selected)
        {
            case 0:
                if (Pressed(kb, Keys.Left) || Pressed(kb, Keys.Right))
                {
                    var idx = Array.FindIndex(GameSettings.SupportedResolutions,
                        r => r.W == _settings.ResolutionWidth && r.H == _settings.ResolutionHeight);
                    if (idx < 0) idx = 1;
                    var len = GameSettings.SupportedResolutions.Length;
                    idx = (idx + (Pressed(kb, Keys.Right) ? 1 : len - 1)) % len;
                    _settings.ResolutionWidth  = GameSettings.SupportedResolutions[idx].W;
                    _settings.ResolutionHeight = GameSettings.SupportedResolutions[idx].H;
                    changed = true;
                }
                break;
            case 1:
                if (Enter(kb) || Pressed(kb, Keys.Left) || Pressed(kb, Keys.Right))
                    { _settings.Fullscreen = !_settings.Fullscreen; changed = true; }
                break;
            case 2:
                if (Enter(kb) || Pressed(kb, Keys.Left) || Pressed(kb, Keys.Right))
                    { _settings.VSync = !_settings.VSync; changed = true; }
                break;
            case 3: if (Enter(kb)) BackToRoot(); break;
        }
        if (changed) PendingAction = MenuAction.ApplySettings;
    }

    private void UpdateGraphics(KeyboardState kb)
    {
        if (Pressed(kb, Keys.Escape)) { BackToRoot(); return; }
        _selected = Nav(_selected, 3, kb);
        const float step = 0.05f;
        bool changed = false;
        switch (_selected)
        {
            case 0:
                if (Pressed(kb, Keys.Left))  { _settings.LightFlickerIntensity = Math.Clamp(_settings.LightFlickerIntensity - step, 0f, 1f); changed = true; }
                if (Pressed(kb, Keys.Right)) { _settings.LightFlickerIntensity = Math.Clamp(_settings.LightFlickerIntensity + step, 0f, 1f); changed = true; }
                break;
            case 1:
                if (Pressed(kb, Keys.Left))  { _settings.ZombieWetness = Math.Clamp(_settings.ZombieWetness - step, 0f, 1f); changed = true; }
                if (Pressed(kb, Keys.Right)) { _settings.ZombieWetness = Math.Clamp(_settings.ZombieWetness + step, 0f, 1f); changed = true; }
                break;
            case 2: if (Enter(kb)) BackToRoot(); break;
        }
        if (changed) PendingAction = MenuAction.ApplySettings;
    }

    private void UpdateControls(KeyboardState kb)
    {
        if (Pressed(kb, Keys.Escape)) { BackToRoot(); return; }
        _selected = Nav(_selected, 8, kb);
        if (Enter(kb))
        {
            switch (_selected)
            {
                case 0: case 1: case 2: case 3: case 4: case 5:
                    _waitingForRebind = true;
                    _rebindIndex = _selected;
                    break;
                case 6:
                    _settings.KeyForward  = (int)Keys.W;
                    _settings.KeyBack     = (int)Keys.S;
                    _settings.KeyLeft     = (int)Keys.A;
                    _settings.KeyRight    = (int)Keys.D;
                    _settings.KeyInteract = (int)Keys.E;
                    _settings.KeyRun      = (int)Keys.LeftShift;
                    PendingAction = MenuAction.ApplySettings;
                    break;
                case 7: BackToRoot(); break;
            }
        }
    }

    private void UpdateMouse(KeyboardState kb)
    {
        if (Pressed(kb, Keys.Escape)) { BackToRoot(); return; }
        _selected = Nav(_selected, 3, kb);
        bool changed = false;
        switch (_selected)
        {
            case 0:
                const float sensStep = 0.0004f;
                if (Pressed(kb, Keys.Left))
                    { _settings.MouseSensitivity = Math.Max(0.0004f, _settings.MouseSensitivity - sensStep); changed = true; }
                if (Pressed(kb, Keys.Right))
                    { _settings.MouseSensitivity = Math.Min(0.0080f, _settings.MouseSensitivity + sensStep); changed = true; }
                break;
            case 1:
                if (Enter(kb) || Pressed(kb, Keys.Left) || Pressed(kb, Keys.Right))
                    { _settings.InvertMouseY = !_settings.InvertMouseY; changed = true; }
                break;
            case 2: if (Enter(kb)) BackToRoot(); break;
        }
        if (changed) PendingAction = MenuAction.ApplySettings;
    }

    private void UpdateLoadMenu(KeyboardState kb)
    {
        if (Pressed(kb, Keys.Escape)) { BackFromSaveLoad(); return; }
        EnsureSlots();
        _selected = Nav(_selected, 4, kb);
        if (Enter(kb))
        {
            if (_selected == 3) { BackFromSaveLoad(); return; }
            if (_slots![_selected] is not null)
            {
                PendingAction = MenuAction.LoadGame;
                ActionSlot    = _selected;
            }
        }
    }

    private void UpdateSaveMenu(KeyboardState kb)
    {
        if (Pressed(kb, Keys.Escape)) { BackFromSaveLoad(); return; }
        EnsureSlots();
        _selected = Nav(_selected, 4, kb);
        if (Enter(kb))
        {
            if (_selected == 3) { BackFromSaveLoad(); return; }
            PendingAction = MenuAction.SaveGame;
            ActionSlot    = _selected;
            _slots        = null;
        }
        if (_selected < 3 && Pressed(kb, Keys.Delete) && _slots?[_selected] is not null)
        {
            SaveGameData.Delete(_selected);
            _slots = null;
        }
    }

    private void UpdateConfirmNewGame(KeyboardState kb)
    {
        if (Pressed(kb, Keys.Escape)) { _screen = GameScreen.Paused; _selected = 0; return; }
        _selected = Nav(_selected, 2, kb);
        if (Enter(kb))
        {
            if (_selected == 0) PendingAction = MenuAction.StartNewGame;
            else { _screen = GameScreen.Paused; _selected = 0; }
        }
    }

    private void HandleRebindKey(KeyboardState kb)
    {
        var keys = kb.GetPressedKeys();
        if (keys.Length == 0) return;
        var key = keys[0];

        if (key == Keys.Escape)
        {
            _waitingForRebind = false;
            return;
        }

        switch (_rebindIndex)
        {
            case 0: _settings.KeyForward  = (int)key; break;
            case 1: _settings.KeyBack     = (int)key; break;
            case 2: _settings.KeyLeft     = (int)key; break;
            case 3: _settings.KeyRight    = (int)key; break;
            case 4: _settings.KeyInteract = (int)key; break;
            case 5: _settings.KeyRun      = (int)key; break;
        }
        PendingAction = MenuAction.ApplySettings;
        _waitingForRebind = false;
    }

    // ============================================================
    //  DRAW
    // ============================================================

    public void Draw(SpriteBatch sb, Texture2D pixel, int sw, int sh, bool isOverlay = false)
    {
        _pixel = pixel;
        _hitBoxes.Clear();

        if (!isOverlay)
        {
            FillRect(sb, 0, 0, sw, sh, BgDark);
            // Subtle center vignette
            FillRect(sb, sw / 4, 0, sw / 2, sh, new Color(0, 0, 0, 18));
        }
        else
        {
            FillRect(sb, 0, 0, sw, sh, new Color(0, 0, 0, 185));
        }

        switch (_screen)
        {
            case GameScreen.MainMenu:         DrawMainMenu(sb, sw, sh);         break;
            case GameScreen.Paused:           DrawPauseMenu(sb, sw, sh);        break;
            case GameScreen.SettingsRoot:     DrawSettingsRoot(sb, sw, sh);     break;
            case GameScreen.AudioSettings:    DrawAudio(sb, sw, sh);            break;
            case GameScreen.VideoSettings:    DrawVideo(sb, sw, sh);            break;
            case GameScreen.GraphicsSettings: DrawGraphics(sb, sw, sh);         break;
            case GameScreen.ControlsSettings: DrawControls(sb, sw, sh);         break;
            case GameScreen.MouseSettings:    DrawMouse(sb, sw, sh);            break;
            case GameScreen.LoadGameMenu:     DrawLoadMenu(sb, sw, sh);         break;
            case GameScreen.SaveGameMenu:     DrawSaveMenu(sb, sw, sh);         break;
            case GameScreen.ConfirmNewGame:   DrawConfirmNewGame(sb, sw, sh);   break;
        }

        DrawHintBar(sb, sw, sh);
    }

    // ── Per-screen Draw ──────────────────────────────────────────────────────

    private void DrawMainMenu(SpriteBatch sb, int sw, int sh)
    {
        int topY = sh / 6;
        DrawTitle(sb, "SHADOW FIGHTER", "A Horror Experience", sw, topY);
        DrawItemList(sb, new[] { "  NEW GAME", "  LOAD GAME", "  SETTINGS", "  EXIT" },
            _selected, sw, topY + 130);
    }

    private void DrawPauseMenu(SpriteBatch sb, int sw, int sh)
    {
        int topY = sh / 7;
        DrawTitle(sb, "PAUSED", "", sw, topY);
        DrawItemList(sb, new[]
        {
            "  RESUME GAME",
            "  SAVE GAME",
            "  LOAD GAME",
            "  SETTINGS",
            "  NEW GAME",
            "  EXIT TO MAIN MENU",
        }, _selected, sw, topY + 110);
    }

    private void DrawSettingsRoot(SpriteBatch sb, int sw, int sh)
    {
        DrawTitle(sb, "SETTINGS", "", sw, sh / 8);
        DrawItemList(sb, new[]
        {
            "  AUDIO SETTINGS",
            "  VIDEO SETTINGS",
            "  GRAPHICS SETTINGS",
            "  CONTROLS",
            "  MOUSE SETTINGS",
            "  BACK",
        }, _selected, sw, sh / 8 + 100);
    }

    private void DrawAudio(SpriteBatch sb, int sw, int sh)
    {
        int topY = sh / 8;
        DrawTitle(sb, "AUDIO SETTINGS", "", sw, topY);
        int sY = topY + 95;
        DrawRow(sb, "Master Volume", Pct(_settings.MasterVolume), 0, sw, sY, _settings.MasterVolume);
        DrawRow(sb, "Music Volume",  Pct(_settings.MusicVolume),  1, sw, sY, _settings.MusicVolume);
        DrawRow(sb, "SFX Volume",    Pct(_settings.SfxVolume),    2, sw, sY, _settings.SfxVolume);
        DrawRow(sb, "BACK", "",                                   3, sw, sY);
    }

    private void DrawVideo(SpriteBatch sb, int sw, int sh)
    {
        int topY = sh / 8;
        DrawTitle(sb, "VIDEO SETTINGS", "", sw, topY);
        int sY = topY + 95;
        DrawRow(sb, "Resolution",   $"{_settings.ResolutionWidth} x {_settings.ResolutionHeight}", 0, sw, sY);
        DrawRow(sb, "Fullscreen",   _settings.Fullscreen ? "ON" : "OFF",                           1, sw, sY);
        DrawRow(sb, "VSync",        _settings.VSync      ? "ON" : "OFF",                           2, sw, sY);
        DrawRow(sb, "BACK", "",                                                                     3, sw, sY);
    }

    private void DrawGraphics(SpriteBatch sb, int sw, int sh)
    {
        int topY = sh / 8;
        DrawTitle(sb, "GRAPHICS SETTINGS", "", sw, topY);
        int sY = topY + 95;
        DrawRow(sb, "Light Flicker",  Pct(_settings.LightFlickerIntensity), 0, sw, sY, _settings.LightFlickerIntensity);
        DrawRow(sb, "Zombie Wetness", Pct(_settings.ZombieWetness),          1, sw, sY, _settings.ZombieWetness);
        DrawRow(sb, "BACK", "",                                              2, sw, sY);
    }

    private void DrawControls(SpriteBatch sb, int sw, int sh)
    {
        DrawTitle(sb, "CONTROLS", "", sw, sh / 8);
        int sY = sh / 8 + 95;
        string[] labels = { "Move Forward", "Move Back", "Move Left", "Move Right", "Interact", "Run" };
        int[] keys = {
            _settings.KeyForward, _settings.KeyBack, _settings.KeyLeft,
            _settings.KeyRight,   _settings.KeyInteract, _settings.KeyRun
        };
        for (var i = 0; i < 6; i++)
        {
            bool rebinding = _waitingForRebind && i == _rebindIndex;
            var valText = rebinding ? "< PRESS ANY KEY >" : KeyLabel(keys[i]);
            var valColor = rebinding ? RebindFg : ValueColor;
            DrawRowColor(sb, labels[i], valText, valColor, i, sw, sY);
        }
        DrawRow(sb, "RESET TO DEFAULTS", "", 6, sw, sY);
        DrawRow(sb, "BACK",              "", 7, sw, sY);
    }

    private void DrawMouse(SpriteBatch sb, int sw, int sh)
    {
        DrawTitle(sb, "MOUSE SETTINGS", "", sw, sh / 8);
        int sY = sh / 8 + 95;
        float normSens = (_settings.MouseSensitivity - 0.0004f) / (0.0080f - 0.0004f);
        DrawRow(sb, "Sensitivity",   Pct(normSens),                       0, sw, sY, normSens);
        DrawRow(sb, "Invert Mouse Y", _settings.InvertMouseY ? "ON" : "OFF", 1, sw, sY);
        DrawRow(sb, "BACK", "",                                            2, sw, sY);
    }

    private void DrawLoadMenu(SpriteBatch sb, int sw, int sh)
    {
        DrawTitle(sb, "LOAD GAME", "", sw, sh / 8);
        EnsureSlots();
        DrawSlotList(sb, sw, sh, isLoad: true);
    }

    private void DrawSaveMenu(SpriteBatch sb, int sw, int sh)
    {
        DrawTitle(sb, "SAVE GAME", "", sw, sh / 8);
        EnsureSlots();
        DrawSlotList(sb, sw, sh, isLoad: false);
    }

    private void DrawSlotList(SpriteBatch sb, int sw, int sh, bool isLoad)
    {
        int panW = (int)(sw * 0.54f);
        int panX = (sw - panW) / 2;
        int sY   = sh / 8 + 110;
        int slH  = 72;
        int gap  = 14;

        for (var i = 0; i < 3; i++)
        {
            int y = sY + i * (slH + gap);
            bool sel = _selected == i;
            FillRect(sb, panX, y, panW, slH, sel ? ItemBgSel : ItemBg);
            if (sel) DrawBorder(sb, panX, y, panW, slH, ItemTextSel, 2);
            _hitBoxes.Add((new Rectangle(panX, y, panW, slH), i));

            var slotLabel = $"SLOT {i + 1}";
            var info      = _slots?[i] is { } s ? s.DisplayLabel : "[EMPTY]";
            Text(sb, FontSmall, slotLabel, panX + 18, y + 10, sel ? ItemTextSel : ItemText, 0.82f);
            Text(sb, FontSmall, info,      panX + 18, y + 38, sel ? new Color(210, 185, 110) : new Color(120, 110, 100), 0.68f);

            if (!isLoad && _slots?[i] is not null)
                Text(sb, FontSmall, "Del = erase", panX + panW - 150, y + 38, HintColor, 0.60f);
        }

        // Back button
        int backY = sY + 3 * (slH + gap) + 10;
        bool bSel = _selected == 3;
        FillRect(sb, panX, backY, panW, 50, bSel ? ItemBgSel : ItemBg);
        if (bSel) DrawBorder(sb, panX, backY, panW, 50, ItemTextSel, 2);
        _hitBoxes.Add((new Rectangle(panX, backY, panW, 50), 3));
        TextCentered(sb, FontSmall, "BACK", sw / 2, backY + 13, bSel ? ItemTextSel : ItemText, 0.85f);
    }

    private void DrawConfirmNewGame(SpriteBatch sb, int sw, int sh)
    {
        DrawTitle(sb, "START NEW GAME?", "All unsaved progress will be lost.", sw, sh / 3);

        int halfW = 200;
        int gap   = 20;
        int y     = sh / 2 + 10;
        int h     = 56;
        int yesX  = sw / 2 - halfW - gap / 2;
        int noX   = sw / 2 + gap / 2;

        // YES button
        FillRect(sb, yesX, y, halfW, h, _selected == 0 ? ConfirmYes : new Color(28, 72, 28));
        if (_selected == 0) DrawBorder(sb, yesX, y, halfW, h, ConfirmYes, 2);
        _hitBoxes.Add((new Rectangle(yesX, y, halfW, h), 0));
        TextCentered(sb, FontSmall, "YES, NEW GAME", yesX + halfW / 2, y + 14,
            _selected == 0 ? Color.White : new Color(110, 185, 110), 0.78f);

        // NO button
        FillRect(sb, noX, y, halfW, h, _selected == 1 ? ConfirmNo : new Color(72, 28, 28));
        if (_selected == 1) DrawBorder(sb, noX, y, halfW, h, ConfirmNo, 2);
        _hitBoxes.Add((new Rectangle(noX, y, halfW, h), 1));
        TextCentered(sb, FontSmall, "CANCEL", noX + halfW / 2, y + 18,
            _selected == 1 ? Color.White : new Color(185, 110, 110), 0.78f);
    }

    private void DrawHintBar(SpriteBatch sb, int sw, int sh)
    {
        FillRect(sb, 0, sh - 32, sw, 32, new Color(8, 6, 12));
        var hint = _screen switch
        {
            GameScreen.ControlsSettings when _waitingForRebind
                                              => "Press any key to rebind  |  ESC to cancel",
            GameScreen.ControlsSettings       => "Enter: Rebind  |  Up/Down: Navigate  |  ESC: Back",
            GameScreen.AudioSettings
            or GameScreen.GraphicsSettings
            or GameScreen.MouseSettings       => "Left/Right: Adjust value  |  Up/Down: Navigate  |  ESC: Back",
            GameScreen.VideoSettings          => "Left/Right: Cycle  |  Enter: Toggle  |  Up/Down: Navigate  |  ESC: Back",
            GameScreen.LoadGameMenu           => "Enter: Load  |  Up/Down: Navigate  |  ESC: Back",
            GameScreen.SaveGameMenu           => "Enter: Save  |  Delete: Erase Slot  |  Up/Down: Navigate  |  ESC: Back",
            GameScreen.ConfirmNewGame         => "Left/Right: Select  |  Enter: Confirm  |  ESC: Cancel",
            GameScreen.MainMenu               => "Up/Down: Navigate  |  Enter: Select  |  ESC: Exit",
            _                                 => "Up/Down: Navigate  |  Enter: Select  |  ESC: Back",
        };
        TextCentered(sb, FontSmall, hint, sw / 2, sh - 23, HintColor, 0.68f);
    }

    // ── Layout helpers ────────────────────────────────────────────────────────

    /// Draws a large title text with a decorative rule and optional subtitle.
    private void DrawTitle(SpriteBatch sb, string title, string subtitle, int sw, int topY)
    {
        TextCentered(sb, FontLarge ?? FontSmall, title, sw / 2, topY, TitleRed, 1.0f);
        if (!string.IsNullOrEmpty(subtitle))
            TextCentered(sb, FontSmall, subtitle, sw / 2, topY + 50, SubtitleColor, 0.78f);

        // Decorative horizontal rule
        if (_pixel is not null)
            FillRect(sb, sw / 8, topY + 78, sw * 3 / 4, 1, BorderColor);
    }

    /// Draws a vertical list of button-style items (used for main/pause menus).
    private void DrawItemList(SpriteBatch sb, string[] items, int selected, int sw, int startY)
    {
        int itemW = MathHelper.Clamp((int)(sw * 0.30f), 280, 560);
        int itemH = 58;
        int gap   = 10;
        int itemX = (sw - itemW) / 2;

        for (var i = 0; i < items.Length; i++)
        {
            int y    = startY + i * (itemH + gap);
            bool sel = i == selected;
            FillRect(sb, itemX, y, itemW, itemH, sel ? ItemBgSel : ItemBg);
            if (sel) DrawBorder(sb, itemX, y, itemW, itemH, ItemTextSel, 2);
            Text(sb, FontSmall, items[i], itemX + 22, y + 16, sel ? ItemTextSel : ItemText, 0.88f);
            _hitBoxes.Add((new Rectangle(itemX, y, itemW, itemH), i));
        }
    }

    /// Draws a settings row (label left | value right) with an optional embedded slider.
    private void DrawRow(SpriteBatch sb, string label, string value, int idx, int sw, int startY, float? slider = null)
        => DrawRowColor(sb, label, value, ValueColor, idx, sw, startY, slider);

    private void DrawRowColor(SpriteBatch sb, string label, string value, Color valCol, int idx, int sw, int startY, float? slider = null)
    {
        int rowW = MathHelper.Clamp((int)(sw * 0.58f), 400, 900);
        int rowX = (sw - rowW) / 2;
        int rowH = 56;
        int gap  = 10;
        int y    = startY + idx * (rowH + gap);
        bool sel = idx == _selected;
        int cx   = rowX + rowW / 2;

        FillRect(sb, rowX, y, rowW, rowH, sel ? ItemBgSel : ItemBg);
        if (sel) DrawBorder(sb, rowX, y, rowW, rowH, ItemTextSel, 2);
        _hitBoxes.Add((new Rectangle(rowX, y, rowW, rowH), idx));

        Text(sb, FontSmall, label, rowX + 18, y + 14, sel ? ItemTextSel : ItemText, 0.80f);

        if (!string.IsNullOrEmpty(value))
        {
            var vc = sel ? valCol : new Color(valCol.R / 2, valCol.G / 2, valCol.B / 2);
            Text(sb, FontSmall, value, cx + 18, y + 14, vc, 0.80f);
        }

        // Slider bar in bottom quarter of row
        if (slider.HasValue && _pixel is not null)
        {
            int sW = rowW / 2 - 24;
            int sH = 5;
            int sX = cx + 18;
            int sY = y + rowH - 10;
            FillRect(sb, sX, sY, sW, sH, SliderTrack);
            FillRect(sb, sX, sY, (int)(sW * Math.Clamp(slider.Value, 0f, 1f)), sH, SliderFill);
        }
    }

    // ── Primitive helpers ─────────────────────────────────────────────────────

    private void FillRect(SpriteBatch sb, int x, int y, int w, int h, Color c)
    {
        if (_pixel is null || w <= 0 || h <= 0) return;
        sb.Draw(_pixel, new Rectangle(x, y, w, h), c);
    }

    private void DrawBorder(SpriteBatch sb, int x, int y, int w, int h, Color c, int t)
    {
        if (_pixel is null) return;
        sb.Draw(_pixel, new Rectangle(x,         y,         w,  t), c);
        sb.Draw(_pixel, new Rectangle(x,         y + h - t, w,  t), c);
        sb.Draw(_pixel, new Rectangle(x,         y,         t,  h), c);
        sb.Draw(_pixel, new Rectangle(x + w - t, y,         t,  h), c);
    }

    private void Text(SpriteBatch sb, SpriteFont? font, string text, float x, float y, Color c, float scale = 1f)
    {
        if (font is null || string.IsNullOrEmpty(text)) return;
        sb.DrawString(font, text, new Vector2(x, y), c, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
    }

    private void TextCentered(SpriteBatch sb, SpriteFont? font, string text, float cx, float y, Color c, float scale = 1f)
    {
        if (font is null || string.IsNullOrEmpty(text)) return;
        var sz = font.MeasureString(text);
        sb.DrawString(font, text, new Vector2(cx - sz.X * scale * 0.5f, y), c, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
    }

    // ── Navigation micro-helpers ──────────────────────────────────────────────

    private int Nav(int cur, int count, KeyboardState kb)
    {
        if (Pressed(kb, Keys.Up))   cur = (cur + count - 1) % count;
        if (Pressed(kb, Keys.Down)) cur = (cur + 1)         % count;
        return cur;
    }

    private bool Pressed(KeyboardState kb, Keys key) =>
        kb.IsKeyDown(key) && !_prevKb.IsKeyDown(key);

    private bool Enter(KeyboardState kb) =>
        Pressed(kb, Keys.Enter) || Pressed(kb, Keys.Space) || _mouseClickThisFrame;

    private void NavTo(GameScreen s) { _screen = s; _selected = 0; }

    private void OpenSettings(GameScreen returnTo) { _settingsReturnScreen = returnTo; NavTo(GameScreen.SettingsRoot); }
    private void OpenLoad(GameScreen returnTo)     { _saveLoadReturnScreen = returnTo; _slots = null; NavTo(GameScreen.LoadGameMenu); }
    private void OpenSave(GameScreen returnTo)     { _saveLoadReturnScreen = returnTo; _slots = null; NavTo(GameScreen.SaveGameMenu); }
    private void BackFromSettings()  { _screen = _settingsReturnScreen; _selected = 0; }
    private void BackFromSaveLoad()  { _screen = _saveLoadReturnScreen; _selected = 0; }
    private void BackToRoot()        { NavTo(GameScreen.SettingsRoot); }

    private void EnsureSlots()
    {
        if (_slots is not null) return;
        _slots = new SaveGameData?[3];
        for (var i = 0; i < 3; i++)
            _slots[i] = SaveGameData.Load(i);
    }

    private static string Pct(float v)    => $"{(int)(Math.Clamp(v, 0f, 1f) * 100)}%";
    private static string KeyLabel(int v) => ((Keys)v).ToString();
}
