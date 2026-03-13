using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Media;
using ShadowFighter.HorrorGame.Gameplay;
using ShadowFighter.HorrorGame.Physics;
using ShadowFighter.HorrorGame.Rendering;
using ShadowFighter.HorrorGame.Rooms;
using ShadowFighter.HorrorGame.UI;
using System;
using System.Collections.Generic;

namespace ShadowFighter.HorrorGame;

public sealed class GameHost : Game
{
    private const bool AllowLegacyZombieFallback = true;

    private readonly GraphicsDeviceManager _graphics;
    private readonly RoomManager _roomManager;
    private readonly PlayerController _player;
    private readonly ZombieManager _zombieManager;
    private readonly PhysicsWorld _physicsWorld;
    private readonly DoorInteractionState _doorState;
    private readonly DoorInteractionState _backDoorState;

    private SpriteBatch? _spriteBatch;
    private Texture2D? _pixel;
    private DebugPrimitiveRenderer? _primitiveRenderer;
    private Model? _zombieStaticModel;
    private Matrix[]? _zombieBoneTransforms;
    private Matrix[]? _zombieAnimatedBoneTransforms;
    private float _zombieModelScale = 0.0115f;
    private float _zombieModelMinY;
    private string _zombieModelSource = "none";
    private bool _zombieUseSourceMaterials;
    private bool _zombieTextureLooksValid = true;
    private bool _zombieHasBlendSkinning;
    private bool _zombieForcedSkinnedEffects;
    // Inverse of the absolute bind-pose matrices; pre-multiplied with animated absolute transforms
    // each frame to produce the per-bone skin matrices expected by SkinnedEffect.
    private Matrix[]? _zombieInverseBindPose;
    private Matrix[]? _zombieSkinTransforms;
    private bool _zombieRenderedAsModelLastFrame;
    private readonly Dictionary<string, int> _zombieBoneIndices = new(StringComparer.OrdinalIgnoreCase);
    private float _zombieGroundOffset = -0.11f;
    private KeyboardState _previousKeyboard;
    private MouseState _previousMouse;
    private bool _isMouseCaptured;
    private readonly Random _rng = new();
    private float _lightFlicker = 0.9f;
    private float _handAnimTime;
    private float _attackTimer;
    private float _attackBlend;
    private float _previousAttackBlend;
    private bool _punchHitProcessed;
    private bool _attackWithLeftHand = true;
    private float _blockBlend;
    private float _playerHealth = 100f;
    private float _cameraFovDegrees = 75f;
    private float _zombieWetness = 0.42f;
    private float _zombieTargetHeight = 1.95f;

    // ── Inventory ────────────────────────────────────────────────────────────
    private readonly PlayerInventory _inventory = new();
    private ItemManager? _itemManager;
    private string? _pickupNotice;
    private float   _pickupNoticeTimer;
    private string? _doorMessage;
    private float   _doorMessageTimer;
    private float   _doorOpenTimer;   // >0 = door swing animation in progress
    private float   _backDoorOpenTimer;
    private string? _nearbyItemName;  // drives “Press E to pick up” HUD prompt
    private string? _nearDoorHint;    // drives “E to unlock/open” HUD prompt
    private const float DoorOpenDuration = 1.4f;

    // ── Boss / level-complete state ─────────────────────────────────────────
    private bool  _bossDeathLootSpawned = false;
    private float _levelCompleteTimer   = 0f;

    // ── Menu / settings ──────────────────────────────────────────────────────
    private readonly GameSettings _settings;
    private readonly MenuSystem   _menuSystem;
    private GameScreen            _screen = GameScreen.MainMenu;
    private SpriteFont?           _menuFont;
    private SpriteFont?           _menuFontLarge;

    // ── Background music ─────────────────────────────────────────────────────
    // horror_four: menu/level-complete | horror_one, horror_two, horror_three: gameplay (shuffled)
    private Song? _menuSong; // menu/level-complete
    private Song?[] _gameSongs = new Song?[3]; // gameplay tracks
    private int _currentGameSong = 0;
    private GameScreen _lastMusicScreen = (GameScreen)(-1);  // force first update

    // ── Sound effects ────────────────────────────────────────────────────────
    private SoundEffect? _sfxHitOne;    // metal hit (tin can)
    private SoundEffect? _sfxHitTwo;    // blunt hit (racquet)
    private bool         _nextHitUseOne = true;  // alternates each hit
    private SoundEffect? _sfxLockOpen;
    private SoundEffect? _sfxDoorOpen;

    private const float PunchDuration = 0.34f;
    private const float ReferenceFovDegrees = 75f;

    public GameHost()
    {
        _settings = GameSettings.Load();
        _menuSystem = new MenuSystem(_settings);

        _graphics = new GraphicsDeviceManager(this);
        _roomManager = new RoomManager();
        _player = new PlayerController();
        _zombieManager = new ZombieManager();
        _physicsWorld = new PhysicsWorld();
        _doorState = new DoorInteractionState();
        _backDoorState = new DoorInteractionState();

        Content.RootDirectory = "Content";
        IsMouseVisible = true;

        _graphics.PreferredBackBufferWidth  = _settings.ResolutionWidth;
        _graphics.PreferredBackBufferHeight = _settings.ResolutionHeight;
        _graphics.IsFullScreen = _settings.Fullscreen;
        _graphics.SynchronizeWithVerticalRetrace = _settings.VSync;

        IsFixedTimeStep = true;
        TargetElapsedTime = TimeSpan.FromSeconds(1d / 60d);
    }

    protected override void Initialize()
    {
        // Start on the main menu; room / player / physics are set up only when a game starts.
        _screen = GameScreen.MainMenu;
        IsMouseVisible = true;

        base.Initialize();
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _primitiveRenderer = new DebugPrimitiveRenderer(GraphicsDevice);

        _pixel = new Texture2D(GraphicsDevice, 1, 1);
        _pixel.SetData([Color.White]);

        var zombieModelCandidates = AllowLegacyZombieFallback
            ? new[]
            {
                "Characters/Generated/SK_Zombie_01",
                "Characters/Zombie/zombietwo/zombie_base"
            }
            :
            [
                "Characters/Generated/SK_Zombie_01"
            ];

        foreach (var modelPath in zombieModelCandidates)
        {
            try
            {
                _zombieStaticModel = Content.Load<Model>(modelPath);
                _zombieBoneTransforms = new Matrix[_zombieStaticModel.Bones.Count];
                _zombieAnimatedBoneTransforms = new Matrix[_zombieStaticModel.Bones.Count];
                (_zombieModelScale, _zombieModelMinY) = ComputeZombieModelTransformData(_zombieStaticModel, _zombieBoneTransforms, _zombieTargetHeight);
                _zombieModelSource = modelPath;
                _zombieUseSourceMaterials = modelPath.Contains("Characters/Generated", StringComparison.OrdinalIgnoreCase);
                _zombieTextureLooksValid = _zombieUseSourceMaterials || HasUsableZombieTextures(_zombieStaticModel);
                CacheZombieBoneIndices(_zombieStaticModel);
                if (_zombieUseSourceMaterials)
                {
                    (_zombieHasBlendSkinning, _zombieForcedSkinnedEffects) = TryPromoteGeneratedModelToSkinnedEffects(_zombieStaticModel);
                    // Pre-compute inverse bind-pose matrices.  These are combined with the animated
                    // absolute transforms each frame to produce proper SkinnedEffect skin matrices:
                    //   skinMatrix[i] = inverseBindPose[i] * animatedAbsolute[i]
                    // At the bind pose this equals Identity, so no deformation occurs; during
                    // animation it correctly rotates each vertex relative to its bone's rest pose.
                    _zombieInverseBindPose = new Matrix[_zombieBoneTransforms!.Length];
                    _zombieSkinTransforms  = new Matrix[_zombieBoneTransforms.Length];
                    for (var i = 0; i < _zombieBoneTransforms.Length; i++)
                    {
                        _zombieInverseBindPose[i] = Matrix.Invert(_zombieBoneTransforms[i]);
                    }
                }
                break;
            }
            catch (ContentLoadException)
            {
                _zombieStaticModel = null;
                _zombieBoneTransforms = null;
                _zombieModelSource = "none";
                _zombieUseSourceMaterials = false;
                _zombieModelMinY = 0f;
                _zombieTextureLooksValid = true;
                _zombieBoneIndices.Clear();
                _zombieHasBlendSkinning = false;
                _zombieForcedSkinnedEffects = false;
                _zombieInverseBindPose = null;
                _zombieSkinTransforms = null;
            }
        }

        if (!AllowLegacyZombieFallback && _zombieStaticModel is null)
        {
            throw new ContentLoadException("Generated zombie model could not be loaded. Expected Content asset: Characters/Generated/SK_Zombie_01");
        }

        // Load menu fonts (gracefully continue if MGCB hasn't built them yet).
        try
        {
            _menuFont      = Content.Load<SpriteFont>("UI/MenuFont");
            _menuFontLarge = Content.Load<SpriteFont>("UI/MenuFontLarge");
        }
        catch (ContentLoadException) { }

        _menuSystem.FontSmall = _menuFont;
        _menuSystem.FontLarge = _menuFontLarge;
        _menuSystem.SetPixelTexture(_pixel!);

        // Load background music (gracefully skip if files aren't in Content yet).
        try { _gameSongs[0] = Content.Load<Song>("Audio/horror_one"); } catch (ContentLoadException) { }
        try { _gameSongs[1] = Content.Load<Song>("Audio/horror_two"); } catch (ContentLoadException) { }
        try { _gameSongs[2] = Content.Load<Song>("Audio/horror_three"); } catch (ContentLoadException) { }
        try { _menuSong = Content.Load<Song>("Audio/horror_four"); } catch (ContentLoadException) { }
        // Pick a random gameplay track to start each time.
        _currentGameSong = _rng.Next(_gameSongs.Length);

        // Load sound effects (gracefully skip if files aren't in Content yet).
        try { _sfxHitOne   = Content.Load<SoundEffect>("Audio/hit_one");   } catch (ContentLoadException) { }
        try { _sfxHitTwo   = Content.Load<SoundEffect>("Audio/hit_two");   } catch (ContentLoadException) { }
        try { _sfxLockOpen = Content.Load<SoundEffect>("Audio/lock_open"); } catch (ContentLoadException) { }
        try { _sfxDoorOpen = Content.Load<SoundEffect>("Audio/door_open"); } catch (ContentLoadException) { }

        MediaPlayer.IsRepeating = true;
        MediaPlayer.Volume      = 0.55f;
        UpdateMusic(_screen);

        // Apply saved settings to player.
        _player.MouseSensitivity = _settings.MouseSensitivity;
        _player.InvertMouseY     = _settings.InvertMouseY;
        _zombieWetness           = _settings.ZombieWetness;
    }

    protected override void Update(GameTime gameTime)
    {
        var dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        var keyboard = Keyboard.GetState();
        var mouse = Mouse.GetState();
        var mouseDelta = GetMouseDelta(mouse);

        // Ensure music matches the current screen (handles any state the frame after changes).
        UpdateMusic(_screen);

        // Tab toggles mouse capture in every state.
        if (IsPressed(keyboard, Keys.Tab))
        {
            if (_isMouseCaptured) ReleaseMouse();
            else CaptureMouse();
        }

        // Escape during gameplay → open pause menu.
        if (_screen == GameScreen.Playing && IsPressed(keyboard, Keys.Escape))
        {
            _screen = GameScreen.Paused;
            ReleaseMouse();
            _menuSystem.GoToPauseMenu();
        }

        // Level-complete screen — wait for Enter to return to main menu.
        if (_screen == GameScreen.LevelComplete)
        {
            _levelCompleteTimer += dt;
            if (_levelCompleteTimer > 1.2f && IsPressed(keyboard, Keys.Enter))
                ReturnToMainMenu();
            _previousKeyboard = keyboard;
            _previousMouse    = mouse;
            base.Update(gameTime);
            return;
        }

        // Menus (including pause overlay) — handle menu input, skip gameplay.
        if (_screen != GameScreen.Playing)
        {
            var vp = GraphicsDevice.Viewport;
            _menuSystem.Update(keyboard, mouse, vp.Width, vp.Height, dt);
            HandleMenuActions();

            _previousKeyboard = keyboard;
            _previousMouse    = mouse;
            base.Update(gameTime);
            return;
        }

        // ── Playing state below ──────────────────────────────────────────────

        if (IsPressed(keyboard, Keys.OemOpenBrackets))
        {
            _zombieWetness = MathHelper.Clamp(_zombieWetness - 0.08f, 0f, 1f);
        }

        if (IsPressed(keyboard, Keys.OemCloseBrackets))
        {
            _zombieWetness = MathHelper.Clamp(_zombieWetness + 0.08f, 0f, 1f);
        }

        // Temporary room hop key to exercise room-by-room flow during early development.
        if (IsPressed(keyboard, Keys.F2))
        {
            _roomManager.LoadNextRoom();
            _doorState.ResetClosed();
            _doorState.SetLocked(_roomManager.CurrentRoom.Door?.IsLocked ?? false);
            _player.Spawn(_roomManager.CurrentRoom.PlayerSpawnPoint);
            _physicsWorld.ConfigureRoom(_roomManager.CurrentRoom, _doorState.IsOpen, _player.Position);
            _player.SetPosition(_physicsWorld.GetPlayerPosition());
            _zombieManager.LoadForRoom(_roomManager.CurrentRoom);
            _zombieManager.SetTableObstacles(BuildRoomObstacles(_roomManager.CurrentRoom));
        }

        _player.Update(gameTime, keyboard, mouseDelta);
        _physicsWorld.SetPlayerDesiredVelocity(_player.DesiredVelocity);
        _physicsWorld.Step(dt);
        var constrainedPlayerPos = _physicsWorld.ConstrainPlayerToRoom(_physicsWorld.GetPlayerPosition());
        _physicsWorld.SetPlayerPosition(constrainedPlayerPos);
        _player.SetPosition(constrainedPlayerPos);
        _handAnimTime += dt;

        UpdateCombatHandState(mouse, dt);
        TryResolvePunchHit();

        // Update item pickup prompt (needs player position before E press check)
        _nearbyItemName = _itemManager?.GetNearestPickup(_player.Position, 1.8f)?.DisplayName;

        // Update door prompt
        _nearDoorHint = null;
        var hintCheckDoor = _roomManager.CurrentRoom.Door;
        if (hintCheckDoor is not null)
        {
            var hintDist = Vector3.Distance(_player.CameraPosition, hintCheckDoor.Position);
            if (hintDist <= hintCheckDoor.InteractDistance)
            {
                if (_doorState.IsLocked && hintCheckDoor.RequiredKeyId is not null && _inventory.HasKey(hintCheckDoor.RequiredKeyId))
                    _nearDoorHint = "[E]  Unlock door";
                else if (!_doorState.IsLocked && !_doorState.IsOpen && _doorOpenTimer == 0f)
                    _nearDoorHint = "[E]  Open door";
            }
        }
        // Back door hint (never locked)
        if (_nearDoorHint is null)
        {
            var hintBackDoor = _roomManager.CurrentRoom.BackDoor;
            if (hintBackDoor is not null)
            {
                var hintDist = Vector3.Distance(_player.CameraPosition, hintBackDoor.Position);
                if (hintDist <= hintBackDoor.InteractDistance && !_backDoorState.IsOpen && _backDoorOpenTimer == 0f)
                    _nearDoorHint = "[E]  Go back";
            }
        }

        if (IsPressed(keyboard, Keys.E))
        {
            TryToggleDoor();
            TryPickupItem();
        }

        TryTransitionRooms();
        UpdateLightFlicker(gameTime);
        _zombieManager.Update(gameTime, _player.Position);

        // Drop loot when boss dies for the first time this visit.
        if (_roomManager.CurrentRoom.IsBossRoom
            && _itemManager is not null
            && _zombieManager.Boss is { IsAlive: false } deadBoss
            && !_bossDeathLootSpawned)
        {
            _bossDeathLootSpawned = true;
            var dropPos = deadBoss.Position;
            _itemManager.SpawnDrop("exit_keycard", "Exit Keycard", ItemType.Key,    dropPos + new Vector3(-0.6f, 0.93f, 0f));
            _itemManager.SpawnDrop("fire_axe",     "Fire Axe",     ItemType.Weapon, dropPos + new Vector3( 0.6f, 0.93f, 0f));
        }

        var zombieConstrainedPos = _zombieManager.ResolvePlayerCollision(_player.Position, PhysicsWorld.PlayerRadius);
        zombieConstrainedPos = _physicsWorld.ConstrainPlayerToRoom(zombieConstrainedPos);
        _physicsWorld.SetPlayerPosition(zombieConstrainedPos);
        _player.SetPosition(zombieConstrainedPos);

        if (_pickupNoticeTimer > 0f)  _pickupNoticeTimer -= dt;
        if (_doorMessageTimer  > 0f)  _doorMessageTimer  -= dt;

        // Advance door swing animation; auto-transition when fully open.
        if (_doorOpenTimer > 0f)
        {
            _doorOpenTimer += dt;
            if (_doorOpenTimer >= DoorOpenDuration)
            {
                _doorOpenTimer = 0f;
                var animDoor = _roomManager.CurrentRoom.Door;
                if (animDoor is not null) PerformRoomTransition(animDoor.TargetRoomId);
            }
        }

        // Advance back door swing animation; auto-transition when fully open.
        if (_backDoorOpenTimer > 0f)
        {
            _backDoorOpenTimer += dt;
            if (_backDoorOpenTimer >= DoorOpenDuration)
            {
                _backDoorOpenTimer = 0f;
                var animBackDoor = _roomManager.CurrentRoom.BackDoor;
                if (animBackDoor is not null) PerformRoomTransition(animBackDoor.TargetRoomId, goingBack: true);
            }
        }

        ApplyZombieDamage();
        UpdateWindowTitle();
        _previousKeyboard = keyboard;
        _previousMouse = mouse;

        base.Update(gameTime);
    }

    private void UpdateCombatHandState(MouseState mouse, float dt)
    {
        var leftPressedNow = mouse.LeftButton == ButtonState.Pressed;
        var leftPressedPrev = _previousMouse.LeftButton == ButtonState.Pressed;
        var rightHeld = mouse.RightButton == ButtonState.Pressed;

        var swingDuration = _inventory.CurrentWeapon.SwingDuration;

        if (leftPressedNow && !leftPressedPrev && _attackTimer <= 0f)
        {
            _attackTimer = swingDuration;
            _attackWithLeftHand = !_attackWithLeftHand;
            _punchHitProcessed = false;
        }

        if (_attackTimer > 0f)
        {
            _attackTimer = MathF.Max(0f, _attackTimer - dt);
            var progress = 1f - (_attackTimer / swingDuration);
            _attackBlend = BuildPunchBlend(progress);
        }
        else
        {
            _attackBlend = 0f;
            _punchHitProcessed = false;
        }

        var targetBlock = rightHeld ? 1f : 0f;
        var blendSpeed = 12f;
        _blockBlend = MathHelper.Lerp(_blockBlend, targetBlock, 1f - MathF.Exp(-blendSpeed * dt));
    }

    private static float BuildPunchBlend(float progress)
    {
        var p = MathHelper.Clamp(progress, 0f, 1f);

        if (p < 0.24f)
        {
            return MathHelper.SmoothStep(0f, 1f, p / 0.24f);
        }

        if (p < 0.52f)
        {
            return 1f;
        }

        return MathHelper.SmoothStep(1f, 0f, (p - 0.52f) / 0.48f);
    }

    protected override void Draw(GameTime gameTime)
    {
        var vp = GraphicsDevice.Viewport;
        var sw = vp.Width;
        var sh = vp.Height;

        if (_screen is GameScreen.Playing or GameScreen.Paused)
        {
            GraphicsDevice.Clear(_roomManager.CurrentRoom.ClearColor);
            DrawWorld3D();
            DrawHud();

            if (_screen == GameScreen.Paused && _spriteBatch is not null && _pixel is not null)
            {
                _spriteBatch.Begin();
                _menuSystem.Draw(_spriteBatch, _pixel, sw, sh, isOverlay: true);
                _spriteBatch.End();
            }
        }
        else if (_screen == GameScreen.LevelComplete)
        {
            GraphicsDevice.Clear(new Color(4, 4, 8));
            if (_spriteBatch is not null && _pixel is not null)
            {
                _spriteBatch.Begin();
                _spriteBatch.Draw(_pixel, new Rectangle(0, 0, sw, sh), Color.Black * 0.85f);
                if (_menuFont is not null)
                {
                    var line1 = "LEVEL 1 COMPLETE";
                    var line2 = "Press Enter to return to the Main Menu";
                    var m1    = _menuFont.MeasureString(line1);
                    var m2    = _menuFont.MeasureString(line2);
                    _spriteBatch.DrawString(_menuFont, line1, new Vector2((sw - m1.X) / 2f, sh / 2f - 48f), new Color(255, 210, 80));
                    _spriteBatch.DrawString(_menuFont, line2, new Vector2((sw - m2.X) / 2f, sh / 2f + 10f), Color.White * 0.8f);
                }
                _spriteBatch.End();
            }
        }
        else
        {
            GraphicsDevice.Clear(new Color(4, 4, 8));
            if (_spriteBatch is not null && _pixel is not null)
            {
                _spriteBatch.Begin();
                _menuSystem.Draw(_spriteBatch, _pixel, sw, sh, isOverlay: false);
                _spriteBatch.End();
            }
        }

        base.Draw(gameTime);
    }

    private void DrawWorld3D()
    {
        if (_primitiveRenderer is null)
        {
            return;
        }

        var room = _roomManager.CurrentRoom;
        var projection = Matrix.CreatePerspectiveFieldOfView(
            MathHelper.ToRadians(_cameraFovDegrees),
            GraphicsDevice.Viewport.AspectRatio,
            0.05f,
            100f);

        GraphicsDevice.DepthStencilState = DepthStencilState.Default;
        GraphicsDevice.RasterizerState = RasterizerState.CullNone;

        _primitiveRenderer.Begin(_player.BuildViewMatrix(), projection);

        DrawRoomShell(room);
        DrawRoomDecor(room);
        DrawWorldItems();
        DrawPlayerHands();

        if (room.Door is not null)
        {
            DrawDoor(room.Door, isBackDoor: false);
        }
        if (room.BackDoor is not null)
        {
            DrawDoor(room.BackDoor, isBackDoor: true);
        }
        // Transition zone is invisible — the door swing anim handles the handoff.

        _zombieRenderedAsModelLastFrame = false;
        foreach (var zombie in _zombieManager.Zombies)
        {
            DrawZombieCharacter(zombie);
        }
    }

    private void DrawDoor(RoomDoor door, bool isBackDoor = false)
    {
        if (_primitiveRenderer is null) return;

        var doorState  = isBackDoor ? _backDoorState  : _doorState;
        var openTimer  = isBackDoor ? _backDoorOpenTimer : _doorOpenTimer;

        var pos = door.Position;   // center of opening; Y = mid-height of door
        var dw  = door.Size.X;     // full width  (e.g. 1.4)
        var dh  = door.Size.Y;     // full height (e.g. 2.2)

        var frameCol  = ApplyLight(new Color(72, 54, 38));
        var panelCol  = ApplyLight(new Color(80, 60, 42));
        var handleCol = ApplyLight(new Color(160, 130, 50));
        var lockCol   = ApplyLight(new Color(200, 140, 20));

        // Door frame: left post, right post, header
        _primitiveRenderer.DrawBox(pos + new Vector3(-(dw * 0.5f + 0.09f), 0f, 0f), new Vector3(0.14f, dh + 0.20f, 0.14f), frameCol);
        _primitiveRenderer.DrawBox(pos + new Vector3( (dw * 0.5f + 0.09f), 0f, 0f), new Vector3(0.14f, dh + 0.20f, 0.14f), frameCol);
        _primitiveRenderer.DrawBox(pos + new Vector3(0f, dh * 0.5f + 0.10f, 0f),    new Vector3(dw + 0.32f, 0.14f, 0.14f), frameCol);

        // Swing panel — hinge at the left edge (forward door swings toward +Z, back door toward -Z)
        if (!doorState.IsOpen || openTimer > 0f)
        {
            var progress   = openTimer > 0f ? MathHelper.Clamp(openTimer / DoorOpenDuration, 0f, 1f) : 0f;
            var swingAngle = MathHelper.SmoothStep(0f, MathHelper.PiOver2, progress);
            // Back door opens inward toward -Z (positive rotation from above); forward door toward +Z (negative)
            var swingSign  = isBackDoor ? 1f : -1f;
            var swingQ     = Quaternion.CreateFromAxisAngle(Vector3.Up, swingSign * swingAngle);

            // Panel center in hinge-relative space = (dw/2, 0, 0)
            var hingeWorld  = new Vector3(pos.X - dw * 0.5f, pos.Y, pos.Z);
            var localCenter = new Vector3(dw * 0.5f, 0f, 0f);
            var worldCenter = hingeWorld + Vector3.Transform(localCenter, swingQ);

            _primitiveRenderer.DrawOrientedBox(worldCenter, new Vector3(dw - 0.06f, dh - 0.08f, 0.08f), swingQ, panelCol);

            // Door handle (near far edge, mid height)
            var localHandle = new Vector3(dw * 0.40f, -0.05f, 0.06f);
            var worldHandle = hingeWorld + Vector3.Transform(localHandle, swingQ);
            _primitiveRenderer.DrawOrientedBox(worldHandle, new Vector3(0.044f, 0.044f, 0.09f), swingQ, handleCol);
        }

        // Amber lock indicator on the right post when locked
        if (doorState.IsLocked)
        {
            _primitiveRenderer.DrawBox(pos + new Vector3(dw * 0.5f + 0.03f, -0.06f, 0.09f),
                new Vector3(0.05f, 0.12f, 0.07f), lockCol);
        }
    }

    private void DrawZombieCharacter(ZombieEnemy zombie)
    {
        if (_primitiveRenderer is null) return;

        var toPlayer = _player.Position - zombie.Position;
        toPlayer.Y = 0f;
        if (toPlayer == Vector3.Zero) toPlayer = Vector3.Forward;
        toPlayer.Normalize();

        var right    = Vector3.Normalize(Vector3.Cross(Vector3.Up, toPlayer));
        var basis    = Matrix.CreateWorld(Vector3.Zero, toPlayer, Vector3.Up);
        var rotation = Quaternion.CreateFromRotationMatrix(basis);

        var s = zombie.ScaleFactor;

        // ── Body-type shape parameters ────────────────────────────────────────
        // drawS  = overall body scale (old/child are smaller)
        // headS  = head scale (child has proportionally bigger head)
        // torsoW = torso box X width fraction
        // pelvisW= pelvis box X width fraction
        // shouldX= shoulder lateral offset fraction
        // hipX   = hip lateral offset fraction
        var bodyType   = zombie.BodyType;
        var drawS      = s;
        var headS      = s;
        var torsoW     = 0.54f;
        var pelvisW    = 0.42f;
        var shouldX    = 0.33f;
        var hipX       = 0.13f;
        var extraHunch = 0.00f;

        switch (bodyType)
        {
            case ZombieBodyType.Woman:
                torsoW  = 0.46f;  pelvisW = 0.50f;
                shouldX = 0.27f;  hipX    = 0.18f;
                break;
            case ZombieBodyType.OldMan:
                drawS = s * 0.90f;  headS = s * 0.90f;
                extraHunch = 0.22f;
                break;
            case ZombieBodyType.OldWoman:
                drawS = s * 0.84f;  headS = s * 0.84f;
                torsoW = 0.48f;  pelvisW = 0.46f;  shouldX = 0.28f;
                extraHunch = 0.28f;
                break;
            case ZombieBodyType.Child:
                drawS = s * 0.62f;
                headS = s * 0.76f;  // bigger head relative to body
                hipX  = 0.11f;
                break;
        }

        // Walk cycle
        var  walkPhase  = _handAnimTime * 4.2f + zombie.Position.X * 0.7f;
        bool isWalking  = zombie.CurrentAnimState == ZombieAnimState.Walk;
        var  legSwing   = isWalking ? 0.58f : 0f;
        var  leftSwing  = MathF.Sin(walkPhase)            * legSwing;
        var  rightSwing = MathF.Sin(walkPhase + MathF.PI) * legSwing;
        var  walkBob    = isWalking ? MathF.Sin(walkPhase * 2f) * 0.030f : 0f;

        // ── Variant colour palette ─────────────────────────────────────────────
        Color skin, skinDark, shirt;
        switch (zombie.Variant)
        {
            case ZombieVariant.Runner:
                skin     = ApplyLight(zombie.IsStaggered ? new Color(180, 175, 140) : new Color(140, 145, 108));
                skinDark = ApplyLight(zombie.IsStaggered ? new Color(108, 116,  82) : new Color( 98, 106,  68));
                shirt    = ApplyLight(zombie.IsStaggered ? new Color(148,  46,  34) : new Color(118,  22,  14));  // vivid athletic red
                break;
            case ZombieVariant.Brute:
                skin     = ApplyLight(zombie.IsStaggered ? new Color(168, 156, 118) : new Color(128, 118,  88));
                skinDark = ApplyLight(zombie.IsStaggered ? new Color( 98,  90,  66) : new Color( 82,  76,  52));
                shirt    = ApplyLight(zombie.IsStaggered ? new Color( 48,  62,  96) : new Color( 28,  42,  76));  // dark navy workwear
                break;
            case ZombieVariant.Screamer:
                skin     = ApplyLight(zombie.IsStaggered ? new Color(220, 212, 188) : new Color(188, 196, 178));
                skinDark = ApplyLight(zombie.IsStaggered ? new Color(148, 142, 122) : new Color(130, 138, 118));
                shirt    = ApplyLight(zombie.IsStaggered ? new Color(175, 170, 160) : new Color(155, 150, 140));  // pale hospital white/grey
                break;
            default:
                skin     = ApplyLight(zombie.IsStaggered ? new Color(190, 196, 155) : new Color(150, 158, 118));
                skinDark = ApplyLight(zombie.IsStaggered ? new Color(118, 126,  88) : new Color(108, 116,  78));
                shirt    = ApplyLight(zombie.IsStaggered ? new Color( 75,  95, 118) : new Color( 50,  68,  94));  // steel-blue office shirt
                break;
        }

        // ── Body-type colour overrides (skin tone + clothing + hair) ─────────
        Color hairCol, pants, pantsDark;
        switch (bodyType)
        {
            case ZombieBodyType.Woman:
                // Warm skin, vivid wine-red blouse, dark-purple pants, auburn hair
                skin     = ApplyLight(zombie.IsStaggered ? new Color(196, 178, 160) : new Color(168, 148, 128));
                skinDark = ApplyLight(zombie.IsStaggered ? new Color(138, 120, 104) : new Color(115,  98,  82));
                shirt    = ApplyLight(zombie.IsStaggered ? new Color(132,  40,  56) : new Color(108,  18,  40));  // vivid wine-red blouse
                hairCol  = ApplyLight(new Color(55, 32, 20));
                pants    = ApplyLight(new Color(46, 26, 54));
                pantsDark= ApplyLight(new Color(28, 16, 36));
                break;
            case ZombieBodyType.OldMan:
                // Leathery older skin, grey hair, warm olive-tan flannel
                skin     = ApplyLight(zombie.IsStaggered ? new Color(180, 168, 148) : new Color(145, 132, 112));
                skinDark = ApplyLight(zombie.IsStaggered ? new Color(120, 110,  90) : new Color( 98,  88,  72));
                shirt    = ApplyLight(new Color(100, 88, 50));  // warm olive-tan flannel
                hairCol  = ApplyLight(new Color(172, 168, 160));
                pants    = ApplyLight(new Color(66, 58, 44));
                pantsDark= ApplyLight(new Color(42, 36, 26));
                break;
            case ZombieBodyType.OldWoman:
                // Pale papery skin, white-grey hair, dusty teal blouse
                skin     = ApplyLight(zombie.IsStaggered ? new Color(178, 166, 150) : new Color(148, 136, 120));
                skinDark = ApplyLight(zombie.IsStaggered ? new Color(118, 106,  92) : new Color( 96,  86,  72));
                shirt    = ApplyLight(new Color(44, 92, 90));   // dusty teal blouse
                hairCol  = ApplyLight(new Color(202, 198, 188));
                pants    = ApplyLight(new Color(54, 54, 58));
                pantsDark= ApplyLight(new Color(34, 34, 38));
                break;
            case ZombieBodyType.Child:
                // Warm young skin, bright lime-green t-shirt, navy pants, dark-brown hair
                skin     = ApplyLight(zombie.IsStaggered ? new Color(196, 182, 162) : new Color(164, 150, 130));
                skinDark = ApplyLight(zombie.IsStaggered ? new Color(136, 124, 108) : new Color(110,  98,  82));
                shirt    = ApplyLight(new Color(42, 132, 64));  // bright lime-green t-shirt
                hairCol  = ApplyLight(new Color(40, 28, 18));
                pants    = ApplyLight(new Color(36, 48, 86));
                pantsDark= ApplyLight(new Color(22, 30, 58));
                break;
            default: // Man — keep variant palette, dark hair
                hairCol  = ApplyLight(new Color(36, 24, 18));
                pants    = ApplyLight(new Color(48, 54, 60));
                pantsDark= ApplyLight(new Color(32, 36, 42));
                break;
        }

        var shirtTorn  = ApplyLight(new Color( 52,  64,  80));
        var blood      = ApplyLight(new Color(128,  12,  12));
        var bloodDark  = ApplyLight(new Color( 78,   4,   4));
        var undershirt = ApplyLight(new Color( 96,  86,  80));
        var shoe       = ApplyLight(new Color( 34,  34,  34));
        var eyeWhite   = ApplyLight(new Color(215, 200, 178));
        var eyeBlood   = ApplyLight(new Color( 88,  12,  12));
        var pupil      = ApplyLight(new Color(  8,   0,   0));
        var mouthDark  = ApplyLight(new Color( 44,   6,   6));
        var tooth      = ApplyLight(new Color(185, 172, 140));
        var boneCol    = ApplyLight(new Color(185, 172, 148));

        // Per body-type iris color for layered eyes
        var irisColor = bodyType switch
        {
            ZombieBodyType.Woman    => ApplyLight(new Color(72, 56, 38)),   // hazel
            ZombieBodyType.OldMan   => ApplyLight(new Color(58, 76, 96)),   // faded blue
            ZombieBodyType.OldWoman => ApplyLight(new Color(66, 70, 74)),   // grey
            ZombieBodyType.Child    => ApplyLight(new Color(82, 52, 30)),   // warm brown
            _                       => ApplyLight(new Color(48, 36, 24)),   // dark brown
        };
        if (zombie.Variant == ZombieVariant.Screamer) irisColor = eyeBlood;

        var basePos = zombie.Position + Vector3.Up * walkBob;

        // ── Leg animation — pivot from hip joint ─────────────────────────────
        var leftSwingQ  = Quaternion.CreateFromAxisAngle(right, leftSwing);
        var rightSwingQ = Quaternion.CreateFromAxisAngle(right, rightSwing);
        var leftLegRot  = leftSwingQ  * rotation;
        var rightLegRot = rightSwingQ * rotation;

        var leftHip  = basePos + right * (-hipX * drawS) + Vector3.Up * (0.88f * drawS);
        var rightHip = basePos + right * ( hipX * drawS) + Vector3.Up * (0.88f * drawS);

        var lThighC = leftHip  + Vector3.Transform(new Vector3(0f, -0.27f * drawS,  0f           ), leftSwingQ);
        var lKneeC  = leftHip  + Vector3.Transform(new Vector3(0f, -0.54f * drawS,  0.05f * drawS), leftSwingQ);
        var lShinC  = leftHip  + Vector3.Transform(new Vector3(0f, -0.72f * drawS,  0.01f * drawS), leftSwingQ);
        var lFootC  = leftHip  + Vector3.Transform(new Vector3(0f, -0.86f * drawS,  0.08f * drawS), leftSwingQ);
        var rThighC = rightHip + Vector3.Transform(new Vector3(0f, -0.27f * drawS,  0f           ), rightSwingQ);
        var rKneeC  = rightHip + Vector3.Transform(new Vector3(0f, -0.54f * drawS,  0.05f * drawS), rightSwingQ);
        var rShinC  = rightHip + Vector3.Transform(new Vector3(0f, -0.72f * drawS,  0.01f * drawS), rightSwingQ);
        var rFootC  = rightHip + Vector3.Transform(new Vector3(0f, -0.86f * drawS,  0.08f * drawS), rightSwingQ);

        bool leftIsBack = leftSwing >= 0f;

        // OvalPillar: draws an oval cylinder oriented along the local Y axis of quaternion r.
        // rx/rz are the ellipse radii; height is the full cylinder height.
        void OvalPillar(Vector3 c, float rx, float rz, float height, Quaternion r, Color col)
            => _primitiveRenderer!.DrawOvalCylinder(c, rx, rz, height, r, col);

        void DrawLeg(Vector3 tC, Vector3 kC, Vector3 sC, Vector3 fC, Quaternion r)
        {
            _primitiveRenderer!.DrawOrientedBox(fC, new Vector3(0.17f * drawS, 0.08f * drawS, 0.30f * drawS), r, shoe);
            OvalPillar(sC, 0.07f * drawS, 0.075f * drawS, 0.38f * drawS, r, pants);
            _primitiveRenderer.DrawOrientedBox(kC, new Vector3(0.13f * drawS, 0.09f * drawS, 0.14f * drawS), r, pantsDark);
            OvalPillar(tC, 0.08f * drawS, 0.085f * drawS, 0.52f * drawS, r, pants);
        }

        if (leftIsBack) DrawLeg(lThighC, lKneeC, lShinC, lFootC, leftLegRot);
        else            DrawLeg(rThighC, rKneeC, rShinC, rFootC, rightLegRot);

        // ── Pelvis ────────────────────────────────────────────────────────────
        _primitiveRenderer.DrawOrientedBox(basePos + new Vector3(0f, 0.90f * drawS, 0f),
            new Vector3(pelvisW * drawS, 0.18f * drawS, 0.28f * drawS), rotation, pants);

        if (leftIsBack) DrawLeg(rThighC, rKneeC, rShinC, rFootC, rightLegRot);
        else            DrawLeg(lThighC, lKneeC, lShinC, lFootC, leftLegRot);

        // ── Torso ─────────────────────────────────────────────────────────────
        var baseHunch  = zombie.Variant == ZombieVariant.Runner ? 0.52f : 0.24f;
        var hunchAngle = baseHunch + extraHunch;
        var hunchRot   = Quaternion.CreateFromAxisAngle(right, hunchAngle) * rotation;
        _primitiveRenderer.DrawOrientedBox(basePos + new Vector3(0f, 1.22f * drawS, 0f),
            new Vector3(torsoW * drawS, 0.64f * drawS, 0.30f * drawS), hunchRot, shirt);
        _primitiveRenderer.DrawOrientedBox(basePos + new Vector3(0f, 1.10f * drawS, 0.15f * drawS),
            new Vector3(0.26f * drawS, 0.22f * drawS, 0.03f * drawS), hunchRot, undershirt);
        _primitiveRenderer.DrawOrientedBox(basePos + new Vector3(0f, 1.55f * drawS, 0f),
            new Vector3((torsoW + 0.08f) * drawS, 0.12f * drawS, 0.31f * drawS), hunchRot, shirt);
        _primitiveRenderer.DrawOrientedBox(basePos + new Vector3(0f, 1.54f * drawS, 0.14f * drawS),
            new Vector3(0.18f * drawS, 0.10f * drawS, 0.04f * drawS), hunchRot, shirtTorn);
        _primitiveRenderer.DrawOrientedBox(basePos + new Vector3(-0.07f * drawS, 1.22f * drawS, 0.15f * drawS),
            new Vector3(0.15f * drawS, 0.32f * drawS, 0.03f * drawS), hunchRot, blood);
        _primitiveRenderer.DrawOrientedBox(basePos + new Vector3(-0.06f * drawS, 1.11f * drawS, 0.16f * drawS),
            new Vector3(0.08f * drawS, 0.14f * drawS, 0.03f * drawS), hunchRot, bloodDark);
        _primitiveRenderer.DrawOrientedBox(basePos + new Vector3(0.18f * drawS, 1.18f * drawS, 0.14f * drawS),
            new Vector3(0.04f * drawS, 0.14f * drawS, 0.03f * drawS), hunchRot, boneCol);
        _primitiveRenderer.DrawOrientedBox(basePos + new Vector3(0.18f * drawS, 1.30f * drawS, 0.14f * drawS),
            new Vector3(0.04f * drawS, 0.10f * drawS, 0.03f * drawS), hunchRot, boneCol);
        _primitiveRenderer.DrawOrientedBox(basePos + new Vector3(0f, 1.66f * drawS, 0f),
            new Vector3(0.16f * drawS, 0.10f * drawS, 0.16f * drawS), rotation, skin);

        // Old Woman apron overlay
        if (bodyType == ZombieBodyType.OldWoman)
        {
            var apron = ApplyLight(new Color(78, 72, 64));
            _primitiveRenderer.DrawOrientedBox(basePos + new Vector3(0f, 1.08f * drawS, 0.16f * drawS),
                new Vector3(0.36f * drawS, 0.54f * drawS, 0.04f * drawS), hunchRot, apron);
        }

        // ── Clothing style details per body-type and variant ──────────────────
        if (bodyType == ZombieBodyType.Woman)
        {
            // Wine-red collar flaps at the neckline
            var collFlap = ApplyLight(new Color(128, 28, 48));
            _primitiveRenderer.DrawOrientedBox(basePos + right * (-0.082f * drawS) + new Vector3(0f, 1.62f * drawS, 0.145f * drawS),
                new Vector3(0.082f * drawS, 0.128f * drawS, 0.030f * drawS), hunchRot, collFlap);
            _primitiveRenderer.DrawOrientedBox(basePos + right * ( 0.082f * drawS) + new Vector3(0f, 1.62f * drawS, 0.145f * drawS),
                new Vector3(0.082f * drawS, 0.128f * drawS, 0.030f * drawS), hunchRot, collFlap);
            // Waist belt
            var wBelt = ApplyLight(new Color(36, 20, 30));
            _primitiveRenderer.DrawOrientedBox(basePos + new Vector3(0f, 1.00f * drawS, 0.145f * drawS),
                new Vector3(torsoW * 0.90f * drawS, 0.055f * drawS, 0.038f * drawS), hunchRot, wBelt);
        }
        else if (bodyType == ZombieBodyType.OldMan)
        {
            // Warm olive-tan flannel horizontal stripes
            var flanStri = ApplyLight(new Color(118, 68, 42));
            _primitiveRenderer.DrawOrientedBox(basePos + new Vector3(0f, 1.24f * drawS, 0.162f * drawS),
                new Vector3(torsoW * 0.86f * drawS, 0.044f * drawS, 0.028f * drawS), hunchRot, flanStri);
            _primitiveRenderer.DrawOrientedBox(basePos + new Vector3(0f, 1.44f * drawS, 0.162f * drawS),
                new Vector3(torsoW * 0.86f * drawS, 0.044f * drawS, 0.028f * drawS), hunchRot, flanStri);
            // Suspenders
            var susp = ApplyLight(new Color(84, 74, 54));
            _primitiveRenderer.DrawOrientedBox(basePos + right * (-0.10f * drawS) + new Vector3(0f, 1.30f * drawS, 0.145f * drawS),
                new Vector3(0.036f * drawS, 0.58f * drawS, 0.028f * drawS), hunchRot, susp);
            _primitiveRenderer.DrawOrientedBox(basePos + right * ( 0.10f * drawS) + new Vector3(0f, 1.30f * drawS, 0.145f * drawS),
                new Vector3(0.036f * drawS, 0.58f * drawS, 0.028f * drawS), hunchRot, susp);
        }
        else if (bodyType == ZombieBodyType.Child)
        {
            // Bright accent stripe across the lime-green shirt
            var cStripe = ApplyLight(new Color(55, 162, 84));
            _primitiveRenderer.DrawOrientedBox(basePos + new Vector3(0f, 1.48f * drawS, 0.162f * drawS),
                new Vector3(torsoW * 0.88f * drawS, 0.058f * drawS, 0.026f * drawS), hunchRot, cStripe);
        }

        // Variant-specific overlays (applied above body-type clothes)
        if (zombie.Variant == ZombieVariant.Screamer
            && bodyType != ZombieBodyType.Woman
            && bodyType != ZombieBodyType.OldWoman
            && bodyType != ZombieBodyType.Child)
        {
            // Hospital gown centre-front opening seam
            var gownSeam = ApplyLight(new Color(178, 174, 165));
            _primitiveRenderer.DrawOrientedBox(basePos + new Vector3(0f, 1.35f * drawS, 0.162f * drawS),
                new Vector3(0.074f * drawS, 0.60f * drawS, 0.020f * drawS), hunchRot, gownSeam);
            // Gown tie cords at chest height
            var cord = ApplyLight(new Color(142, 138, 128));
            _primitiveRenderer.DrawOrientedBox(basePos + right * (-0.080f * drawS) + new Vector3(0f, 1.54f * drawS, 0.162f * drawS),
                new Vector3(0.058f * drawS, 0.038f * drawS, 0.020f * drawS), hunchRot, cord);
            _primitiveRenderer.DrawOrientedBox(basePos + right * ( 0.080f * drawS) + new Vector3(0f, 1.54f * drawS, 0.162f * drawS),
                new Vector3(0.058f * drawS, 0.038f * drawS, 0.020f * drawS), hunchRot, cord);
        }

        if (zombie.Variant == ZombieVariant.Runner
            && bodyType != ZombieBodyType.Woman
            && bodyType != ZombieBodyType.OldWoman
            && bodyType != ZombieBodyType.Child)
        {
            // Athletic side-stripe on torso
            var athStr = ApplyLight(new Color(148, 36, 22));
            _primitiveRenderer.DrawOrientedBox(basePos + right * (-(torsoW * 0.46f) * drawS) + new Vector3(0f, 1.22f * drawS, 0.145f * drawS),
                new Vector3(0.038f * drawS, 0.64f * drawS, 0.034f * drawS), hunchRot, athStr);
            _primitiveRenderer.DrawOrientedBox(basePos + right * ( (torsoW * 0.46f) * drawS) + new Vector3(0f, 1.22f * drawS, 0.145f * drawS),
                new Vector3(0.038f * drawS, 0.64f * drawS, 0.034f * drawS), hunchRot, athStr);
        }

        // ── Arms ──────────────────────────────────────────────────────────────
        var leftArmAngle  = zombie.Variant == ZombieVariant.Screamer ? -2.20f : -1.10f;
        var rightArmAngle = zombie.Variant == ZombieVariant.Screamer ? -2.00f :  0.12f;
        var leftShoulderPos  = basePos + right * (-shouldX * drawS) + Vector3.Up * (1.56f * drawS);
        var rightShoulderPos = basePos + right * ( shouldX * drawS) + Vector3.Up * (1.56f * drawS);
        var leftArmQ  = Quaternion.CreateFromAxisAngle(right, leftArmAngle)  * rotation;
        var rightArmQ = Quaternion.CreateFromAxisAngle(right, rightArmAngle) * rotation;

        void DrawArm(Vector3 shoulder, Quaternion armQ, bool drip)
        {
            var uC = shoulder + Vector3.Transform(new Vector3(0f, -0.20f * drawS, 0f), armQ);
            var eC = shoulder + Vector3.Transform(new Vector3(0f, -0.40f * drawS, 0f), armQ);
            var fC = shoulder + Vector3.Transform(new Vector3(0f, -0.56f * drawS, 0f), armQ);
            var hC = shoulder + Vector3.Transform(new Vector3(0f, -0.73f * drawS, 0f), armQ);
            OvalPillar(uC, 0.065f * drawS, 0.065f * drawS, 0.40f * drawS, armQ, shirt);
            _primitiveRenderer!.DrawOrientedBox(eC, new Vector3(0.12f * drawS, 0.09f * drawS, 0.13f * drawS), armQ, skinDark);
            OvalPillar(fC, 0.055f * drawS, 0.055f * drawS, 0.28f * drawS, armQ, skin);
            _primitiveRenderer.DrawOrientedBox(hC, new Vector3(0.12f * drawS, 0.12f * drawS, 0.10f * drawS), armQ, skin);
            if (drip)
                _primitiveRenderer.DrawOrientedBox(hC + Vector3.Up * (-0.08f * drawS),
                    new Vector3(0.036f * drawS, 0.08f * drawS, 0.036f * drawS), rotation, blood);
        }
        DrawArm(leftShoulderPos,  leftArmQ,  drip: true);
        DrawArm(rightShoulderPos, rightArmQ, drip: false);

        // ── Head ──────────────────────────────────────────────────────────────
        // Head center sits at drawS height — child/old people's bodies are lower,
        // but we use drawS (not headS) for the neck/jaw position so the head rests
        // correctly on the (smaller) body.
        // Per body-type oval head proportions (W × H × D) for a human face silhouette
        var (headW, headH, headD) = bodyType switch
        {
            ZombieBodyType.Woman    => (0.27f, 0.46f, 0.25f),  // narrower, Portrait-oval — feminine
            ZombieBodyType.OldMan   => (0.27f, 0.46f, 0.23f),  // gaunt elongated — hollow cheeks
            ZombieBodyType.OldWoman => (0.26f, 0.44f, 0.23f),  // slender, slightly hunched
            ZombieBodyType.Child    => (0.31f, 0.40f, 0.29f),  // round, large forehead — youthful
            _                       => (0.30f, 0.44f, 0.27f),  // standard male oval
        };
        var headCenter = basePos + new Vector3(0f, 1.92f * drawS, 0f);
        // headW/headH/headD were full box sizes; cylinder radius = half that size.
        var headRx = headW * 0.5f * headS;
        var headRz = headD * 0.5f * headS;
        // Oval head — 12-segment elliptical cylinder, same upright rotation as the body.
        _primitiveRenderer.DrawOvalCylinder(headCenter, headRx, headRz, headH * headS, rotation, skin, 12);

        // Neck stub
        var neckCenter = basePos + new Vector3(0f, 1.72f * drawS, 0f);
        _primitiveRenderer.DrawOvalCylinder(neckCenter, 0.065f * headS, 0.060f * headS, 0.18f * drawS, rotation, skin, 8);

        // Blood smear under neck
        _primitiveRenderer.DrawOrientedBox(basePos + new Vector3(0f, 1.68f * drawS, 0.07f * drawS),
            new Vector3(0.12f * drawS, 0.04f * drawS, 0.08f * drawS), rotation, bloodDark);

        // ── Beanie cap — same rotation as head, correct half-radii ───────────
        var capBase = headCenter + Vector3.Up * (headH * headS * 0.38f);
        var capDark = new Color((int)(hairCol.R * 0.70f), (int)(hairCol.G * 0.70f), (int)(hairCol.B * 0.70f));
        // Dome (slightly wider than head)
        _primitiveRenderer.DrawOvalCylinder(capBase, headRx + 0.016f * headS, headRz + 0.010f * headS, 0.13f * headS, rotation, hairCol, 12);
        // Brim ring
        _primitiveRenderer.DrawOvalCylinder(capBase - Vector3.Up * (0.042f * headS), headRx + 0.028f * headS, headRz + 0.018f * headS, 0.042f * headS, rotation, capDark, 12);

        // Ears — placed at head cylinder edge
        _primitiveRenderer.DrawOvalCylinder(headCenter + right * -(headRx + 0.016f * headS), 0.014f * headS, 0.034f * headS, 0.044f * headS, rotation, skin, 8);
        _primitiveRenderer.DrawOvalCylinder(headCenter + right *  (headRx + 0.016f * headS), 0.014f * headS, 0.034f * headS, 0.044f * headS, rotation, skin, 8);

        // ── Face ──────────────────────────────────────────────────────────────
        // Project just past the cylinder's front surface (headRz from center + small offset)
        var faceBase = headCenter + toPlayer * (headRz + 0.04f);

        // Brow ridges — varied per body type
        var browW = bodyType == ZombieBodyType.Woman ? 0.060f : 0.072f;
        var browH = bodyType == ZombieBodyType.Woman ? 0.048f : 0.060f;
        _primitiveRenderer.DrawOrientedBox(faceBase + right * (-0.086f * headS) + Vector3.Up * (0.074f * headS), new Vector3(browW * headS, browH * headS, 0.024f * headS), rotation, skinDark);
        _primitiveRenderer.DrawOrientedBox(faceBase + right * ( 0.086f * headS) + Vector3.Up * (0.074f * headS), new Vector3(browW * headS, browH * headS, 0.024f * headS), rotation, skinDark);

        // Eye sockets (dark shadow — no sclera box to avoid white rectangle edges)
        _primitiveRenderer.DrawOrientedBox(faceBase + right * (-0.086f * headS) + Vector3.Up * (0.060f * headS), new Vector3(0.064f * headS, 0.052f * headS, 0.020f * headS), rotation, skinDark);
        _primitiveRenderer.DrawOrientedBox(faceBase + right * ( 0.086f * headS) + Vector3.Up * (0.060f * headS), new Vector3(0.064f * headS, 0.052f * headS, 0.020f * headS), rotation, skinDark);
        // Iris (body-type specific color) — sits directly in dark socket
        _primitiveRenderer.DrawOrientedBox(faceBase + right * (-0.086f * headS) + Vector3.Up * (0.062f * headS), new Vector3(0.034f * headS, 0.036f * headS, 0.024f * headS), rotation, irisColor);
        _primitiveRenderer.DrawOrientedBox(faceBase + right * ( 0.086f * headS) + Vector3.Up * (0.062f * headS), new Vector3(0.034f * headS, 0.036f * headS, 0.024f * headS), rotation, irisColor);
        // Pupil
        _primitiveRenderer.DrawOrientedBox(faceBase + right * (-0.086f * headS) + Vector3.Up * (0.063f * headS), new Vector3(0.015f * headS, 0.016f * headS, 0.024f * headS), rotation, pupil);
        _primitiveRenderer.DrawOrientedBox(faceBase + right * ( 0.086f * headS) + Vector3.Up * (0.063f * headS), new Vector3(0.015f * headS, 0.016f * headS, 0.024f * headS), rotation, pupil);

        // Nose — bridge (narrow ridge), wide base, and nostrils
        _primitiveRenderer.DrawOrientedBox(faceBase + Vector3.Up * ( 0.020f * headS), new Vector3(0.020f * headS, 0.056f * headS, 0.026f * headS), rotation, skinDark);   // bridge
        _primitiveRenderer.DrawOrientedBox(faceBase + Vector3.Up * (-0.014f * headS), new Vector3(0.052f * headS, 0.024f * headS, 0.034f * headS), rotation, skin);        // nose base
        _primitiveRenderer.DrawOrientedBox(faceBase + right * (-0.019f * headS) + Vector3.Up * (-0.026f * headS), new Vector3(0.014f * headS, 0.013f * headS, 0.013f * headS), rotation, skinDark);  // left nostril
        _primitiveRenderer.DrawOrientedBox(faceBase + right * ( 0.019f * headS) + Vector3.Up * (-0.026f * headS), new Vector3(0.014f * headS, 0.013f * headS, 0.013f * headS), rotation, skinDark);  // right nostril

        // ── Mouth ─────────────────────────────────────────────────────────────
        if (zombie.Variant == ZombieVariant.Screamer)
        {
            var throat = ApplyLight(new Color(30, 2, 2));
            _primitiveRenderer.DrawOrientedBox(faceBase + Vector3.Up * (-0.080f * headS), new Vector3(0.160f * headS, 0.072f * headS, 0.022f * headS), rotation, skinDark);
            _primitiveRenderer.DrawOrientedBox(faceBase + Vector3.Up * (-0.080f * headS), new Vector3(0.138f * headS, 0.058f * headS, 0.024f * headS), rotation, throat);
            _primitiveRenderer.DrawOrientedBox(faceBase + Vector3.Up * (-0.058f * headS), new Vector3(0.102f * headS, 0.014f * headS, 0.022f * headS), rotation, tooth);
            _primitiveRenderer.DrawOrientedBox(faceBase + Vector3.Up * (-0.100f * headS), new Vector3(0.092f * headS, 0.012f * headS, 0.022f * headS), rotation, tooth);
        }
        else
        {
            var upperLip = ApplyLight(new Color(150, 88, 82));
            var lowerLip = ApplyLight(new Color(136, 72, 66));
            _primitiveRenderer.DrawOrientedBox(faceBase + Vector3.Up * (-0.076f * headS), new Vector3(0.098f * headS, 0.018f * headS, 0.022f * headS), rotation, upperLip);   // upper lip
            _primitiveRenderer.DrawOrientedBox(faceBase + Vector3.Up * (-0.094f * headS), new Vector3(0.148f * headS, 0.054f * headS, 0.019f * headS), rotation, skinDark);   // jaw/oral shadow
            _primitiveRenderer.DrawOrientedBox(faceBase + Vector3.Up * (-0.094f * headS), new Vector3(0.128f * headS, 0.040f * headS, 0.021f * headS), rotation, mouthDark);  // oral cavity
            _primitiveRenderer.DrawOrientedBox(faceBase + Vector3.Up * (-0.076f * headS), new Vector3(0.088f * headS, 0.014f * headS, 0.021f * headS), rotation, tooth);      // upper teeth row
            _primitiveRenderer.DrawOrientedBox(faceBase + Vector3.Up * (-0.113f * headS), new Vector3(0.076f * headS, 0.012f * headS, 0.021f * headS), rotation, tooth);      // lower teeth row
            _primitiveRenderer.DrawOrientedBox(faceBase + Vector3.Up * (-0.108f * headS), new Vector3(0.120f * headS, 0.018f * headS, 0.022f * headS), rotation, lowerLip);   // lower lip
            _primitiveRenderer.DrawOrientedBox(faceBase + Vector3.Up * (-0.122f * headS), new Vector3(0.028f * headS, 0.022f * headS, 0.018f * headS), rotation, blood);      // blood smear
            _primitiveRenderer.DrawOrientedBox(faceBase + right * (0.028f * headS) + Vector3.Up * (-0.138f * headS), new Vector3(0.012f * headS, 0.030f * headS, 0.018f * headS), rotation, blood);  // blood drip
        }

        // ── Variant overlays (on top of body) ─────────────────────────────────
        if (zombie.Variant == ZombieVariant.Armoured)
        {
            var armour     = ApplyLight(new Color(68, 72, 80));
            var armourDark = ApplyLight(new Color(44, 48, 56));
            // Chest plate — matches torso width
            _primitiveRenderer.DrawOrientedBox(basePos + new Vector3(0f, 1.24f * drawS, 0.16f * drawS),
                new Vector3(torsoW * drawS, 0.56f * drawS, 0.04f * drawS), hunchRot, armour);
            // Shoulder pads — sit on the shoulders
            _primitiveRenderer.DrawOrientedBox(basePos + right * (-shouldX * drawS) + Vector3.Up * (1.58f * drawS),
                new Vector3(0.18f * drawS, 0.14f * drawS, 0.18f * drawS), rotation, armourDark);
            _primitiveRenderer.DrawOrientedBox(basePos + right * ( shouldX * drawS) + Vector3.Up * (1.58f * drawS),
                new Vector3(0.18f * drawS, 0.14f * drawS, 0.18f * drawS), rotation, armourDark);
            // Forearm guards
            var leftForearmC  = leftShoulderPos  + Vector3.Transform(new Vector3(0f, -0.56f * drawS, 0f), leftArmQ);
            var rightForearmC = rightShoulderPos + Vector3.Transform(new Vector3(0f, -0.56f * drawS, 0f), rightArmQ);
            _primitiveRenderer.DrawOrientedBox(leftForearmC,  new Vector3(0.13f * drawS, 0.30f * drawS, 0.13f * drawS), leftArmQ,  armourDark);
            _primitiveRenderer.DrawOrientedBox(rightForearmC, new Vector3(0.13f * drawS, 0.30f * drawS, 0.13f * drawS), rightArmQ, armourDark);
        }

        if (zombie.Variant == ZombieVariant.Brute)
        {
            var padding = ApplyLight(new Color(60, 54, 44));
            // Extra-wide shoulder padding emphasising the Brute's bulk
            _primitiveRenderer.DrawOrientedBox(basePos + right * (-(shouldX + 0.07f) * drawS) + Vector3.Up * (1.60f * drawS),
                new Vector3(0.16f * drawS, 0.18f * drawS, 0.22f * drawS), rotation, padding);
            _primitiveRenderer.DrawOrientedBox(basePos + right * ( (shouldX + 0.07f) * drawS) + Vector3.Up * (1.60f * drawS),
                new Vector3(0.16f * drawS, 0.18f * drawS, 0.22f * drawS), rotation, padding);
        }
    }

    private bool DrawZombieStaticModel(ZombieEnemy zombie)
    {
        if (_zombieStaticModel is null || _zombieBoneTransforms is null || _zombieAnimatedBoneTransforms is null)
        {
            return false;
        }

        var toPlayer = _player.Position - zombie.Position;
        toPlayer.Y = 0f;
        if (toPlayer.LengthSquared() < 0.0001f)
        {
            toPlayer = Vector3.Forward;
        }
        toPlayer.Normalize();

        var yaw = MathF.Atan2(toPlayer.X, toPlayer.Z);
        var state = zombie.CurrentAnimState;
        var stateTime = zombie.AnimStateTime;

        var stateOffset = Vector3.Zero;
        var statePitch = 0f;

        switch (state)
        {
            case ZombieAnimState.Idle:
                stateOffset.Y += MathF.Sin(stateTime * 1.6f) * 0.003f;
                statePitch = MathF.Sin(stateTime * 0.8f) * 0.018f;
                break;
            case ZombieAnimState.Walk:
                var walkCycle = MathF.Sin(stateTime * 4.4f);
                var walkCycle2 = MathF.Sin(stateTime * 8.8f + 0.6f);
                stateOffset.Y += walkCycle2 * 0.0016f;
                stateOffset += toPlayer * (walkCycle * 0.008f);
                statePitch = -0.028f + walkCycle * 0.02f;
                break;
            case ZombieAnimState.Attack:
                var strikePulse = MathF.Sin(MathHelper.Clamp(stateTime / 0.26f, 0f, 1f) * MathF.PI);
                stateOffset += toPlayer * (0.17f * strikePulse);
                stateOffset.Y += 0.002f * strikePulse;
                statePitch = -0.21f * strikePulse;
                break;
            case ZombieAnimState.Hit:
                var recoil = 1f - MathHelper.Clamp(stateTime / 0.22f, 0f, 1f);
                stateOffset -= toPlayer * (0.15f * recoil);
                stateOffset.Y += 0.001f * recoil;
                statePitch = 0.24f * recoil;
                break;
            case ZombieAnimState.Death:
                var fall = MathHelper.Clamp(stateTime / 0.58f, 0f, 1f);
                stateOffset.Y -= 0.86f * fall;
                statePitch = MathHelper.Lerp(0f, -MathHelper.PiOver2 * 0.94f, fall);
                break;
        }

        // MathF.Pi flips the model 180° — the Blender character naturally faces
        // +Y (game -Z) which is away from the player; adding Pi corrects this so
        // the face (nose/eyes/mouth) points toward the player and the back (hair)
        // is correctly behind the zombie.
        var worldBase =
            Matrix.CreateScale(_zombieModelScale) *
            Matrix.CreateRotationX(statePitch) *
            Matrix.CreateRotationY(yaw + MathHelper.Pi) *
            Matrix.CreateTranslation(zombie.Position + new Vector3(0f, 0.02f - (_zombieModelMinY * _zombieModelScale) + _zombieGroundOffset, 0f) + stateOffset);

        var view = _player.BuildViewMatrix();
        var projection = Matrix.CreatePerspectiveFieldOfView(
            MathHelper.ToRadians(_cameraFovDegrees),
            GraphicsDevice.Viewport.AspectRatio,
            0.05f,
            100f);

        BuildZombieAnimatedBoneTransforms(state, stateTime, _zombieAnimatedBoneTransforms, _zombieBoneTransforms);

        // Compute skin matrices = inverseBind[i] × animatedAbsolute[i].
        // At bind pose these are all Identity; during animation they rotate each vertex
        // about its bone's rest-pose pivot — the standard XNA skinning formula.
        if (_zombieInverseBindPose is not null && _zombieSkinTransforms is not null)
        {
            for (var i = 0; i < _zombieAnimatedBoneTransforms!.Length; i++)
            {
                _zombieSkinTransforms[i] = _zombieInverseBindPose[i] * _zombieAnimatedBoneTransforms[i];
            }
        }

        var lightScale = MathHelper.Clamp(_lightFlicker, 0.4f, 1.15f);
        var diffuse = zombie.IsStaggered ? new Vector3(0.86f, 0.90f, 0.78f) : new Vector3(0.74f, 0.78f, 0.70f);
        if (state == ZombieAnimState.Death)
        {
            diffuse *= 0.78f;
        }
        diffuse *= lightScale;

        var wetnessSpec = MathHelper.Lerp(0.05f, 0.72f, _zombieWetness);
        var wetnessPower = MathHelper.Lerp(8f, 96f, _zombieWetness);

        foreach (var mesh in _zombieStaticModel.Meshes)
        {
            var meshWorld = _zombieAnimatedBoneTransforms[mesh.ParentBone.Index] * worldBase;

            foreach (var effect in mesh.Effects)
            {
                if (effect is BasicEffect basic)
                {
                    basic.World = meshWorld;
                    basic.View = view;
                    basic.Projection = projection;
                    if (basic.Texture is not null)
                    {
                        basic.TextureEnabled = true;
                    }
                    var useFallbackColor = !_zombieUseSourceMaterials && !_zombieTextureLooksValid;
                    if (useFallbackColor)
                    {
                        var fallbackColor = GetZombieFallbackMaterialColor(mesh.Name, effectIndex: 0, zombie.IsStaggered);
                        if (basic.Texture is not null)
                        {
                            basic.TextureEnabled = false;
                        }
                        basic.EnableDefaultLighting();
                        basic.PreferPerPixelLighting = true;
                        basic.DiffuseColor = fallbackColor;
                        basic.SpecularColor = new Vector3(wetnessSpec);
                        basic.SpecularPower = wetnessPower;
                        basic.Alpha = 1f;
                    }
                    else
                    {
                        // Preserve imported material setup from Blender-generated model as much as possible.
                        basic.LightingEnabled = true;
                        basic.AmbientLightColor = new Vector3(0.45f, 0.45f, 0.45f);
                        basic.DirectionalLight0.Enabled = true;
                        basic.DirectionalLight0.Direction = Vector3.Normalize(new Vector3(-0.6f, -1.0f, -0.35f));
                        basic.DirectionalLight0.DiffuseColor = new Vector3(0.92f, 0.92f, 0.92f);
                        basic.SpecularColor = new Vector3(wetnessSpec);
                        basic.SpecularPower = wetnessPower;
                    }

                    continue;
                }

                if (effect is SkinnedEffect skinned)
                {
                    // skinTransforms = inverseBind × animated; at rest = Identity so vertices
                    // stay in model space.  meshWorld (same as BasicEffect) then applies the
                    // armature's coordinate-system correction (Blender Z-up → Y-up) plus the
                    // zombie's world position/scale — both paths are now consistent.
                    skinned.SetBoneTransforms(_zombieSkinTransforms ?? _zombieAnimatedBoneTransforms);
                    skinned.World = meshWorld;
                    skinned.View = view;
                    skinned.Projection = projection;

                    var useFallbackColor = !_zombieUseSourceMaterials && !_zombieTextureLooksValid;
                    if (useFallbackColor)
                    {
                        var fallbackColor = GetZombieFallbackMaterialColor(mesh.Name, effectIndex: 0, zombie.IsStaggered);
                        skinned.Texture = null;
                        skinned.EnableDefaultLighting();
                        skinned.DiffuseColor = fallbackColor;
                        skinned.SpecularColor = new Vector3(wetnessSpec);
                        skinned.SpecularPower = wetnessPower;
                        skinned.Alpha = 1f;
                    }
                    else
                    {
                        // Keep imported skinned material values; only enforce transform and readable ambient.
                        skinned.AmbientLightColor = new Vector3(0.45f, 0.45f, 0.45f);
                        skinned.SpecularColor = new Vector3(wetnessSpec);
                        skinned.SpecularPower = wetnessPower;
                    }

                    continue;
                }

                if (effect.Parameters["World"] is not null)
                {
                    effect.Parameters["World"]?.SetValue(meshWorld);
                }
                if (effect.Parameters["View"] is not null)
                {
                    effect.Parameters["View"]?.SetValue(view);
                }
                if (effect.Parameters["Projection"] is not null)
                {
                    effect.Parameters["Projection"]?.SetValue(projection);
                }
            }

            mesh.Draw();
        }

        // Render generated zombie exactly as authored; no synthetic face overlay.

        return true;
    }

    private void CacheZombieBoneIndices(Model model)
    {
        _zombieBoneIndices.Clear();
        for (var i = 0; i < model.Bones.Count; i++)
        {
            var name = model.Bones[i].Name;
            if (!_zombieBoneIndices.ContainsKey(name))
            {
                _zombieBoneIndices[name] = i;
            }
        }
    }

    private (bool HasBlendSkinning, bool ForcedSkinnedEffects) TryPromoteGeneratedModelToSkinnedEffects(Model model)
    {
        var hasBlendSkinning = false;
        var hasSkinnedEffectAlready = false;

        foreach (var mesh in model.Meshes)
        {
            foreach (var part in mesh.MeshParts)
            {
                var declaration = part.VertexBuffer?.VertexDeclaration;
                if (declaration is null)
                {
                    continue;
                }

                var hasBlendIndices = false;
                var hasBlendWeights = false;
                foreach (var e in declaration.GetVertexElements())
                {
                    if (e.VertexElementUsage == VertexElementUsage.BlendIndices)
                    {
                        hasBlendIndices = true;
                    }
                    else if (e.VertexElementUsage == VertexElementUsage.BlendWeight)
                    {
                        hasBlendWeights = true;
                    }
                }

                if (hasBlendIndices && hasBlendWeights)
                {
                    hasBlendSkinning = true;
                }

                if (part.Effect is SkinnedEffect)
                {
                    hasSkinnedEffectAlready = true;
                }
            }
        }

        if (!hasBlendSkinning || hasSkinnedEffectAlready)
        {
            return (hasBlendSkinning, false);
        }

        foreach (var mesh in model.Meshes)
        {
            foreach (var part in mesh.MeshParts)
            {
                var declaration = part.VertexBuffer?.VertexDeclaration;
                if (declaration is null)
                {
                    continue;
                }

                var hasBlendIndices = false;
                var hasBlendWeights = false;
                foreach (var e in declaration.GetVertexElements())
                {
                    if (e.VertexElementUsage == VertexElementUsage.BlendIndices)
                    {
                        hasBlendIndices = true;
                    }
                    else if (e.VertexElementUsage == VertexElementUsage.BlendWeight)
                    {
                        hasBlendWeights = true;
                    }
                }

                if (!hasBlendIndices || !hasBlendWeights)
                {
                    continue;
                }

                var skinned = new SkinnedEffect(GraphicsDevice)
                {
                    WeightsPerVertex = 4,
                    PreferPerPixelLighting = true,
                    AmbientLightColor = new Vector3(0.45f, 0.45f, 0.45f),
                    SpecularPower = 24f
                };

                if (part.Effect is BasicEffect basic)
                {
                    skinned.Texture = basic.Texture;
                    skinned.DiffuseColor = basic.DiffuseColor;
                    skinned.Alpha = basic.Alpha;
                }

                part.Effect = skinned;
            }
        }

        return (hasBlendSkinning, true);
    }

    private void BuildZombieAnimatedBoneTransforms(ZombieAnimState state, float stateTime, Matrix[] animated, Matrix[] absoluteScratch)
    {
        if (_zombieStaticModel is null)
        {
            return;
        }

        var count = _zombieStaticModel.Bones.Count;
        var local = new Matrix[count];
        for (var i = 0; i < count; i++)
        {
            local[i] = _zombieStaticModel.Bones[i].Transform;
        }

        void RotateX(float radians, params string[] aliases)
        {
            if (TryGetZombieBoneIndex(out var idx, aliases))
            {
                local[idx] = Matrix.CreateRotationX(radians) * local[idx];
            }
        }

        void RotateZ(float radians, params string[] aliases)
        {
            if (TryGetZombieBoneIndex(out var idx, aliases))
            {
                local[idx] = Matrix.CreateRotationZ(radians) * local[idx];
            }
        }

        void RotateY(float radians, params string[] aliases)
        {
            if (TryGetZombieBoneIndex(out var idx, aliases))
            {
                local[idx] = Matrix.CreateRotationY(radians) * local[idx];
            }
        }

        var t = stateTime;
        var walk = MathF.Sin(t * 6.2f);
        var walk2 = MathF.Sin(t * 12.4f + 0.8f);

        switch (state)
        {
            case ZombieAnimState.Walk:
                // Hands hang still. Legs only.
                RotateY( 0.42f * walk, "Thigh_L", "LeftUpLeg",  "mixamorig:LeftUpLeg",  "upleg_l");
                RotateY(-0.42f * walk, "Thigh_R", "RightUpLeg", "mixamorig:RightUpLeg", "upleg_r");
                break;
            case ZombieAnimState.Attack:
                var strike = MathF.Sin(MathHelper.Clamp(t / 0.26f, 0f, 1f) * MathF.PI);
                RotateZ(0.85f * strike,  "UpperArm_L", "LeftArm", "mixamorig:LeftArm", "arm_l");
                RotateZ(0.76f * strike,  "UpperArm_R", "RightArm", "mixamorig:RightArm", "arm_r");
                RotateZ(0.42f * strike,  "LowerArm_L", "LeftForeArm", "mixamorig:LeftForeArm", "forearm_l");
                RotateZ(0.35f * strike,  "LowerArm_R", "RightForeArm", "mixamorig:RightForeArm", "forearm_r");
                RotateX(-0.26f * strike, "Spine2", "Spine1", "mixamorig:Spine1", "mixamorig:Spine2");
                break;
            case ZombieAnimState.Hit:
                var recoil = 1f - MathHelper.Clamp(t / 0.22f, 0f, 1f);
                RotateX(-0.22f * recoil, "Spine", "mixamorig:Spine");
                RotateX(-0.27f * recoil, "Spine2", "Spine1", "mixamorig:Spine1", "mixamorig:Spine2");
                RotateX(0.16f * recoil,  "Head", "mixamorig:Head");
                RotateX(-0.24f * recoil, "UpperArm_L", "LeftArm", "mixamorig:LeftArm", "arm_l");
                RotateX(0.24f * recoil,  "UpperArm_R", "RightArm", "mixamorig:RightArm", "arm_r");
                break;
            case ZombieAnimState.Death:
                var fall = MathHelper.Clamp(t / 0.58f, 0f, 1f);
                RotateX(0.44f * fall,  "Spine", "mixamorig:Spine");
                RotateX(0.56f * fall,  "Spine2", "Spine1", "mixamorig:Spine1", "mixamorig:Spine2");
                RotateX(-0.32f * fall, "Head", "mixamorig:Head");
                RotateZ(-0.52f * fall, "UpperArm_L", "LeftArm", "mixamorig:LeftArm", "arm_l");
                RotateZ(-0.45f * fall, "UpperArm_R", "RightArm", "mixamorig:RightArm", "arm_r");
                break;
            default:
                // Idle: tiny breathing motion (spine is Y-axis after conversion — use RotateX).
                var breathe = MathF.Sin(t * 1.7f) * 0.03f;
                RotateX(breathe,       "Spine", "mixamorig:Spine");
                RotateX(breathe * 0.7f, "Spine2", "Spine1", "mixamorig:Spine1", "mixamorig:Spine2");
                break;
        }

        for (var i = 0; i < count; i++)
        {
            var parent = _zombieStaticModel.Bones[i].Parent;
            if (parent is null)
            {
                absoluteScratch[i] = local[i];
            }
            else
            {
                absoluteScratch[i] = local[i] * absoluteScratch[parent.Index];
            }
        }

        Array.Copy(absoluteScratch, animated, count);
    }

    private void DrawZombieFaceAccents(Matrix worldBase, Vector3 toPlayer, ZombieAnimState state, Matrix[] animatedBoneTransforms)
    {
        if (_primitiveRenderer is null || !_zombieModelSource.Contains("Characters/Generated", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        Matrix headWorld;
        if (TryGetZombieHeadBoneIndex(out var headIdx))
        {
            headWorld = animatedBoneTransforms[headIdx] * worldBase;
        }
        else
        {
            headWorld = worldBase;
        }

        // Keep accents attached to the model head in local space; this avoids drifting toward the camera.
        var forward = new Vector3(headWorld.Forward.X, 0f, headWorld.Forward.Z);
        if (forward.LengthSquared() < 0.0001f)
        {
            forward = new Vector3(worldBase.Forward.X, 0f, worldBase.Forward.Z);
        }
        if (forward.LengthSquared() < 0.0001f)
        {
            forward = new Vector3(toPlayer.X, 0f, toPlayer.Z);
        }
        forward = Vector3.Normalize(forward);
        var right = Vector3.Normalize(Vector3.Cross(Vector3.Up, forward));
        var basis = Matrix.CreateWorld(Vector3.Zero, forward, Vector3.Up);
        var q = Quaternion.CreateFromRotationMatrix(basis);

        Vector3 HeadPoint(float x, float y, float z)
            => Vector3.Transform(new Vector3(x, y, z), headWorld);

        var eyeColor = state == ZombieAnimState.Hit ? new Color(180, 60, 60) : new Color(60, 20, 20);
        _primitiveRenderer.DrawOrientedBox(HeadPoint(-0.055f, 0.03f, 0.006f), new Vector3(0.03f, 0.025f, 0.02f), q, ApplyLight(eyeColor));
        _primitiveRenderer.DrawOrientedBox(HeadPoint(0.055f, 0.03f, 0.006f), new Vector3(0.03f, 0.025f, 0.02f), q, ApplyLight(eyeColor));
        _primitiveRenderer.DrawOrientedBox(HeadPoint(0f, -0.01f, 0.008f), new Vector3(0.02f, 0.028f, 0.02f), q, ApplyLight(new Color(90, 95, 75)));
        _primitiveRenderer.DrawOrientedBox(HeadPoint(0f, -0.065f, 0.007f), new Vector3(0.09f, 0.02f, 0.02f), q, ApplyLight(new Color(95, 30, 30)));
        _primitiveRenderer.DrawOrientedBox(HeadPoint(0f, 0.11f, 0f), new Vector3(0.19f, 0.03f, 0.16f), q, ApplyLight(new Color(45, 30, 20)));
    }

    private bool TryGetZombieHeadBoneIndex(out int index)
    {
        if (TryGetZombieBoneIndex(out index, "Head", "mixamorig:Head"))
        {
            return true;
        }

        foreach (var kv in _zombieBoneIndices)
        {
            var key = kv.Key.ToLowerInvariant();
            var isLikelyHead =
                key.EndsWith(":head", StringComparison.Ordinal) ||
                key.EndsWith("_head", StringComparison.Ordinal) ||
                key.Equals("head", StringComparison.Ordinal);

            if (isLikelyHead)
            {
                index = kv.Value;
                return true;
            }
        }

        foreach (var kv in _zombieBoneIndices)
        {
            var key = kv.Key.ToLowerInvariant();
            if (key.Contains("head") && !key.Contains("end") && !key.Contains("top"))
            {
                index = kv.Value;
                return true;
            }
        }

        index = -1;
        return false;
    }

    private bool TryGetZombieBoneIndex(out int index, params string[] aliases)
    {
        foreach (var alias in aliases)
        {
            if (_zombieBoneIndices.TryGetValue(alias, out index))
            {
                return true;
            }
        }

        foreach (var kv in _zombieBoneIndices)
        {
            var key = kv.Key.ToLowerInvariant();
            foreach (var alias in aliases)
            {
                var a = alias.ToLowerInvariant();
                if (key.Contains(a))
                {
                    index = kv.Value;
                    return true;
                }
            }
        }

        index = -1;
        return false;
    }

    private void TryResolvePunchHit()
    {
        // Hit once during an impact window so early punches do not get skipped by timing.
        var inHitWindow = _attackBlend >= 0.62f && _attackBlend <= 1f;
        if (!inHitWindow || _punchHitProcessed)
        {
            _previousAttackBlend = _attackBlend;
            return;
        }

        var weapon = _inventory.CurrentWeapon;
        var hits = _zombieManager.TryApplyPunchCone(
            _player.Position + new Vector3(0f, 1.1f, 0f),   // shoulder/fist height
            _player.Forward,
            range: weapon.Range,
            halfAngleCos: MathF.Cos(MathHelper.ToRadians(weapon.HalfAngleDeg)),
            damage: weapon.Damage,
            isFistAttack: weapon.Id == "fists");

        // Tiny visual feedback: brief stronger flicker when a hit lands.
        if (hits > 0)
        {
            _lightFlicker = MathF.Min(1.05f, _lightFlicker + 0.08f);

            // Alternate between metal (hit_one) and blunt (hit_two) on every hit.
            // Metal weapons prefer hit_one; bat prefers hit_two; fists split evenly.
            SoundEffect? sfxToPlay;
            if (weapon.Id == "baseball_bat")
                sfxToPlay = _nextHitUseOne ? _sfxHitTwo : _sfxHitOne;
            else if (weapon.Id is "crowbar" or "fire_axe")
                sfxToPlay = _nextHitUseOne ? _sfxHitOne : _sfxHitTwo;
            else
                sfxToPlay = _nextHitUseOne ? _sfxHitOne : _sfxHitTwo;

            sfxToPlay?.Play(volume: 0.75f, pitch: 0f, pan: 0f);
            _nextHitUseOne = !_nextHitUseOne;
        }

        _punchHitProcessed = true;

        _previousAttackBlend = _attackBlend;
    }

    private void ApplyZombieDamage()
    {
        var (incoming, knockback) = _zombieManager.ConsumeIncomingDamage(_player.Position);
        if (incoming > 0f)
        {
            var damageMultiplier = MathHelper.Lerp(1f, 0.35f, _blockBlend);
            var applied = incoming * damageMultiplier;
            _playerHealth = MathF.Max(0f, _playerHealth - applied);

            if (_playerHealth <= 0f)
            {
                RespawnPlayer();
            }
        }

        if (knockback != Vector3.Zero)
        {
            var pushed = _physicsWorld.ConstrainPlayerToRoom(_player.Position + knockback * 0.15f);
            _physicsWorld.SetPlayerPosition(pushed);
            _player.SetPosition(pushed);
        }
    }

    private void RespawnPlayer()
    {
        _playerHealth = 100f;
        _doorState.ResetClosed();
        _doorState.SetLocked(_roomManager.CurrentRoom.Door?.IsLocked ?? false);
        _player.Spawn(_roomManager.CurrentRoom.PlayerSpawnPoint);
        _physicsWorld.ConfigureRoom(_roomManager.CurrentRoom, _doorState.IsOpen, _player.Position);
        _player.SetPosition(_physicsWorld.GetPlayerPosition());
        _zombieManager.LoadForRoom(_roomManager.CurrentRoom);
        _zombieManager.SetTableObstacles(BuildRoomObstacles(_roomManager.CurrentRoom));
    }

    private void DrawRoomShell(RoomDefinition room)
    {
        if (_primitiveRenderer is null)
        {
            return;
        }

        // Per-room colour palette
        Color floorColor, wallColor, wallDarkColor, roofColor, skyColor, frameColor, sillColor;
        if (room.Id == "room_002")
        {
            // Maintenance Hall — grimy industrial concrete + cold steel ceiling
            floorColor    = ApplyLight(new Color( 68,  64,  58));
            wallColor     = ApplyLight(new Color( 90,  98,  92));
            wallDarkColor = ApplyLight(new Color( 62,  68,  64));
            roofColor     = ApplyLight(new Color( 52,  54,  62));
            skyColor      = new Color( 80, 100, 120);
            frameColor    = ApplyLight(new Color( 72,  72,  78));
            sillColor     = ApplyLight(new Color( 54,  54,  60));
        }
        else
        {
            // Security Office — warm aged plaster, dusty tiles (default)
            floorColor    = ApplyLight(new Color(195, 188, 168));
            wallColor     = ApplyLight(new Color(155, 138, 105));
            wallDarkColor = ApplyLight(new Color(118, 104,  78));
            roofColor     = ApplyLight(new Color(162, 158, 145));
            skyColor      = new Color(130, 185, 255);
            frameColor    = ApplyLight(new Color(178, 150, 122));
            sillColor     = ApplyLight(new Color(120, 102,  84));
        }

        var center = room.Bounds.Center;
        var size = room.Bounds.Size;

        var halfW = size.X * 0.5f;
        var halfH = size.Y * 0.5f;
        var halfD = size.Z * 0.5f;
        var wallThickness = 0.2f;

        var minY = center.Y - halfH;
        var maxY = center.Y + halfH;

        // Floor and roof.
        _primitiveRenderer.DrawBox(new Vector3(center.X, minY + 0.05f, center.Z), new Vector3(size.X, 0.1f, size.Z), floorColor);
        _primitiveRenderer.DrawBox(new Vector3(center.X, maxY - 0.05f, center.Z), new Vector3(size.X, 0.1f, size.Z), roofColor);

        // Left wall.
        _primitiveRenderer.DrawBox(new Vector3(center.X - halfW + wallThickness * 0.5f, center.Y, center.Z), new Vector3(wallThickness, size.Y, size.Z), wallColor);

        // Right wall.
        _primitiveRenderer.DrawBox(new Vector3(center.X + halfW - wallThickness * 0.5f, center.Y, center.Z), new Vector3(wallThickness, size.Y, size.Z), wallColor);

        // Front wall with optional door opening.
        if (room.Door is null)
        {
            _primitiveRenderer.DrawBox(new Vector3(center.X, center.Y, center.Z - halfD + wallThickness * 0.5f), new Vector3(size.X, size.Y, wallThickness), wallColor);
        }
        else
        {
            var doorLeft = room.Door.Position.X - room.Door.Size.X * 0.5f;
            var doorRight = room.Door.Position.X + room.Door.Size.X * 0.5f;
            var doorTop = room.Door.Position.Y + room.Door.Size.Y * 0.5f;

            var leftWidth = doorLeft - (center.X - halfW);
            if (leftWidth > 0.05f)
            {
                _primitiveRenderer.DrawBox(
                    new Vector3(center.X - halfW + leftWidth * 0.5f, center.Y, center.Z - halfD + wallThickness * 0.5f),
                    new Vector3(leftWidth, size.Y, wallThickness),
                    wallColor);
            }

            var rightWidth = (center.X + halfW) - doorRight;
            if (rightWidth > 0.05f)
            {
                _primitiveRenderer.DrawBox(
                    new Vector3(doorRight + rightWidth * 0.5f, center.Y, center.Z - halfD + wallThickness * 0.5f),
                    new Vector3(rightWidth, size.Y, wallThickness),
                    wallColor);
            }

            var topHeight = maxY - doorTop;
            if (topHeight > 0.05f)
            {
                _primitiveRenderer.DrawBox(
                    new Vector3(room.Door.Position.X, doorTop + topHeight * 0.5f, center.Z - halfD + wallThickness * 0.5f),
                    new Vector3(room.Door.Size.X, topHeight, wallThickness),
                    wallColor);
            }
        }

        // Back wall with two windows and visible sky outside.
        var windowWidth = 2.2f;
        var windowHeight = 1.2f;
        var windowCenterY = 1.65f;
        var window1CenterX = center.X - 2.2f;
        var window2CenterX = center.X + 2.2f;
        var winBottom = windowCenterY - windowHeight * 0.5f;
        var winTop = windowCenterY + windowHeight * 0.5f;

        var bottomBand = winBottom - minY;
        if (bottomBand > 0.05f)
        {
            _primitiveRenderer.DrawBox(
                new Vector3(center.X, minY + bottomBand * 0.5f, center.Z + halfD - wallThickness * 0.5f),
                new Vector3(size.X, bottomBand, wallThickness),
                wallColor);
        }

        var topBand = maxY - winTop;
        if (topBand > 0.05f)
        {
            _primitiveRenderer.DrawBox(
                new Vector3(center.X, winTop + topBand * 0.5f, center.Z + halfD - wallThickness * 0.5f),
                new Vector3(size.X, topBand, wallThickness),
                wallColor);
        }

        var wallLeft = center.X - halfW;
        var wallRight = center.X + halfW;
        var w1Left = window1CenterX - windowWidth * 0.5f;
        var w1Right = window1CenterX + windowWidth * 0.5f;
        var w2Left = window2CenterX - windowWidth * 0.5f;
        var w2Right = window2CenterX + windowWidth * 0.5f;

        var leftStrip = w1Left - wallLeft;
        if (leftStrip > 0.05f)
        {
            _primitiveRenderer.DrawBox(
                new Vector3(wallLeft + leftStrip * 0.5f, windowCenterY, center.Z + halfD - wallThickness * 0.5f),
                new Vector3(leftStrip, windowHeight, wallThickness),
                wallColor);
        }

        var middleStrip = w2Left - w1Right;
        if (middleStrip > 0.05f)
        {
            _primitiveRenderer.DrawBox(
                new Vector3(w1Right + middleStrip * 0.5f, windowCenterY, center.Z + halfD - wallThickness * 0.5f),
                new Vector3(middleStrip, windowHeight, wallThickness),
                wallColor);
        }

        var rightStrip = wallRight - w2Right;
        if (rightStrip > 0.05f)
        {
            _primitiveRenderer.DrawBox(
                new Vector3(w2Right + rightStrip * 0.5f, windowCenterY, center.Z + halfD - wallThickness * 0.5f),
                new Vector3(rightStrip, windowHeight, wallThickness),
                wallColor);
        }

        // Sky panels just outside the window openings.
        _primitiveRenderer.DrawBox(
            new Vector3(window1CenterX, windowCenterY, center.Z + halfD + 0.3f),
            new Vector3(windowWidth, windowHeight, 0.05f),
            skyColor);
        _primitiveRenderer.DrawBox(
            new Vector3(window2CenterX, windowCenterY, center.Z + halfD + 0.3f),
            new Vector3(windowWidth, windowHeight, 0.05f),
            skyColor);

        DrawWindowTrim(window1CenterX, windowCenterY, windowWidth, windowHeight, center.Z + halfD - wallThickness * 0.4f, frameColor, sillColor);
        DrawWindowTrim(window2CenterX, windowCenterY, windowWidth, windowHeight, center.Z + halfD - wallThickness * 0.4f, frameColor, sillColor);

        DrawBrickPattern(room, wallDarkColor);
        DrawCreepyWallDetails(room);

        // Edge trim strips — colours match the room palette.
        var floorTrimCol = room.Id == "room_002" ? ApplyLight(new Color( 58,  56,  52)) : ApplyLight(new Color(168, 168, 168));
        var ceilTrimCol  = room.Id == "room_002" ? ApplyLight(new Color( 38,  40,  46)) : ApplyLight(new Color(108, 108, 114));
        var wallEdgeCol  = room.Id == "room_002" ? ApplyLight(new Color( 48,  58,  52)) : ApplyLight(new Color( 85,  50,  35));
        _primitiveRenderer.DrawBox(new Vector3(center.X, minY + 0.03f, center.Z), new Vector3(size.X * 0.92f, 0.06f, size.Z * 0.92f), floorTrimCol);
        _primitiveRenderer.DrawBox(new Vector3(center.X, maxY - 0.12f, center.Z), new Vector3(size.X, 0.05f, size.Z), ceilTrimCol);
        _primitiveRenderer.DrawBox(new Vector3(center.X - halfW + 0.18f, center.Y, center.Z), new Vector3(0.1f, size.Y, size.Z), wallEdgeCol);
        _primitiveRenderer.DrawBox(new Vector3(center.X + halfW - 0.18f, center.Y, center.Z), new Vector3(0.1f, size.Y, size.Z), wallEdgeCol);
    }

    /// <summary>Returns XZ footprints of tables/desks so zombies can be pushed clear of them.</summary>
    private static List<(Vector3 Center, float HalfX, float HalfZ)> BuildRoomObstacles(RoomDefinition room)
    {
        var obs   = new List<(Vector3, float, float)>();
        var cx    = room.Bounds.Center.X;
        var cz    = room.Bounds.Center.Z;
        var halfW = room.Bounds.Size.X * 0.5f;
        var halfD = room.Bounds.Size.Z * 0.5f;

        if (room.Id == "room_002")
        {
            // Four metal corner tables (same geometry as DrawCornerTable: 1.20 × 0.80)
            obs.Add((new Vector3(cx - halfW + 0.80f, 0f, cz - halfD + 0.60f), 0.60f, 0.40f));
            obs.Add((new Vector3(cx + halfW - 0.80f, 0f, cz - halfD + 0.60f), 0.60f, 0.40f));
            obs.Add((new Vector3(cx - halfW + 0.80f, 0f, cz + halfD - 0.60f), 0.60f, 0.40f));
            obs.Add((new Vector3(cx + halfW - 0.80f, 0f, cz + halfD - 0.60f), 0.60f, 0.40f));
            // Crate stack
            obs.Add((new Vector3(cx + halfW - 1.85f, 0f, cz - halfD + 0.92f), 0.30f, 0.30f));
        }
        else if (room.Id == "room_003")
        {
            // Central changing bench
            obs.Add((new Vector3(cx, 0f, cz), 1.50f, 0.25f));
        }
        else if (room.Id == "room_004")
        {
            // Left and right console desks (width 2.4, depth 0.85)
            obs.Add((new Vector3(cx - 2.6f, 0f, cz - halfD + 0.70f), 1.20f, 0.43f));
            obs.Add((new Vector3(cx + 2.6f, 0f, cz - halfD + 0.70f), 1.20f, 0.43f));
        }
        else if (room.Id == "room_001")
        {
            // Security Office: four wood corner tables
            obs.Add((new Vector3(cx - halfW + 0.80f, 0f, cz - halfD + 0.60f), 0.60f, 0.40f));
            obs.Add((new Vector3(cx + halfW - 0.80f, 0f, cz - halfD + 0.60f), 0.60f, 0.40f));
            obs.Add((new Vector3(cx - halfW + 0.80f, 0f, cz + halfD - 0.60f), 0.60f, 0.40f));
            obs.Add((new Vector3(cx + halfW - 0.80f, 0f, cz + halfD - 0.60f), 0.60f, 0.40f));
        }
        // rooms 005, 006 and any future rooms: no table obstacles

        return obs;
    }

    private void DrawRoomDecor(RoomDefinition room)
    {
        if (_primitiveRenderer is null) return;

        var cx    = room.Bounds.Center.X;
        var cz    = room.Bounds.Center.Z;
        var halfW = room.Bounds.Size.X * 0.5f;
        var halfD = room.Bounds.Size.Z * 0.5f;

        if (room.Id == "room_002")
        {
            // Lobby Corridor — metal corner tables + stacked crates
            var metalSurf = ApplyLight(new Color( 72,  76,  80));
            var metalLeg  = ApplyLight(new Color( 48,  50,  56));
            var crateCol  = ApplyLight(new Color( 88,  78,  58));
            var crateDark = ApplyLight(new Color( 60,  52,  38));
            DrawCornerTable(new Vector3(cx - halfW + 0.80f, 0f, cz - halfD + 0.60f), metalSurf, metalLeg);
            DrawCornerTable(new Vector3(cx + halfW - 0.80f, 0f, cz - halfD + 0.60f), metalSurf, metalLeg);
            DrawCornerTable(new Vector3(cx - halfW + 0.80f, 0f, cz + halfD - 0.60f), metalSurf, metalLeg);
            DrawCornerTable(new Vector3(cx + halfW - 0.80f, 0f, cz + halfD - 0.60f), metalSurf, metalLeg);
            // Stacked crates near the right-front corner
            _primitiveRenderer.DrawBox(new Vector3(cx + halfW - 1.85f, 0.28f, cz - halfD + 0.92f), new Vector3(0.56f, 0.56f, 0.56f), crateCol);
            _primitiveRenderer.DrawBox(new Vector3(cx + halfW - 1.85f, 0.84f, cz - halfD + 0.92f), new Vector3(0.52f, 0.48f, 0.50f), crateCol);
            _primitiveRenderer.DrawBox(new Vector3(cx + halfW - 1.85f, 0.28f, cz - halfD + 0.92f), new Vector3(0.04f, 0.56f, 0.56f), crateDark);
            _primitiveRenderer.DrawBox(new Vector3(cx + halfW - 1.85f, 0.28f, cz - halfD + 0.92f), new Vector3(0.56f, 0.04f, 0.56f), crateDark);
        }
        else if (room.Id == "room_003")
        {
            // Staff Locker Room — rows of metal lockers along left and right walls
            var lockerBody   = ApplyLight(new Color(55, 65, 70));
            var lockerHandle = ApplyLight(new Color(160, 140, 80));
            var lockerDark   = ApplyLight(new Color(35, 42, 46));
            // Left wall bank (3 lockers)
            for (var i = 0; i < 3; i++)
            {
                var lz = cz + halfD - 1.8f - i * 1.4f;
                _primitiveRenderer.DrawBox(new Vector3(cx - halfW + 0.28f, 1.05f, lz), new Vector3(0.52f, 2.1f, 1.1f), lockerBody);
                _primitiveRenderer.DrawBox(new Vector3(cx - halfW + 0.04f, 1.05f, lz), new Vector3(0.06f, 1.95f, 1.05f), lockerDark); // depth shadow
                _primitiveRenderer.DrawBox(new Vector3(cx - halfW + 0.56f, 1.05f, lz + 0.28f), new Vector3(0.06f, 0.22f, 0.06f), lockerHandle);
                _primitiveRenderer.DrawBox(new Vector3(cx - halfW + 0.56f, 1.05f, lz - 0.28f), new Vector3(0.06f, 0.22f, 0.06f), lockerHandle);
            }
            // Right wall bank (3 lockers)
            for (var i = 0; i < 3; i++)
            {
                var lz = cz + halfD - 1.8f - i * 1.4f;
                _primitiveRenderer.DrawBox(new Vector3(cx + halfW - 0.28f, 1.05f, lz), new Vector3(0.52f, 2.1f, 1.1f), lockerBody);
                _primitiveRenderer.DrawBox(new Vector3(cx + halfW - 0.04f, 1.05f, lz), new Vector3(0.06f, 1.95f, 1.05f), lockerDark);
                _primitiveRenderer.DrawBox(new Vector3(cx + halfW - 0.56f, 1.05f, lz + 0.28f), new Vector3(0.06f, 0.22f, 0.06f), lockerHandle);
                _primitiveRenderer.DrawBox(new Vector3(cx + halfW - 0.56f, 1.05f, lz - 0.28f), new Vector3(0.06f, 0.22f, 0.06f), lockerHandle);
            }
            // Central changing bench
            var benchCol = ApplyLight(new Color(62, 50, 38));
            _primitiveRenderer.DrawBox(new Vector3(cx, 0.44f, cz), new Vector3(3.0f, 0.88f, 0.50f), benchCol);
        }
        else if (room.Id == "room_004")
        {
            // Monitor Room — two console desks with glowing screens + server racks
            var deskSurf    = ApplyLight(new Color(40,  42,  50));
            var deskLeg     = ApplyLight(new Color(28,  30,  34));
            var screenGlow  = ApplyLight(new Color(30,  90, 200));
            var rackBody    = ApplyLight(new Color(36,  36,  38));
            var rackDetail  = ApplyLight(new Color(55,  55,  58));
            // Left console desk
            _primitiveRenderer.DrawBox(new Vector3(cx - 2.6f, 0.82f, cz - halfD + 0.70f), new Vector3(2.4f, 0.08f, 0.85f), deskSurf);
            _primitiveRenderer.DrawBox(new Vector3(cx - 2.6f, 0.40f, cz - halfD + 0.70f), new Vector3(2.2f, 0.80f, 0.75f), deskLeg);
            _primitiveRenderer.DrawBox(new Vector3(cx - 2.6f, 1.28f, cz - halfD + 0.25f), new Vector3(1.8f, 0.68f, 0.06f), screenGlow);
            // Right console desk
            _primitiveRenderer.DrawBox(new Vector3(cx + 2.6f, 0.82f, cz - halfD + 0.70f), new Vector3(2.4f, 0.08f, 0.85f), deskSurf);
            _primitiveRenderer.DrawBox(new Vector3(cx + 2.6f, 0.40f, cz - halfD + 0.70f), new Vector3(2.2f, 0.80f, 0.75f), deskLeg);
            _primitiveRenderer.DrawBox(new Vector3(cx + 2.6f, 1.28f, cz - halfD + 0.25f), new Vector3(1.8f, 0.68f, 0.06f), screenGlow);
            // Back-wall server racks (2 units)
            _primitiveRenderer.DrawBox(new Vector3(cx - 2.2f, 1.1f, cz - halfD + 0.34f), new Vector3(1.2f, 2.2f, 0.60f), rackBody);
            _primitiveRenderer.DrawBox(new Vector3(cx + 2.2f, 1.1f, cz - halfD + 0.34f), new Vector3(1.2f, 2.2f, 0.60f), rackBody);
            // Rack detail lines
            for (var row = 0; row < 5; row++)
            {
                var ry = 0.28f + row * 0.40f;
                _primitiveRenderer.DrawBox(new Vector3(cx - 2.2f, ry, cz - halfD + 0.04f), new Vector3(1.1f, 0.06f, 0.04f), rackDetail);
                _primitiveRenderer.DrawBox(new Vector3(cx + 2.2f, ry, cz - halfD + 0.04f), new Vector3(1.1f, 0.06f, 0.04f), rackDetail);
            }
        }
        else if (room.Id == "room_005")
        {
            // Emergency Exit Hall — EXIT sign + fire door frame
            var signGreen  = ApplyLight(new Color(30, 180,  60));
            var signDark   = ApplyLight(new Color(10,  60,  20));
            var doorFrame  = ApplyLight(new Color(80,  80,  80));
            // EXIT sign above far door
            _primitiveRenderer.DrawBox(new Vector3(cx, 2.72f, cz - halfD + 0.12f), new Vector3(0.80f, 0.28f, 0.12f), signGreen);
            _primitiveRenderer.DrawBox(new Vector3(cx, 2.72f, cz - halfD + 0.06f), new Vector3(0.64f, 0.14f, 0.06f), signDark); // inner dark contrast
            // Fire door side frames
            _primitiveRenderer.DrawBox(new Vector3(cx - 0.82f, 1.1f, cz - halfD + 0.10f), new Vector3(0.14f, 2.2f, 0.14f), doorFrame);
            _primitiveRenderer.DrawBox(new Vector3(cx + 0.82f, 1.1f, cz - halfD + 0.10f), new Vector3(0.14f, 2.2f, 0.14f), doorFrame);
            _primitiveRenderer.DrawBox(new Vector3(cx, 2.30f, cz - halfD + 0.10f), new Vector3(1.64f, 0.14f, 0.14f), doorFrame);
        }
        else if (room.Id == "room_006")
        {
            // Boss Arena / Security Post — stairwell portal at far end + security desk
            var portalFrame  = ApplyLight(new Color(30,  80, 200));
            var portalGlow   = ApplyLight(new Color(60, 130, 255));
            var portalInner  = ApplyLight(new Color(100, 170, 255));
            var deskColor    = ApplyLight(new Color(60,  48,  36));
            // Stairwell portal frame
            _primitiveRenderer.DrawBox(new Vector3(cx - 1.0f, 1.15f, cz - halfD + 0.12f), new Vector3(0.16f, 2.3f, 0.16f), portalFrame);
            _primitiveRenderer.DrawBox(new Vector3(cx + 1.0f, 1.15f, cz - halfD + 0.12f), new Vector3(0.16f, 2.3f, 0.16f), portalFrame);
            _primitiveRenderer.DrawBox(new Vector3(cx, 2.35f, cz - halfD + 0.12f), new Vector3(2.16f, 0.16f, 0.16f), portalFrame);
            // Inner portal glow fill
            _primitiveRenderer.DrawBox(new Vector3(cx, 1.15f, cz - halfD + 0.06f), new Vector3(1.68f, 2.14f, 0.06f), portalGlow);
            _primitiveRenderer.DrawBox(new Vector3(cx, 1.15f, cz - halfD + 0.03f), new Vector3(1.20f, 1.80f, 0.04f), portalInner);
            // Overturned security desk (boss intro flavour)
            _primitiveRenderer.DrawBox(new Vector3(cx + 1.6f, 0.42f, cz + 0.5f), new Vector3(1.8f, 0.12f, 0.90f), deskColor); // slab
            _primitiveRenderer.DrawBox(new Vector3(cx + 0.8f, 0.22f, cz + 0.5f), new Vector3(0.10f, 0.48f, 0.10f), deskColor); // leg
            _primitiveRenderer.DrawBox(new Vector3(cx + 2.4f, 0.22f, cz + 0.5f), new Vector3(0.10f, 0.48f, 0.10f), deskColor); // leg
        }
        else
        {
            // Security Office / default — warm wood tables + wall decor
            var leftWallX  = cx - halfW + 0.11f;
            var rightWallX = cx + halfW - 0.11f;
            DrawPhotoFrame(new Vector3(leftWallX,  1.9f, -2.2f), new Vector3(0.08f, 1.2f, 1.8f), ApplyLight(new Color(60, 40, 26)), ApplyLight(new Color(90, 120, 170)));
            DrawPhotoFrame(new Vector3(leftWallX,  1.8f,  1.6f), new Vector3(0.08f, 1.1f, 1.6f), ApplyLight(new Color(60, 40, 26)), ApplyLight(new Color(120, 160, 110)));
            DrawPhotoFrame(new Vector3(rightWallX, 1.7f,  0.0f), new Vector3(0.08f, 0.9f, 1.4f), ApplyLight(new Color(55, 35, 24)), ApplyLight(new Color(170, 140, 110)));
            DrawAlmira(new Vector3(cx + halfW - 1.3f, 1.2f, cz - halfD + 1.4f));
            DrawShelf(new Vector3(cx - 2.2f, 1.18f, cz + halfD - 0.55f));
            DrawShelf(new Vector3(cx + 2.2f, 1.18f, cz + halfD - 0.55f));
            // Warm wood corner tables
            var woodSurf = ApplyLight(new Color(118,  90,  62));
            var woodLeg  = ApplyLight(new Color( 88,  66,  44));
            DrawCornerTable(new Vector3(cx - halfW + 0.80f, 0f, cz - halfD + 0.60f), woodSurf, woodLeg);
            DrawCornerTable(new Vector3(cx + halfW - 0.80f, 0f, cz - halfD + 0.60f), woodSurf, woodLeg);
            DrawCornerTable(new Vector3(cx - halfW + 0.80f, 0f, cz + halfD - 0.60f), woodSurf, woodLeg);
            DrawCornerTable(new Vector3(cx + halfW - 0.80f, 0f, cz + halfD - 0.60f), woodSurf, woodLeg);
        }
    }

    private void DrawPhotoFrame(Vector3 center, Vector3 size, Color frameColor, Color photoColor)
    {
        if (_primitiveRenderer is null)
        {
            return;
        }

        _primitiveRenderer.DrawBox(center, size, frameColor);

        var photoSize = new Vector3(size.X * 0.5f, size.Y * 0.78f, size.Z * 0.78f);
        _primitiveRenderer.DrawBox(center + new Vector3(size.X * 0.15f, 0f, 0f), photoSize, photoColor);
    }

    private void DrawAlmira(Vector3 center)
    {
        if (_primitiveRenderer is null)
        {
            return;
        }

        var bodyColor = ApplyLight(new Color(96, 76, 60));
        var doorColor = ApplyLight(new Color(82, 62, 48));

        _primitiveRenderer.DrawBox(center, new Vector3(1.4f, 2.4f, 0.6f), bodyColor);
        _primitiveRenderer.DrawBox(center + new Vector3(-0.36f, 0f, 0.31f), new Vector3(0.6f, 2.1f, 0.05f), doorColor);
        _primitiveRenderer.DrawBox(center + new Vector3(0.36f, 0f, 0.31f), new Vector3(0.6f, 2.1f, 0.05f), doorColor);
    }

    private void DrawShelf(Vector3 center)
    {
        if (_primitiveRenderer is null)
        {
            return;
        }

        var wood = ApplyLight(new Color(110, 86, 66));
        _primitiveRenderer.DrawBox(center, new Vector3(2.2f, 0.08f, 0.45f), wood);
        _primitiveRenderer.DrawBox(center + new Vector3(-0.95f, -0.35f, 0f), new Vector3(0.08f, 0.7f, 0.45f), wood);
        _primitiveRenderer.DrawBox(center + new Vector3(0.95f, -0.35f, 0f), new Vector3(0.08f, 0.7f, 0.45f), wood);
    }

    private void DrawCornerTable(Vector3 center, Color surfaceColor, Color legColor)
    {
        if (_primitiveRenderer is null) return;
        // Surface
        _primitiveRenderer.DrawBox(center + Vector3.Up * 0.90f, new Vector3(1.20f, 0.06f, 0.80f), surfaceColor);
        // Apron (structural under-rim)
        _primitiveRenderer.DrawBox(center + Vector3.Up * 0.84f, new Vector3(1.10f, 0.08f, 0.70f), legColor);
        // 4 legs
        _primitiveRenderer.DrawBox(center + new Vector3(-0.50f, 0.43f, -0.32f), new Vector3(0.07f, 0.86f, 0.07f), legColor);
        _primitiveRenderer.DrawBox(center + new Vector3( 0.50f, 0.43f, -0.32f), new Vector3(0.07f, 0.86f, 0.07f), legColor);
        _primitiveRenderer.DrawBox(center + new Vector3(-0.50f, 0.43f,  0.32f), new Vector3(0.07f, 0.86f, 0.07f), legColor);
        _primitiveRenderer.DrawBox(center + new Vector3( 0.50f, 0.43f,  0.32f), new Vector3(0.07f, 0.86f, 0.07f), legColor);
    }

    private void DrawWorldItems()
    {
        if (_primitiveRenderer is null || _itemManager is null) return;

        var bob    = MathF.Sin(_handAnimTime * 1.8f) * 0.038f;  // gentle float
        var glow   = (MathF.Sin(_handAnimTime * 3.8f) + 1f) * 0.5f;  // 0–1 smooth pulse

        foreach (var item in _itemManager.Items)
        {
            if (item.IsPickedUp) continue;
            var pos = item.Position + Vector3.Up * bob;

            // Pulsing beacon ring on the floor so items are easy to spot
            var isWeapon  = item.Type == Gameplay.ItemType.Weapon;
            var beaconCol = ApplyLight(isWeapon ? new Color(255, 195, 30) : new Color(30, 210, 255));
            DrawItemBeacon(item.Position, glow, beaconCol);

            if (item.Type == Gameplay.ItemType.Weapon)
            {
                if (item.ItemId == "crowbar")       DrawWorldCrowbar(pos);
                else if (item.ItemId == "fire_axe") DrawWorldFireAxe(pos);
                else                                DrawWorldBat(pos);
            }
            else if (item.Type == Gameplay.ItemType.Key)
                DrawWorldKey(pos);
        }
    }

    private void DrawWorldBat(Vector3 center)
    {
        if (_primitiveRenderer is null) return;
        var batCol  = new Color(148, 100, 46);
        var tapeCol = new Color(38, 28, 18);
        var knobCol = new Color(108, 72, 30);
        // Bat lying flat, length along Z-axis
        _primitiveRenderer.DrawBox(center + new Vector3(0f, 0f, -0.30f), new Vector3(0.044f, 0.044f, 0.22f), ApplyLight(tapeCol));  // grip tape
        _primitiveRenderer.DrawBox(center + new Vector3(0f, 0f,  0.00f), new Vector3(0.038f, 0.038f, 0.26f), ApplyLight(batCol));   // handle
        _primitiveRenderer.DrawBox(center + new Vector3(0f, 0f,  0.22f), new Vector3(0.058f, 0.058f, 0.12f), ApplyLight(batCol));   // taper
        _primitiveRenderer.DrawBox(center + new Vector3(0f, 0f,  0.40f), new Vector3(0.092f, 0.092f, 0.26f), ApplyLight(batCol));   // barrel
        _primitiveRenderer.DrawBox(center + new Vector3(0f, 0f, -0.43f), new Vector3(0.058f, 0.040f, 0.046f), ApplyLight(knobCol)); // knob
    }

    private void DrawWorldKey(Vector3 center)
    {
        if (_primitiveRenderer is null) return;
        var keyCol  = new Color(210, 172, 38);
        var keyDark = new Color(80, 60, 10);
        // Ring (bow)
        _primitiveRenderer.DrawBox(center + new Vector3(0f, 0f,  0.06f), new Vector3(0.13f, 0.028f, 0.12f), ApplyLight(keyCol));
        _primitiveRenderer.DrawBox(center + new Vector3(0f, 0f,  0.06f), new Vector3(0.068f, 0.036f, 0.060f), ApplyLight(keyDark));  // hole
        // Shaft
        _primitiveRenderer.DrawBox(center + new Vector3(0f, 0f, -0.09f), new Vector3(0.028f, 0.028f, 0.18f), ApplyLight(keyCol));
        // Teeth
        _primitiveRenderer.DrawBox(center + new Vector3(0.040f, 0f, -0.12f), new Vector3(0.050f, 0.022f, 0.028f), ApplyLight(keyCol));
        _primitiveRenderer.DrawBox(center + new Vector3(0.040f, 0f, -0.04f), new Vector3(0.040f, 0.022f, 0.022f), ApplyLight(keyCol));
    }

    private void DrawWorldCrowbar(Vector3 center)
    {
        if (_primitiveRenderer is null) return;
        var metalCol  = ApplyLight(new Color(60,  65,  70));
        var metalDark = ApplyLight(new Color(30,  32,  35));
        // Long shaft along Z
        _primitiveRenderer.DrawBox(center + new Vector3(0f, 0f,  0.00f), new Vector3(0.036f, 0.036f, 0.48f), metalCol);
        // Flat hook at one end (curves down)
        _primitiveRenderer.DrawBox(center + new Vector3(0f, -0.06f, 0.38f), new Vector3(0.036f, 0.12f, 0.036f), metalCol);
        _primitiveRenderer.DrawBox(center + new Vector3(0f, -0.12f, 0.28f), new Vector3(0.036f, 0.036f, 0.12f), metalDark);
        // Flat pry end at other end
        _primitiveRenderer.DrawBox(center + new Vector3(0f, 0.00f, -0.44f), new Vector3(0.090f, 0.020f, 0.04f), metalCol);
    }

    private void DrawWorldFireAxe(Vector3 center)
    {
        if (_primitiveRenderer is null) return;
        var handleCol = ApplyLight(new Color(90,  55,  30));
        var headCol   = ApplyLight(new Color(65,  68,  72));
        var edgeCol   = ApplyLight(new Color(180, 185, 190));
        // Handle shaft
        _primitiveRenderer.DrawBox(center + new Vector3(0f, 0f, 0.00f), new Vector3(0.040f, 0.040f, 0.60f), handleCol);
        // Axe head body
        _primitiveRenderer.DrawBox(center + new Vector3(0f, 0.16f, 0.28f), new Vector3(0.06f, 0.32f, 0.18f), headCol);
        // Blade edge (thin bright strip)
        _primitiveRenderer.DrawBox(center + new Vector3(0f, 0.16f, 0.37f), new Vector3(0.04f, 0.30f, 0.02f), edgeCol);
        // Pick spike at top
        _primitiveRenderer.DrawBox(center + new Vector3(0f, 0.32f, 0.18f), new Vector3(0.04f, 0.04f, 0.12f), headCol);
    }

    /// <summary>Pulsing 4-corner bracket ring + thin vertical pillar above a pickup item.</summary>
    /// <param name="basePos">World item position (not bobbed).</param>
    /// <param name="glow">0–1 smooth-pulse value driving ring expansion and pillar height.</param>
    /// <param name="col">Pre-lit colour for the beacon geometry.</param>
    private void DrawItemBeacon(Vector3 basePos, float glow, Color col)
    {
        if (_primitiveRenderer is null) return;

        var r         = 0.20f + glow * 0.20f;    // ring radius 0.20 – 0.40
        const float notchLen = 0.12f;
        const float notchW   = 0.048f;
        const float notchThk = 0.016f;
        var y  = basePos.Y + 0.016f;
        var cx = basePos.X;
        var cz = basePos.Z;

        // Four L-shaped corner brackets (each corner = two perpendicular bars)
        // +X / +Z
        _primitiveRenderer.DrawBox(new Vector3(cx + r,                    y, cz + r - notchLen * 0.5f), new Vector3(notchW,   notchThk, notchLen), col);
        _primitiveRenderer.DrawBox(new Vector3(cx + r - notchLen * 0.5f, y, cz + r),                   new Vector3(notchLen, notchThk, notchW),   col);
        // -X / +Z
        _primitiveRenderer.DrawBox(new Vector3(cx - r,                    y, cz + r - notchLen * 0.5f), new Vector3(notchW,   notchThk, notchLen), col);
        _primitiveRenderer.DrawBox(new Vector3(cx - r + notchLen * 0.5f, y, cz + r),                   new Vector3(notchLen, notchThk, notchW),   col);
        // -X / -Z
        _primitiveRenderer.DrawBox(new Vector3(cx - r,                    y, cz - r + notchLen * 0.5f), new Vector3(notchW,   notchThk, notchLen), col);
        _primitiveRenderer.DrawBox(new Vector3(cx - r + notchLen * 0.5f, y, cz - r),                   new Vector3(notchLen, notchThk, notchW),   col);
        // +X / -Z
        _primitiveRenderer.DrawBox(new Vector3(cx + r,                    y, cz - r + notchLen * 0.5f), new Vector3(notchW,   notchThk, notchLen), col);
        _primitiveRenderer.DrawBox(new Vector3(cx + r - notchLen * 0.5f, y, cz - r),                   new Vector3(notchLen, notchThk, notchW),   col);

        // Thin vertical pillar above the item — height pulses with glow
        var pillarH = 0.28f + glow * 0.26f;
        _primitiveRenderer.DrawBox(new Vector3(cx, basePos.Y + 0.50f + pillarH * 0.5f, cz), new Vector3(0.022f, pillarH, 0.022f), col);
    }

    private void DrawBrickPattern(RoomDefinition room, Color mortarColor)
    {
        if (_primitiveRenderer is null)
        {
            return;
        }

        var center = room.Bounds.Center;
        var size = room.Bounds.Size;
        var halfW = size.X * 0.5f;
        var halfD = size.Z * 0.5f;
        var minY = center.Y - size.Y * 0.5f;
        var maxY = center.Y + size.Y * 0.5f;

        const float rowStep = 0.38f;
        const float seamThickness = 0.02f;
        for (var y = minY + 0.45f; y < maxY - 0.2f; y += rowStep)
        {
            _primitiveRenderer.DrawBox(new Vector3(center.X, y, center.Z - halfD + 0.101f), new Vector3(size.X, seamThickness, 0.02f), mortarColor);
            _primitiveRenderer.DrawBox(new Vector3(center.X, y, center.Z + halfD - 0.101f), new Vector3(size.X, seamThickness, 0.02f), mortarColor);
            _primitiveRenderer.DrawBox(new Vector3(center.X - halfW + 0.101f, y, center.Z), new Vector3(0.02f, seamThickness, size.Z), mortarColor);
            _primitiveRenderer.DrawBox(new Vector3(center.X + halfW - 0.101f, y, center.Z), new Vector3(0.02f, seamThickness, size.Z), mortarColor);
        }
    }

    private void DrawCreepyWallDetails(RoomDefinition room)
    {
        if (_primitiveRenderer is null)
        {
            return;
        }

        var center = room.Bounds.Center;
        var size = room.Bounds.Size;
        var halfW = size.X * 0.5f;
        var halfD = size.Z * 0.5f;

        // Keep details visible despite low ambient light.
        var bloodDark = new Color(126, 24, 24);
        var bloodMid = new Color(172, 38, 38);
        var webColor = new Color(220, 220, 220);

        // Blood stains on left and front walls.
        _primitiveRenderer.DrawBox(new Vector3(center.X - halfW + 0.11f, 1.15f, -1.4f), new Vector3(0.04f, 0.52f, 0.96f), bloodDark);
        _primitiveRenderer.DrawBox(new Vector3(center.X - halfW + 0.11f, 0.84f, -1.05f), new Vector3(0.04f, 0.24f, 0.30f), bloodMid);
        _primitiveRenderer.DrawBox(new Vector3(center.X + 1.8f, 1.10f, center.Z - halfD + 0.11f), new Vector3(1.06f, 0.42f, 0.04f), bloodDark);
        _primitiveRenderer.DrawBox(new Vector3(center.X + 2.15f, 0.78f, center.Z - halfD + 0.11f), new Vector3(0.26f, 0.24f, 0.04f), bloodMid);

        // Extra stain on right wall for visibility from more camera angles.
        _primitiveRenderer.DrawBox(new Vector3(center.X + halfW - 0.11f, 1.22f, 0.9f), new Vector3(0.04f, 0.36f, 0.58f), bloodDark);
        _primitiveRenderer.DrawBox(new Vector3(center.X + halfW - 0.11f, 0.94f, 1.05f), new Vector3(0.04f, 0.20f, 0.18f), bloodMid);

        DrawSpiderWeb(new Vector3(center.X - halfW + 0.11f, room.Bounds.Center.Y + room.Bounds.Size.Y * 0.40f, center.Z + halfD - 0.55f), true, webColor);
        DrawSpiderWeb(new Vector3(center.X + halfW - 0.11f, room.Bounds.Center.Y + room.Bounds.Size.Y * 0.38f, center.Z - halfD + 0.70f), false, webColor);
    }

    private void DrawSpiderWeb(Vector3 origin, bool onLeftWall, Color color)
    {
        if (_primitiveRenderer is null)
        {
            return;
        }

        var wallDepth = 0.02f;
        if (onLeftWall)
        {
            _primitiveRenderer.DrawBox(origin + new Vector3(0f, 0.00f, 0.00f), new Vector3(wallDepth, 0.22f, 0.02f), color);
            _primitiveRenderer.DrawBox(origin + new Vector3(0f, -0.06f, -0.08f), new Vector3(wallDepth, 0.02f, 0.22f), color);
            _primitiveRenderer.DrawBox(origin + new Vector3(0f, 0.04f, -0.02f), new Vector3(wallDepth, 0.02f, 0.30f), color);
            _primitiveRenderer.DrawBox(origin + new Vector3(0f, -0.11f, 0.05f), new Vector3(wallDepth, 0.02f, 0.16f), color);
        }
        else
        {
            _primitiveRenderer.DrawBox(origin + new Vector3(0f, 0.00f, 0.00f), new Vector3(wallDepth, 0.24f, 0.02f), color);
            _primitiveRenderer.DrawBox(origin + new Vector3(0f, -0.06f, 0.08f), new Vector3(wallDepth, 0.02f, 0.22f), color);
            _primitiveRenderer.DrawBox(origin + new Vector3(0f, 0.04f, 0.02f), new Vector3(wallDepth, 0.02f, 0.30f), color);
            _primitiveRenderer.DrawBox(origin + new Vector3(0f, -0.11f, -0.05f), new Vector3(wallDepth, 0.02f, 0.16f), color);
        }
    }

    private void DrawPlayerHands()
    {
        if (_primitiveRenderer is null)
        {
            return;
        }

        var forward = _player.Forward;
        var right = _player.Right;
        var up = Vector3.Up;

        var fovScale = ComputeViewmodelFovScale(_cameraFovDegrees);
        var viewmodelScale = MathHelper.Clamp(1.0f * fovScale, 0.88f, 1.18f);

        var sway = MathF.Sin(_handAnimTime * 5f) * 0.012f * (1f - _blockBlend * 0.5f);
        var bob = MathF.Sin(_handAnimTime * 7f) * 0.008f * (1f - _blockBlend * 0.4f);
        var basePos = _player.CameraPosition + forward * ((0.60f * viewmodelScale) + sway) - up * ((0.40f * viewmodelScale) - bob);

        var leftAttack = _attackWithLeftHand ? _attackBlend : 0f;
        var rightAttack = _attackWithLeftHand ? 0f : _attackBlend;
        var sharedBlock = _blockBlend * (1f - _attackBlend * 0.65f);

        if (_inventory.CurrentWeapon.Id == "baseball_bat")
        {
            // Two-handed bat — replaces both fist models entirely
            DrawBatViewmodel(basePos, forward, right, up, _attackBlend, _blockBlend, viewmodelScale);
        }
        else if (_inventory.CurrentWeapon.Id == "crowbar")
        {
            // Two-handed crowbar — both hands drawn inside DrawCrowbarViewmodel
            DrawCrowbarViewmodel(basePos, forward, right, up, _attackBlend, _blockBlend, viewmodelScale);
        }
        else if (_inventory.CurrentWeapon.Id == "fire_axe")
        {
            // Two-handed axe
            DrawFireAxeViewmodel(basePos, forward, right, up, _attackBlend, _blockBlend, viewmodelScale);
        }
        else
        {
            DrawHandModel(basePos - right * (0.14f * viewmodelScale), -1f, forward, right, up, leftAttack, sharedBlock, viewmodelScale);
            DrawHandModel(basePos + right * (0.14f * viewmodelScale), 1f, forward, right, up, rightAttack, sharedBlock, viewmodelScale);
        }
    }

    private void DrawBatViewmodel(
        Vector3 basePos,
        Vector3 forward,
        Vector3 right,
        Vector3 up,
        float attackAmount,
        float blockAmount,
        float viewmodelScale)
    {
        if (_primitiveRenderer is null)
        {
            return;
        }

        // Bat grip anchored near the right hand
        var gripOffset =
            right  * (0.10f * viewmodelScale) -
            up     * (0.02f * viewmodelScale) +
            forward * (0.08f * viewmodelScale);

        var attackOffset =
            forward  * (0.22f * viewmodelScale * attackAmount) +
            up       * (0.06f * viewmodelScale * attackAmount) -
            right    * (0.04f * viewmodelScale * attackAmount);

        var blockOffset =
            forward * (0.10f * viewmodelScale * blockAmount) +
            up      * (0.14f * viewmodelScale * blockAmount);

        var batBase = basePos + gripOffset + attackOffset + blockOffset;

        // Bat orientation: angled forward-upward, swinging on attack.
        var handBasis = Matrix.CreateWorld(Vector3.Zero, forward, up);
        var baseRot = Quaternion.CreateFromRotationMatrix(handBasis);
        var restRot = Quaternion.CreateFromAxisAngle(right, 0.55f) *
                      Quaternion.CreateFromAxisAngle(up, -0.18f);
        var swingRot = Quaternion.CreateFromAxisAngle(right, -0.72f * attackAmount) *
                       Quaternion.CreateFromAxisAngle(up,     0.15f * attackAmount);
        var blockRot = Quaternion.CreateFromAxisAngle(right, 0.40f * blockAmount) *
                       Quaternion.CreateFromAxisAngle(up,   -0.28f * blockAmount);
        var batRot = swingRot * blockRot * restRot * baseRot;

        var batLen = 1.04f * viewmodelScale;  // increased length

        // Grip tape — dark wrap near the bottom third of the bat
        var gripCenter = batBase + Vector3.Transform(new Vector3(0f, -batLen * 0.25f, 0f), batRot);
        _primitiveRenderer.DrawOrientedBox(gripCenter, new Vector3(0.040f, batLen * 0.30f, 0.040f) * viewmodelScale, batRot, new Color(28, 22, 18));

        // Handle — lower wood section
        var handleCenter = batBase + Vector3.Transform(new Vector3(0f, batLen * 0.05f, 0f), batRot);
        _primitiveRenderer.DrawOrientedBox(handleCenter, new Vector3(0.038f, batLen * 0.38f, 0.038f) * viewmodelScale, batRot, new Color(158, 110, 68));

        // Taper transition
        var taperCenter = batBase + Vector3.Transform(new Vector3(0f, batLen * 0.32f, 0f), batRot);
        _primitiveRenderer.DrawOrientedBox(taperCenter, new Vector3(0.060f, batLen * 0.12f, 0.060f) * viewmodelScale, batRot, new Color(148, 102, 60));

        // Barrel — upper wider section, pine-tinted
        var barrelCenter = batBase + Vector3.Transform(new Vector3(0f, batLen * 0.48f, 0f), batRot);
        _primitiveRenderer.DrawOrientedBox(barrelCenter, new Vector3(0.090f, batLen * 0.42f, 0.090f) * viewmodelScale, batRot, new Color(172, 124, 72));

        // Knob — bulge at the very end of the handle (bottom)
        var knobCenter = batBase + Vector3.Transform(new Vector3(0f, -batLen * 0.44f, 0f), batRot);
        _primitiveRenderer.DrawOrientedBox(knobCenter, new Vector3(0.060f, 0.040f, 0.060f) * viewmodelScale, batRot, new Color(138, 96, 56));

        // ── Two hands gripping the bat ────────────────────────────────────────
        var skinTone  = ApplyLight(new Color(190, 150, 128));
        var sleeveCol = ApplyLight(new Color(58, 60, 70));
        var handWrap  = Quaternion.CreateFromAxisAngle(right, 1.08f) * batRot;

        // Right hand — upper grip (dominant, sits just below the taper)
        DrawFiveFingerHand(
            batBase + Vector3.Transform(new Vector3(0f, -batLen * 0.09f, 0f), batRot),
            handWrap, 1f, skinTone, sleeveCol, viewmodelScale);

        // Left hand — lower grip (supporting, near the tape)
        DrawFiveFingerHand(
            batBase + Vector3.Transform(new Vector3(0f, -batLen * 0.29f, 0f), batRot),
            handWrap, -1f, skinTone, sleeveCol, viewmodelScale);
    }

    private void DrawHandModel(
        Vector3 handCenter,
        float sideSign,
        Vector3 forward,
        Vector3 right,
        Vector3 up,
        float attackAmount,
        float blockAmount,
        float viewmodelScale)
    {
        if (_primitiveRenderer is null)
        {
            return;
        }

        var blockOffset =
            forward * (0.085f * viewmodelScale * blockAmount) +
            up * (0.12f * viewmodelScale * blockAmount) -
            right * (sideSign * 0.08f * viewmodelScale * blockAmount);

        // Arc punch: fist sweeps inward from the side and forward, not a straight jab.
        var attackOffset =
            forward * (0.26f * viewmodelScale * attackAmount) +
            up      * (-0.025f * viewmodelScale * attackAmount) -
            right   * (sideSign * 0.07f * viewmodelScale * attackAmount);  // inward sweep

        handCenter += blockOffset + attackOffset;

        var skinTone = ApplyLight(new Color(190, 150, 128));
        var sleeveTone = ApplyLight(new Color(58, 60, 70));

        var handBasis = Matrix.CreateWorld(Vector3.Zero, forward, up);
        var handRotation = Quaternion.CreateFromRotationMatrix(handBasis);
        var restRotation = Quaternion.CreateFromAxisAngle(right, 1.12f) * Quaternion.CreateFromAxisAngle(up, sideSign * 0.22f);
        var blockRotation = Quaternion.CreateFromAxisAngle(right, 0.65f * blockAmount) *
                            Quaternion.CreateFromAxisAngle(up, -sideSign * 0.35f * blockAmount);
        // Yaw rotates knuckles inward as the fist swings in hook arc.
        var attackRotation = Quaternion.CreateFromAxisAngle(up,    -sideSign * 0.42f * attackAmount) *
                             Quaternion.CreateFromAxisAngle(right, -0.24f * attackAmount);
        handRotation = attackRotation * blockRotation * restRotation * handRotation;

        var palmCenter = handCenter + forward * (0.04f * viewmodelScale) - up * (0.01f * viewmodelScale);

        DrawFiveFingerHand(palmCenter, handRotation, sideSign, skinTone, sleeveTone, viewmodelScale);
    }

    /// <summary>
    /// Draws a five-fingered hand: palm, four fingers (proximal + distal phalanges each),
    /// thumb (two segments), fingernail strips, and an optional sleeve/wrist.
    /// Palm local axes: +X = toward index side (sideSign-adjusted), +Y = dorsal (back of hand), +Z = toward fingertips.
    /// </summary>
    private void DrawFiveFingerHand(
        Vector3 palmCenter,
        Quaternion handRot,
        float sideSign,        // +1 = right hand (thumb on +X side), -1 = left hand
        Color skinTone,
        Color sleeveColor,
        float s,               // viewmodelScale
        bool includeSleeve = true)
    {
        if (_primitiveRenderer is null) return;

        var nailTone = ApplyLight(new Color(215, 178, 158));
        var ss = sideSign;

        // Local helper: world-space displacement from palmCenter transformed by handRot
        Vector3 loc(float x, float y, float z) =>
            Vector3.Transform(new Vector3(x * s, y * s, z * s), handRot);

        // ── Palm ──────────────────────────────────────────────────────────────
        _primitiveRenderer.DrawOrientedBox(palmCenter, new Vector3(0.110f, 0.048f, 0.112f) * s, handRot, skinTone);

        // ── Four fingers: (localX, proximalLen, distalLen, halfWidth) ─────────
        // -Z = away from camera (into the scene) = finger extension direction
        var fingers = new (float lx, float pLen, float dLen, float fw)[]
        {
            (ss *  0.037f, 0.036f, 0.022f, 0.0085f),  // index
            (ss *  0.013f, 0.042f, 0.026f, 0.0095f),  // middle (longest)
            (ss * -0.011f, 0.037f, 0.023f, 0.009f ),  // ring
            (ss * -0.034f, 0.028f, 0.017f, 0.0075f),  // pinky
        };

        const float palmFrontZ = -0.058f;  // front face of palm is in local -Z (away from camera)
        foreach (var (lx, pLen, dLen, fw) in fingers)
        {
            var fw2 = fw * 2f;

            // Proximal phalanx (knuckle to first joint)
            _primitiveRenderer.DrawOrientedBox(
                palmCenter + loc(lx, 0f, palmFrontZ - pLen * 0.5f),
                new Vector3(fw2, fw2 * 1.10f, pLen) * s, handRot, skinTone);

            // Distal phalanx (fingertip — slightly narrower)
            _primitiveRenderer.DrawOrientedBox(
                palmCenter + loc(lx, -fw * 0.10f, palmFrontZ - pLen - dLen * 0.5f),
                new Vector3(fw2 * 0.90f, fw2, dLen) * s, handRot, skinTone);

            // Nail — bright dorsal strip on the distal phalanx
            _primitiveRenderer.DrawOrientedBox(
                palmCenter + loc(lx, fw * 1.05f, palmFrontZ - pLen - dLen * 0.5f),
                new Vector3(fw2 * 0.65f, fw * 0.44f, dLen * 0.72f) * s, handRot, nailTone);
        }

        // ── Thumb: splays outward from the sideSign edge of the palm ──────────
        var thumbRot = Quaternion.CreateFromAxisAngle(
            Vector3.Transform(Vector3.Up, handRot), ss * 0.52f) * handRot;
        var tBase = palmCenter + loc(ss * 0.058f, -0.004f, -0.010f);

        // Proximal thumb phalanx (extends in thumbRot local -Z)
        _primitiveRenderer.DrawOrientedBox(
            tBase + Vector3.Transform(new Vector3(0f, 0f, -0.017f * s), thumbRot),
            new Vector3(0.018f, 0.021f, 0.034f) * s, thumbRot, skinTone);

        // Distal thumb phalanx (tip)
        _primitiveRenderer.DrawOrientedBox(
            tBase + Vector3.Transform(new Vector3(0f, -0.002f * s, -0.047f * s), thumbRot),
            new Vector3(0.017f, 0.018f, 0.025f) * s, thumbRot, skinTone);

        // ── Sleeve / wrist — sits behind the palm in local +Z (toward camera) ──
        if (includeSleeve)
        {
            _primitiveRenderer.DrawOrientedBox(
                palmCenter + loc(0f, 0f, 0.102f),
                new Vector3(0.090f, 0.044f, 0.076f) * s, handRot, sleeveColor);
        }
    }

    private void DrawCrowbarViewmodel(
        Vector3 basePos, Vector3 forward, Vector3 right, Vector3 up,
        float attackAmount, float blockAmount, float viewmodelScale)
    {
        if (_primitiveRenderer is null) return;

        var metalCol   = new Color(68, 72, 78);
        var metalShine = new Color(105, 112, 122);
        var skinTone   = ApplyLight(new Color(190, 150, 128));
        var sleeveCol  = ApplyLight(new Color(58, 60, 70));

        var gripOffset =
            right   * (0.02f * viewmodelScale) -
            up      * (0.02f * viewmodelScale) +
            forward * (0.06f * viewmodelScale);

        var attackOffset =
            forward * (0.22f * viewmodelScale * attackAmount) +
            up      * (-0.06f * viewmodelScale * attackAmount);

        var blockOffset =
            forward * (0.10f * viewmodelScale * blockAmount) +
            up      * (0.14f * viewmodelScale * blockAmount);

        var crBase = basePos + gripOffset + attackOffset + blockOffset;

        var handBasis = Matrix.CreateWorld(Vector3.Zero, forward, up);
        var baseRot   = Quaternion.CreateFromRotationMatrix(handBasis);
        var restRot   = Quaternion.CreateFromAxisAngle(right, 0.48f) *
                        Quaternion.CreateFromAxisAngle(up, 0.20f);
        var swingRot  = Quaternion.CreateFromAxisAngle(right, -0.82f * attackAmount) *
                        Quaternion.CreateFromAxisAngle(forward, 0.18f * attackAmount);
        var blkRot    = Quaternion.CreateFromAxisAngle(right, 0.34f * blockAmount);
        var crRot     = swingRot * blkRot * restRot * baseRot;

        var shaftLen = 0.64f * viewmodelScale;  // increased length

        // Main shaft
        var shaftC = crBase;
        _primitiveRenderer.DrawOrientedBox(shaftC, new Vector3(0.032f, shaftLen, 0.032f) * viewmodelScale, crRot, metalCol);

        // Hook: horizontal bar at top then downward tip
        var hookBarC = crBase + Vector3.Transform(new Vector3(0f, shaftLen * 0.44f, 0.055f), crRot);
        _primitiveRenderer.DrawOrientedBox(hookBarC, new Vector3(0.030f, 0.030f, 0.08f) * viewmodelScale, crRot, metalCol);
        var hookTipC = crBase + Vector3.Transform(new Vector3(0f, shaftLen * 0.35f, 0.09f), crRot);
        _primitiveRenderer.DrawOrientedBox(hookTipC, new Vector3(0.030f, 0.09f, 0.028f) * viewmodelScale, crRot, metalShine);

        // Pry end (flat wedge at bottom)
        var pryC = crBase + Vector3.Transform(new Vector3(0f, -shaftLen * 0.43f, 0f), crRot);
        _primitiveRenderer.DrawOrientedBox(pryC, new Vector3(0.078f, 0.016f, 0.030f) * viewmodelScale, crRot, metalShine);

        // ── Two hands gripping the crowbar ────────────────────────────────────
        var handWrap = Quaternion.CreateFromAxisAngle(right, 1.05f) * crRot;

        // Right hand — lower/dominant grip
        DrawFiveFingerHand(
            crBase + Vector3.Transform(new Vector3(0f, -shaftLen * 0.14f, 0f), crRot),
            handWrap, 1f, skinTone, sleeveCol, viewmodelScale);

        // Left hand — upper/supporting grip
        DrawFiveFingerHand(
            crBase + Vector3.Transform(new Vector3(0f, -shaftLen * 0.38f, 0f), crRot),
            handWrap, -1f, skinTone, sleeveCol, viewmodelScale);
    }

    private void DrawFireAxeViewmodel(
        Vector3 basePos, Vector3 forward, Vector3 right, Vector3 up,
        float attackAmount, float blockAmount, float viewmodelScale)
    {
        if (_primitiveRenderer is null) return;

        var handleCol = new Color(86, 54, 30);
        var headCol   = new Color(60, 64, 68);
        var edgeCol   = new Color(172, 180, 188);
        var skinTone  = ApplyLight(new Color(190, 150, 128));
        var sleeveCol = ApplyLight(new Color(58, 60, 70));

        var gripOffset =
            right   * (0.11f * viewmodelScale) -
            up      * (0.00f * viewmodelScale) +
            forward * (0.06f * viewmodelScale);

        var attackOffset =
            forward * (0.26f * viewmodelScale * attackAmount) +
            up      * (0.08f * viewmodelScale * attackAmount) -
            right   * (0.05f * viewmodelScale * attackAmount);

        var blockOffset =
            forward * (0.10f * viewmodelScale * blockAmount) +
            up      * (0.16f * viewmodelScale * blockAmount);

        var axeBase = basePos + gripOffset + attackOffset + blockOffset;

        var handBasis = Matrix.CreateWorld(Vector3.Zero, forward, up);
        var baseRot   = Quaternion.CreateFromRotationMatrix(handBasis);
        var restRot   = Quaternion.CreateFromAxisAngle(right, 0.58f) *
                        Quaternion.CreateFromAxisAngle(up, -0.18f);
        var swingRot  = Quaternion.CreateFromAxisAngle(right, -0.88f * attackAmount) *
                        Quaternion.CreateFromAxisAngle(up,     0.16f * attackAmount);
        var blkRot    = Quaternion.CreateFromAxisAngle(right, 0.40f * blockAmount) *
                        Quaternion.CreateFromAxisAngle(up,   -0.28f * blockAmount);
        var axeRot    = swingRot * blkRot * restRot * baseRot;

        var handleLen = 0.92f * viewmodelScale;  // increased length

        // Lower half of handle
        var lowerC = axeBase + Vector3.Transform(new Vector3(0f, -handleLen * 0.28f, 0f), axeRot);
        _primitiveRenderer.DrawOrientedBox(lowerC, new Vector3(0.038f, handleLen * 0.56f, 0.038f) * viewmodelScale, axeRot, handleCol);

        // Upper half of handle
        var upperC = axeBase + Vector3.Transform(new Vector3(0f, handleLen * 0.28f, 0f), axeRot);
        _primitiveRenderer.DrawOrientedBox(upperC, new Vector3(0.036f, handleLen * 0.44f, 0.036f) * viewmodelScale, axeRot, handleCol);

        // Axe head body
        var headC = axeBase + Vector3.Transform(new Vector3(-0.042f, handleLen * 0.44f, 0f), axeRot);
        _primitiveRenderer.DrawOrientedBox(headC, new Vector3(0.09f, 0.28f, 0.058f) * viewmodelScale, axeRot, headCol);

        // Blade edge (bright thin strip on cutting side)
        var edgeC = axeBase + Vector3.Transform(new Vector3(-0.084f, handleLen * 0.40f, 0f), axeRot);
        _primitiveRenderer.DrawOrientedBox(edgeC, new Vector3(0.020f, 0.22f, 0.046f) * viewmodelScale, axeRot, edgeCol);

        // Rear spike
        var spikeC = axeBase + Vector3.Transform(new Vector3(0.086f, handleLen * 0.46f, 0f), axeRot);
        _primitiveRenderer.DrawOrientedBox(spikeC, new Vector3(0.046f, 0.046f, 0.040f) * viewmodelScale, axeRot, headCol);

        // ── Hands ──────────────────────────────────────────────────────────────
        var handWrap = Quaternion.CreateFromAxisAngle(right, 1.05f) * axeRot;

        // Right hand — lower grip
        DrawFiveFingerHand(
            axeBase + Vector3.Transform(new Vector3(0f, -handleLen * 0.04f, 0f), axeRot),
            handWrap, 1f, skinTone, sleeveCol, viewmodelScale);

        // Left hand — upper grip
        DrawFiveFingerHand(
            axeBase + Vector3.Transform(new Vector3(0f, -handleLen * 0.27f, 0f), axeRot),
            handWrap, -1f, skinTone, sleeveCol, viewmodelScale);
    }

    private static float ComputeViewmodelFovScale(float fovDegrees)
    {
        var reference = MathF.Tan(MathHelper.ToRadians(ReferenceFovDegrees) * 0.5f);
        var current = MathF.Tan(MathHelper.ToRadians(fovDegrees) * 0.5f);
        if (current <= 0.0001f)
        {
            return 1f;
        }

        return reference / current;
    }

    private Color ApplyLight(Color color)
    {
        var scale = MathHelper.Clamp(_lightFlicker, 0.32f, 0.78f);
        return new Color(
            (byte)MathHelper.Clamp(color.R * scale, 0f, 255f),
            (byte)MathHelper.Clamp(color.G * scale, 0f, 255f),
            (byte)MathHelper.Clamp(color.B * scale, 0f, 255f));
    }

    private void UpdateLightFlicker(GameTime gameTime)
    {
        var t = (float)gameTime.TotalGameTime.TotalSeconds;
        var baseFlicker = 0.58f + 0.06f * MathF.Sin(t * 1.7f) + 0.03f * MathF.Sin(t * 8.5f);

        if (_rng.NextDouble() < 0.02)
        {
            baseFlicker -= 0.20f;
        }

        _lightFlicker = MathHelper.Clamp(baseFlicker, 0.35f, 0.82f);
    }

    private void DrawWindowTrim(float centerX, float centerY, float width, float height, float wallZ, Color frameColor, Color sillColor)
    {
        if (_primitiveRenderer is null)
        {
            return;
        }

        const float frameThickness = 0.12f;
        const float frameDepth = 0.08f;

        var halfW = width * 0.5f;
        var halfH = height * 0.5f;

        _primitiveRenderer.DrawBox(new Vector3(centerX, centerY + halfH + frameThickness * 0.5f, wallZ), new Vector3(width + frameThickness * 2f, frameThickness, frameDepth), frameColor);
        _primitiveRenderer.DrawBox(new Vector3(centerX, centerY - halfH - frameThickness * 0.5f, wallZ), new Vector3(width + frameThickness * 2f, frameThickness, frameDepth), frameColor);
        _primitiveRenderer.DrawBox(new Vector3(centerX - halfW - frameThickness * 0.5f, centerY, wallZ), new Vector3(frameThickness, height, frameDepth), frameColor);
        _primitiveRenderer.DrawBox(new Vector3(centerX + halfW + frameThickness * 0.5f, centerY, wallZ), new Vector3(frameThickness, height, frameDepth), frameColor);

        // Sill extends inward from the wall to make the windows feel more physical.
        _primitiveRenderer.DrawBox(new Vector3(centerX, centerY - halfH - frameThickness - 0.04f, wallZ - 0.1f), new Vector3(width + 0.35f, 0.08f, 0.28f), sillColor);
    }

    private void DrawHud()
    {
        if (_spriteBatch is null || _pixel is null)
        {
            return;
        }

        var vp = GraphicsDevice.Viewport;
        var sw = vp.Width;
        var sh = vp.Height;

        var crosshair = new Rectangle(sw / 2 - 2, sh / 2 - 2, 4, 4);

        _spriteBatch.Begin();
        _spriteBatch.Draw(_pixel, crosshair, Color.White);

        // ── Weapon name — bottom-left ────────────────────────────────────────
        var weaponName = _inventory.CurrentWeapon.DisplayName;
        var weaponColor = _inventory.CurrentWeapon.Id == "fists"
            ? new Color(180, 180, 180)
            : new Color(255, 210, 80);
        if (_menuFont is not null)
        {
            _spriteBatch.DrawString(_menuFont, weaponName, new Vector2(20, sh - 48), weaponColor);
        }
        else
        {
            // Font not loaded — draw a small color bar as a fallback indicator.
            _spriteBatch.Draw(_pixel, new Rectangle(16, sh - 50, 120, 18), weaponColor * 0.7f);
        }

        // ── Held key icons — bottom-right ────────────────────────────────────
        const int keyIconW = 22;
        const int keyIconH = 14;
        const int keyIconPad = 6;
        var keyY = sh - 50;
        var keyStartX = sw - 20;
        for (var i = _inventory.HeldKeyIds.Count - 1; i >= 0; i--)
        {
            keyStartX -= keyIconW + keyIconPad;
            var keyRect = new Rectangle(keyStartX, keyY, keyIconW, keyIconH);
            _spriteBatch.Draw(_pixel, keyRect, new Color(210, 170, 40));
            // Small dark notch to suggest a key silhouette.
            _spriteBatch.Draw(_pixel, new Rectangle(keyStartX + keyIconW - 6, keyY + 3, 5, 4), new Color(40, 30, 10));
        }

        // ── Pickup notice ────────────────────────────────────────────────────
        if (_pickupNoticeTimer > 0f && _pickupNotice is not null)
        {
            var alpha = MathHelper.Clamp(_pickupNoticeTimer / 0.6f, 0f, 1f);
            if (_menuFont is not null)
            {
                _spriteBatch.DrawString(_menuFont, _pickupNotice, new Vector2(20, sh - 80), Color.White * alpha);
            }
        }

        // ── Nearby item pickup prompt ──────────────────────────────────────
        if (_nearbyItemName is not null)
        {
            var promptText = $"[E]  Pick up: {_nearbyItemName}";
            if (_menuFont is not null)
            {
                var ms   = _menuFont.MeasureString(promptText);
                var px   = (sw - (int)ms.X) / 2;
                var py   = sh / 2 + 74;
                _spriteBatch.Draw(_pixel, new Rectangle(px - 12, py - 5, (int)ms.X + 24, (int)ms.Y + 10), Color.Black * 0.58f);
                _spriteBatch.DrawString(_menuFont, promptText, new Vector2(px, py), new Color(255, 220, 80));
            }
            else
            {
                _spriteBatch.Draw(_pixel, new Rectangle(sw / 2 - 120, sh / 2 + 74, 240, 20), new Color(255, 220, 80) * 0.65f);
            }
        }

        // ── Door action hint (“E to open / unlock”) ───────────────────────────
        if (_nearDoorHint is not null && _nearbyItemName is null)
        {
            if (_menuFont is not null)
            {
                var dm   = _menuFont.MeasureString(_nearDoorHint);
                var dx   = (sw - (int)dm.X) / 2;
                var dy   = sh / 2 + 74;
                _spriteBatch.Draw(_pixel, new Rectangle(dx - 12, dy - 5, (int)dm.X + 24, (int)dm.Y + 10), Color.Black * 0.58f);
                _spriteBatch.DrawString(_menuFont, _nearDoorHint, new Vector2(dx, dy), new Color(120, 220, 255));
            }
        }

        // ── Door interaction message — locked / unlocked notification ─────────
        if (_doorMessageTimer > 0f && _doorMessage is not null)
        {
            var msgAlpha  = MathHelper.Clamp(_doorMessageTimer / 0.7f, 0f, 1f);
            var isLocked  = _doorMessage.StartsWith("DOOR LOCKED", StringComparison.Ordinal);
            var msgColor  = isLocked ? new Color(255, 80, 55) : new Color(80, 220, 100);
            if (_menuFont is not null)
            {
                var measured = _menuFont.MeasureString(_doorMessage);
                var mx = (sw - (int)measured.X) / 2;
                var my = sh / 2 - 64;
                _spriteBatch.Draw(_pixel, new Rectangle(mx - 14, my - 8, (int)measured.X + 28, (int)measured.Y + 16), Color.Black * 0.70f * msgAlpha);
                _spriteBatch.DrawString(_menuFont, _doorMessage, new Vector2(mx, my), msgColor * msgAlpha);
            }
            else
            {
                var barCol = isLocked ? new Color(255, 80, 55) : new Color(80, 220, 100);
                _spriteBatch.Draw(_pixel, new Rectangle(sw / 2 - 170, sh / 2 - 64, 340, 26), barCol * 0.65f * msgAlpha);
            }
        }

        // ── Locked door hint — always visible until player has the key ────────
        var hintDoor = _roomManager.CurrentRoom.Door;
        if (hintDoor?.RequiredKeyId is not null
            && _doorState.IsLocked
            && !_inventory.HasKey(hintDoor.RequiredKeyId))
        {
            var keyName  = hintDoor.KeyDisplayName ?? hintDoor.RequiredKeyId;
            var hintText = $"Find the {keyName} to unlock the door";
            if (_menuFont is not null)
            {
                var measured = _menuFont.MeasureString(hintText);
                var hx = (sw - (int)measured.X) / 2;
                var hy = sh / 2 + 44;
                // Dark backing for readability
                _spriteBatch.Draw(_pixel, new Rectangle(hx - 10, hy - 4, (int)measured.X + 20, (int)measured.Y + 8), Color.Black * 0.55f);
                _spriteBatch.DrawString(_menuFont, hintText, new Vector2(hx, hy), new Color(255, 200, 55));
            }
            else
            {
                // Font fallback — amber bar below crosshair
                _spriteBatch.Draw(_pixel, new Rectangle(sw / 2 - 130, sh / 2 + 44, 260, 18), new Color(255, 200, 55) * 0.65f);
            }
        }

        // ── Boss HP bar — top of screen ───────────────────────────────────────
        if (_roomManager.CurrentRoom.IsBossRoom && _zombieManager.Boss is { IsAlive: true } boss)
        {
            var barW    = sw - 40;
            var hpFrac  = MathHelper.Clamp(boss.HitPoints / boss.MaxHp, 0f, 1f);
            var barColor = boss.IsEnraged ? new Color(255, 140, 20) : new Color(200, 30, 30);
            // backing
            _spriteBatch.Draw(_pixel, new Rectangle(20, 16, barW, 22), Color.Black * 0.75f);
            // fill
            _spriteBatch.Draw(_pixel, new Rectangle(20, 16, (int)(barW * hpFrac), 22), barColor);
            // label
            if (_menuFont is not null)
            {
                var bossLabel = boss.IsEnraged ? "SECURITY GUARD  [ENRAGED]" : "SECURITY GUARD";
                _spriteBatch.DrawString(_menuFont, bossLabel, new Vector2(20, 42), Color.White);
            }
        }

        _spriteBatch.End();
    }

    private void TryToggleDoor()
    {
        var room      = _roomManager.CurrentRoom;
        var cameraPos = _player.CameraPosition;

        // ── Forward door ──────────────────────────────────────────────────────
        var door = room.Door;
        if (door is not null && Vector3.Distance(cameraPos, door.Position) <= door.InteractDistance)
        {
            if (_doorState.IsLocked)
            {
                // Require the matching key if the door specifies one.
                if (door.RequiredKeyId is not null && !_inventory.HasKey(door.RequiredKeyId))
                {
                    var keyName = door.KeyDisplayName ?? "key";
                    _doorMessage = $"DOOR LOCKED  —  Find the {keyName}";
                    _doorMessageTimer = 2.8f;
                    return;
                }

                // Unlock the door on first E press; a second press opens it.
                _doorState.Unlock();
                _sfxLockOpen?.Play(volume: 0.85f, pitch: 0f, pan: 0f);
                var nextRoomName = _roomManager.GetDisplayName(door.TargetRoomId);
                _doorMessage = $"Door Unlocked!     Next: {nextRoomName}";
                _doorMessageTimer = 3.5f;
                return;
            }

            _doorState.Toggle();
            _physicsWorld.SetDoorState(_doorState.IsOpen, _player.Position);
            if (_doorState.IsOpen)
            {
                _doorOpenTimer = float.Epsilon;
                _sfxDoorOpen?.Play(volume: 0.80f, pitch: 0f, pan: 0f);
            }
            return;
        }

        // ── Back door (never locked) ──────────────────────────────────────────
        var backDoor = room.BackDoor;
        if (backDoor is not null && Vector3.Distance(cameraPos, backDoor.Position) <= backDoor.InteractDistance)
        {
            if (!_backDoorState.IsOpen && _backDoorOpenTimer == 0f)
            {
                var prevRoomName = _roomManager.GetDisplayName(backDoor.TargetRoomId);
                _doorMessage = $"Going back to: {prevRoomName}";
                _doorMessageTimer = 2.2f;
                _backDoorState.Toggle();
                _backDoorOpenTimer = float.Epsilon;
                _sfxDoorOpen?.Play(volume: 0.80f, pitch: 0f, pan: 0f);
            }
        }
    }

    private void TryPickupItem()
    {
        if (_itemManager is null) return;
        var pickedUp = _itemManager.TryPickup(_player.Position, _inventory);
        if (pickedUp is not null)
        {
            _pickupNotice = $"Picked up: {pickedUp}";
            _pickupNoticeTimer = 2.5f;
            _nearbyItemName = null;
        }
    }

    private void PerformRoomTransition(string targetRoomId, bool goingBack = false)
    {
        _roomManager.LoadRoom(targetRoomId);
        if (targetRoomId == "level_complete")
        {
            _screen = GameScreen.LevelComplete;
            _levelCompleteTimer = 0f;
            ReleaseMouse();
            return;
        }
        _doorState.ResetClosed();
        _doorState.SetLocked(_roomManager.CurrentRoom.Door?.IsLocked ?? false);
        _backDoorState.ResetClosed();
        _doorOpenTimer      = 0f;
        _backDoorOpenTimer  = 0f;
        _nearbyItemName     = null;
        _nearDoorHint       = null;
        _itemManager        = new ItemManager(_roomManager.CurrentRoom);
        // When going back, spawn near the back door (+Z wall, 3 m inside) — far from the
        // forward door so the unlock hint and interact range don't trigger immediately.
        // When going back, the player came through the forward door before, so it's already unlocked.
        if (goingBack) _doorState.SetLocked(false);
        Vector3 spawnPoint = goingBack
            ? new Vector3(0f, 0f, _roomManager.CurrentRoom.Bounds.Size.Z * 0.5f - 3.0f)
            : _roomManager.CurrentRoom.PlayerSpawnPoint;
        _player.Spawn(spawnPoint);
        // When going back through the back door, face toward the +Z wall (back door).
        // Yaw = 0 → -Z (front door).  Yaw = π → +Z (back door).
        if (goingBack) _player.SetYaw(MathF.PI);
        _physicsWorld.ConfigureRoom(_roomManager.CurrentRoom, _doorState.IsOpen, _player.Position);
        _player.SetPosition(_physicsWorld.GetPlayerPosition());
        _zombieManager.LoadForRoom(_roomManager.CurrentRoom);
        _zombieManager.SetTableObstacles(BuildRoomObstacles(_roomManager.CurrentRoom));
        _previousAttackBlend = 0f;
    }

    private void TryTransitionRooms()
    {
        var room = _roomManager.CurrentRoom;
        var transition = room.Transition;
        if (transition is null) return;

        // While the door-open animation is running, don't double-fire the transition.
        if (_doorOpenTimer > 0f) return;

        if (room.Door is not null && !_doorState.IsOpen) return;

        var playerPos = _player.Position;
        var isInsideTrigger =
            playerPos.X >= transition.Min.X && playerPos.X <= transition.Max.X &&
            playerPos.Y >= transition.Min.Y && playerPos.Y <= transition.Max.Y &&
            playerPos.Z >= transition.Min.Z && playerPos.Z <= transition.Max.Z;

        if (!isInsideTrigger) return;

        PerformRoomTransition(transition.TargetRoomId);
    }

    // ── Menu action dispatch ─────────────────────────────────────────────────

    private void HandleMenuActions()
    {
        switch (_menuSystem.PendingAction)
        {
            case MenuAction.StartNewGame:    StartNewGame();                          break;
            case MenuAction.LoadGame:        LoadSavedGame(_menuSystem.ActionSlot);   break;
            case MenuAction.SaveGame:        SaveGame(_menuSystem.ActionSlot);        break;
            case MenuAction.ExitGame:        Exit();                                  break;
            case MenuAction.ExitToMainMenu:  ReturnToMainMenu();                      break;
            case MenuAction.ResumeGame:
                _screen = GameScreen.Playing;
                CaptureMouse();
                break;
            case MenuAction.ApplySettings:   ApplySettings();                         break;
        }
    }

    private void StartNewGame()
    {
        _roomManager.LoadRoom("room_001");
        _doorState.ResetClosed();
        _doorState.SetLocked(_roomManager.CurrentRoom.Door?.IsLocked ?? false);
        _backDoorState.ResetClosed();
        _backDoorOpenTimer = 0f;
        _playerHealth = 100f;
        _inventory.Reset();
        _itemManager = new ItemManager(_roomManager.CurrentRoom);
        _player.Spawn(_roomManager.CurrentRoom.PlayerSpawnPoint);
        _physicsWorld.ConfigureRoom(_roomManager.CurrentRoom, _doorState.IsOpen, _player.Position);
        _player.SetPosition(_physicsWorld.GetPlayerPosition());
        _zombieManager.ResetAllRooms();
        _zombieManager.LoadForRoom(_roomManager.CurrentRoom);
        _zombieManager.SetTableObstacles(BuildRoomObstacles(_roomManager.CurrentRoom));
        _previousAttackBlend = 0f;
        _bossDeathLootSpawned = false;
        _levelCompleteTimer   = 0f;
        _screen = GameScreen.Playing;
        CaptureMouse();
    }

    private void LoadSavedGame(int slot)
    {
        var save = SaveGameData.Load(slot);
        if (save is null) return;

        _roomManager.LoadRoom(save.CurrentRoomId);
        _doorState.ResetClosed();
        _doorState.SetLocked(_roomManager.CurrentRoom.Door?.IsLocked ?? false);
        _backDoorState.ResetClosed();
        _backDoorOpenTimer = 0f;
        _playerHealth = save.PlayerHealth;
        _inventory.Reset();
        foreach (var keyId in save.HeldKeyIds) _inventory.AddKey(keyId);
        _inventory.SetWeapon(WeaponRegistry.Get(save.CurrentWeaponId));
        _itemManager = new ItemManager(_roomManager.CurrentRoom);
        _player.Spawn(new Microsoft.Xna.Framework.Vector3(save.PlayerX, save.PlayerY, save.PlayerZ));
        _physicsWorld.ConfigureRoom(_roomManager.CurrentRoom, _doorState.IsOpen, _player.Position);
        _player.SetPosition(_physicsWorld.GetPlayerPosition());
        _zombieManager.LoadForRoom(_roomManager.CurrentRoom);
        _zombieManager.SetTableObstacles(BuildRoomObstacles(_roomManager.CurrentRoom));
        _previousAttackBlend = 0f;
        _bossDeathLootSpawned = false;
        _levelCompleteTimer   = 0f;
        _screen = GameScreen.Playing;
        CaptureMouse();
    }

    private void SaveGame(int slot)
    {
        var save = new SaveGameData
        {
            CurrentRoomId   = _roomManager.CurrentRoom.Id,
            RoomDisplayName = _roomManager.CurrentRoom.DisplayName,
            PlayerHealth    = _playerHealth,
            PlayerX         = _player.Position.X,
            PlayerY         = _player.Position.Y,
            PlayerZ         = _player.Position.Z,
            SaveTime        = DateTime.Now,
            CurrentWeaponId = _inventory.CurrentWeapon.Id,
        };
        save.HeldKeyIds.AddRange(_inventory.HeldKeyIds);
        save.Save(slot);
        _menuSystem.InvalidateSaveSlots();
    }

    private void ReturnToMainMenu()
    {
        _screen = GameScreen.MainMenu;
        _menuSystem.GoToMainMenu();
        ReleaseMouse();
        UpdateMusic(_screen);
    }

    /// <summary>
    /// Switches the looping background track based on which screen is active.
    /// Menu screens  → horror_one (creepy ambient).
    /// Playing/Paused → horror_two (in-game sci-fi horror).
    ///                   Paused lowers the volume slightly for atmosphere.
    /// Call any time _screen changes or on first load.
    /// </summary>
    private void UpdateMusic(GameScreen screen)
    {
        // Determine which song should be playing and what volume.
        Song? target = null;
        float volume = 0.55f;
        bool isMenuState = screen is GameScreen.MainMenu or GameScreen.LevelComplete;

        if (isMenuState)
        {
            target = _menuSong;
            volume = 0.55f;
        }
        else if (screen == GameScreen.Paused)
        {
            // Keep the game track playing but turn it down a little.
            target = _gameSongs[_currentGameSong];
            volume = 0.28f;
        }
        else if (screen == GameScreen.Playing)
        {
            target = _gameSongs[_currentGameSong];
            volume = 0.55f;
        }

        // Nothing to play — stop everything cleanly.
        if (target is null)
        {
            if (MediaPlayer.State != MediaState.Stopped) MediaPlayer.Stop();
            _lastMusicScreen = screen;
            return;
        }

        MediaPlayer.Volume = volume;

        // If the screen changed from menu to gameplay, advance to next gameplay track.
        if (_lastMusicScreen is GameScreen.MainMenu or GameScreen.LevelComplete && screen == GameScreen.Playing)
        {
            // Advance to next track in sequence, wrap around.
            _currentGameSong = (_currentGameSong + 1) % _gameSongs.Length;
            target = _gameSongs[_currentGameSong];
        }

        // Same track already playing — only update volume, don't restart.
        if (screen != GameScreen.Paused && screen == _lastMusicScreen) return;

        bool sameTrack =
            (isMenuState  && _lastMusicScreen is GameScreen.MainMenu or GameScreen.LevelComplete) ||
            (!isMenuState && _lastMusicScreen is GameScreen.Playing or GameScreen.Paused);

        if (sameTrack && MediaPlayer.State == MediaState.Playing)
        {
            // No track swap needed — volume was already updated above.
        }
        else
        {
            MediaPlayer.Stop();
            MediaPlayer.Play(target);
        }

        _lastMusicScreen = screen;
    }

    private void ApplySettings()
    {
        _graphics.PreferredBackBufferWidth  = _settings.ResolutionWidth;
        _graphics.PreferredBackBufferHeight = _settings.ResolutionHeight;
        _graphics.IsFullScreen = _settings.Fullscreen;
        _graphics.SynchronizeWithVerticalRetrace = _settings.VSync;
        IsFixedTimeStep = !_settings.VSync;
        _graphics.ApplyChanges();

        _player.MouseSensitivity = _settings.MouseSensitivity;
        _player.InvertMouseY     = _settings.InvertMouseY;
        _zombieWetness           = _settings.ZombieWetness;
        _settings.Save();
    }

    private Point GetMouseDelta(MouseState mouse)
    {
        if (!_isMouseCaptured || !IsActive)
        {
            return Point.Zero;
        }

        var center = new Point(Window.ClientBounds.Width / 2, Window.ClientBounds.Height / 2);
        var delta = new Point(mouse.X - center.X, mouse.Y - center.Y);
        Mouse.SetPosition(center.X, center.Y);
        return delta;
    }

    private bool IsPressed(KeyboardState keyboard, Keys key)
    {
        return keyboard.IsKeyDown(key) && !_previousKeyboard.IsKeyDown(key);
    }

    private void CaptureMouse()
    {
        _isMouseCaptured = true;
        IsMouseVisible = false;
        Mouse.SetPosition(Window.ClientBounds.Width / 2, Window.ClientBounds.Height / 2);
    }

    private void ReleaseMouse()
    {
        _isMouseCaptured = false;
        IsMouseVisible = true;
    }

    private void UpdateWindowTitle()
    {
        var room = _roomManager.CurrentRoom;
        var prompt = "";

        if (room.Door is not null)
        {
            var distance = Vector3.Distance(_player.CameraPosition, room.Door.Position);
            if (distance <= room.Door.InteractDistance)
            {
                if (_doorState.IsLocked)
                {
                    var hasKey = room.Door.RequiredKeyId is not null && _inventory.HasKey(room.Door.RequiredKeyId);
                    if (hasKey)
                    {
                        prompt = " | E: Unlock Door";
                    }
                    else
                    {
                        var keyName = room.Door.KeyDisplayName ?? room.Door.RequiredKeyId ?? "a key";
                        prompt = $" | Need: {keyName}";
                    }
                }
                else
                {
                    prompt = _doorState.IsOpen ? " | E: Close Door" : " | E: Open Door";
                }
            }
        }

        var zombieDebug = "";
        if (_zombieManager.Zombies.Count > 0)
        {
            var z = _zombieManager.Zombies[0];
            zombieDebug = $" | ZState: {z.CurrentAnimState} ({z.CurrentAnimClip})";
        }

        var texFlag = _zombieTextureLooksValid ? "Tex:OK" : "Tex:FALLBACK";
        var skinningFlag = _zombieUseSourceMaterials
            ? $" | SkinData:{(_zombieHasBlendSkinning ? "Y" : "N")} | ForceSkinFx:{(_zombieForcedSkinnedEffects ? "Y" : "N")}" : "";
        var renderFlag = _zombieRenderedAsModelLastFrame ? "ZRender:Model" : "ZRender:Primitive";
        Window.Title = $"{room.DisplayName} | HP: {(int)_playerHealth} | Tab: Toggle Mouse | LMB: Punch | RMB: Block | F2: Next Room | [: Wet- ]: Wet+{prompt}{zombieDebug} | Wet: {_zombieWetness:0.00} | {texFlag} | ZModel: {_zombieModelSource} | {renderFlag}{skinningFlag}";
    }

    private static (float Scale, float MinY) ComputeZombieModelTransformData(Model model, Matrix[] boneTransforms, float targetHeight)
    {
        model.CopyAbsoluteBoneTransformsTo(boneTransforms);

        var minY = float.MaxValue;
        var maxY = float.MinValue;

        foreach (var mesh in model.Meshes)
        {
            var sphere = mesh.BoundingSphere;
            var center = Vector3.Transform(sphere.Center, boneTransforms[mesh.ParentBone.Index]);
            minY = MathF.Min(minY, center.Y - sphere.Radius);
            maxY = MathF.Max(maxY, center.Y + sphere.Radius);
        }

        if (minY >= maxY)
        {
            return (0.0115f, 0f);
        }

        // Align zombie visual height close to the existing gameplay character height.
        var sourceHeight = maxY - minY;
        var scale = MathHelper.Clamp(targetHeight / sourceHeight, 0.005f, 1.4f);
        return (scale, minY);
    }

    private static bool HasUsableZombieTextures(Model model)
    {
        foreach (var mesh in model.Meshes)
        {
            foreach (var effect in mesh.Effects)
            {
                if (effect is BasicEffect basic && basic.Texture is Texture2D bt)
                {
                    if (!LooksLikeMagentaPlaceholder(bt))
                    {
                        return true;
                    }
                }

                if (effect is SkinnedEffect skinned && skinned.Texture is Texture2D st)
                {
                    if (!LooksLikeMagentaPlaceholder(st))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static bool LooksLikeMagentaPlaceholder(Texture2D tex)
    {
        try
        {
            var data = new Color[4];
            tex.GetData(0, new Rectangle(0, 0, 2, 2), data, 0, data.Length);
            var magentaLike = 0;
            foreach (var c in data)
            {
                if (c.R > 200 && c.B > 200 && c.G < 100)
                {
                    magentaLike++;
                }
            }

            return magentaLike >= 3;
        }
        catch
        {
            return false;
        }
    }

    private static Vector3 GetZombieFallbackMaterialColor(string meshName, int effectIndex, bool isStaggered)
    {
        var key = (meshName + "_" + effectIndex).ToLowerInvariant();

        Vector3 color;
        if (key.Contains("eye"))
        {
            color = new Vector3(0.14f, 0.03f, 0.03f);
        }
        else if (key.Contains("mouth"))
        {
            color = new Vector3(0.24f, 0.06f, 0.06f);
        }
        else if (key.Contains("shoe") || key.Contains("foot"))
        {
            color = new Vector3(0.10f, 0.10f, 0.10f);
        }
        else if (key.Contains("pant") || key.Contains("thigh") || key.Contains("calf") || key.Contains("leg"))
        {
            color = new Vector3(0.16f, 0.17f, 0.18f);
        }
        else if (key.Contains("shirt") || key.Contains("torso") || key.Contains("chest") || key.Contains("arm"))
        {
            color = new Vector3(0.12f, 0.17f, 0.24f);
        }
        else
        {
            color = new Vector3(0.44f, 0.55f, 0.43f);
        }

        if (isStaggered)
        {
            color *= new Vector3(1.05f, 1.02f, 0.92f);
        }

        return color;
    }
}
