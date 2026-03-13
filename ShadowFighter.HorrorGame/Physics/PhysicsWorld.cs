using BepuPhysics;
using BepuPhysics.CollisionDetection;
using BepuPhysics.Collidables;
using BepuPhysics.Constraints;
using BepuUtilities;
using BepuUtilities.Memory;
using Microsoft.Xna.Framework;
using ShadowFighter.HorrorGame.Rooms;
using NumVector3 = System.Numerics.Vector3;
using NumQuaternion = System.Numerics.Quaternion;

namespace ShadowFighter.HorrorGame.Physics;

public sealed class PhysicsWorld
{
    public const float PlayerRadius = 0.33f;
    public const float PlayerHeight = 1.8f;

    private readonly BufferPool _bufferPool = new();

    private Simulation? _simulation;
    private BodyHandle _playerBody;
    private RoomDefinition? _currentRoom;
    private bool _isDoorOpen;
    private Vector3 _desiredVelocity;

    public void ConfigureRoom(RoomDefinition room, bool isDoorOpen, Vector3 playerSpawnPoint)
    {
        _currentRoom = room;
        _isDoorOpen = isDoorOpen;
        RebuildSimulation(playerSpawnPoint);
    }

    public void SetDoorState(bool isOpen, Vector3 currentPlayerPosition)
    {
        if (_currentRoom is null || _isDoorOpen == isOpen)
        {
            return;
        }

        _isDoorOpen = isOpen;
        RebuildSimulation(currentPlayerPosition);
    }

    public void SetPlayerDesiredVelocity(Vector3 desiredVelocity)
    {
        _desiredVelocity = desiredVelocity;
    }

    public Vector3 GetPlayerPosition()
    {
        if (_simulation is null)
        {
            return Vector3.Zero;
        }

        var body = _simulation.Bodies.GetBodyReference(_playerBody);
        var pose = body.Pose;
        return new Vector3(pose.Position.X, 0f, pose.Position.Z);
    }

    public Vector3 ConstrainPlayerToRoom(Vector3 playerPosition)
    {
        if (_currentRoom is null)
        {
            return playerPosition;
        }

        var room = _currentRoom;
        var half = room.Bounds.Size * 0.5f;
        var minX = room.Bounds.Center.X - half.X + PlayerRadius;
        var maxX = room.Bounds.Center.X + half.X - PlayerRadius;
        var minZ = room.Bounds.Center.Z - half.Z + PlayerRadius;
        var maxZ = room.Bounds.Center.Z + half.Z - PlayerRadius;

        // When the door is open, relax the wall bound on the door's face so the
        // player centre can reach the transition trigger that sits just past the wall.
        if (_isDoorOpen && room.Door is not null)
        {
            var door = room.Door;
            var dx = door.Position.X - room.Bounds.Center.X;
            var dz = door.Position.Z - room.Bounds.Center.Z;

            if (MathF.Abs(dz) > MathF.Abs(dx))
            {
                // Door is on a Z-facing wall (front or back).
                bool inColumn = MathF.Abs(playerPosition.X - door.Position.X) < door.Size.X * 0.5f;
                if (inColumn)
                {
                    if (dz < 0) minZ = room.Bounds.Center.Z - half.Z;  // front wall
                    else        maxZ = room.Bounds.Center.Z + half.Z;   // back wall
                }
            }
            else
            {
                // Door is on an X-facing wall (left or right).
                bool inColumn = MathF.Abs(playerPosition.Z - door.Position.Z) < door.Size.Z * 0.5f;
                if (inColumn)
                {
                    if (dx < 0) minX = room.Bounds.Center.X - half.X;  // left wall
                    else        maxX = room.Bounds.Center.X + half.X;   // right wall
                }
            }
        }

        var constrained = new Vector3(
            Microsoft.Xna.Framework.MathHelper.Clamp(playerPosition.X, minX, maxX),
            playerPosition.Y,
            Microsoft.Xna.Framework.MathHelper.Clamp(playerPosition.Z, minZ, maxZ));

        if (room.Door is not null)
        {
            constrained = ResolveDoorConstraint(constrained, room.Door, _isDoorOpen);
        }

        return constrained;
    }

    public void Step(float dt)
    {
        if (dt <= 0f || _simulation is null)
        {
            return;
        }

        var body = _simulation.Bodies.GetBodyReference(_playerBody);

        // Force deterministic prototype movement even when the dynamic body might sleep.
        var pose = body.Pose;
        pose.Position += new NumVector3(_desiredVelocity.X * dt, 0f, _desiredVelocity.Z * dt);
        body.Pose = pose;

        body.Awake = true;

        var velocity = body.Velocity;
        velocity.Linear = new NumVector3(_desiredVelocity.X, 0f, _desiredVelocity.Z);
        velocity.Angular = NumVector3.Zero;
        body.Velocity = velocity;

        _simulation.Timestep(dt);

        pose = body.Pose;
        pose.Position.Y = PlayerHeight * 0.5f;
        body.Pose = pose;
    }

    public void SetPlayerPosition(Vector3 playerPosition)
    {
        if (_simulation is null)
        {
            return;
        }

        var body = _simulation.Bodies.GetBodyReference(_playerBody);
        var pose = body.Pose;
        pose.Position = new NumVector3(playerPosition.X, PlayerHeight * 0.5f, playerPosition.Z);
        body.Pose = pose;
    }

    private void RebuildSimulation(Vector3 playerPosition)
    {
        if (_currentRoom is null)
        {
            return;
        }

        _simulation?.Dispose();
        _simulation = Simulation.Create(
            _bufferPool,
            new NarrowPhaseCallbacks(),
            new PoseIntegratorCallbacks(new NumVector3(0f, 0f, 0f)),
            new SolveDescription(8, 1));

        BuildRoomStaticColliders(_currentRoom, _isDoorOpen);
        CreatePlayerBody(playerPosition);
    }

    private void CreatePlayerBody(Vector3 playerPosition)
    {
        if (_simulation is null)
        {
            return;
        }

        var capsule = new Capsule(PlayerRadius, PlayerHeight - PlayerRadius * 2f);
        var capsuleShape = _simulation.Shapes.Add(capsule);
        var inertia = capsule.ComputeInertia(1f);

        var bodyDescription = BodyDescription.CreateDynamic(
            new NumVector3(playerPosition.X, PlayerHeight * 0.5f, playerPosition.Z),
            inertia,
            new CollidableDescription(capsuleShape, 0.1f),
            new BodyActivityDescription(0.01f));

        _playerBody = _simulation.Bodies.Add(bodyDescription);
    }

    private void BuildRoomStaticColliders(RoomDefinition room, bool isDoorOpen)
    {
        var center = room.Bounds.Center;
        var size = room.Bounds.Size;
        var wallThickness = 0.2f;

        var halfW = size.X * 0.5f;
        var halfH = size.Y * 0.5f;
        var halfD = size.Z * 0.5f;
        var minY = center.Y - halfH;
        var maxY = center.Y + halfH;

        AddStaticBox(new Vector3(center.X, minY + 0.05f, center.Z), new Vector3(size.X, 0.1f, size.Z));
        AddStaticBox(new Vector3(center.X, maxY - 0.05f, center.Z), new Vector3(size.X, 0.1f, size.Z));

        AddStaticBox(new Vector3(center.X - halfW + wallThickness * 0.5f, center.Y, center.Z), new Vector3(wallThickness, size.Y, size.Z));
        AddStaticBox(new Vector3(center.X + halfW - wallThickness * 0.5f, center.Y, center.Z), new Vector3(wallThickness, size.Y, size.Z));

        if (room.Door is null)
        {
            AddStaticBox(new Vector3(center.X, center.Y, center.Z - halfD + wallThickness * 0.5f), new Vector3(size.X, size.Y, wallThickness));
        }
        else
        {
            AddFrontWallAroundDoor(room, center, size, wallThickness);
            if (!isDoorOpen)
            {
                AddStaticBox(room.Door.Position, room.Door.Size);
            }
        }

        AddBackWallWithWindows(center, size, wallThickness);
        BuildFurnitureColliders(room);
    }

    /// <summary>
    /// Adds solid physics boxes for in-room furniture so the player cannot walk through tables/benches.
    /// Geometry must stay in sync with DrawRoomDecor and BuildRoomObstacles in GameHost.
    /// </summary>
    private void BuildFurnitureColliders(RoomDefinition room)
    {
        var cx    = room.Bounds.Center.X;
        var cz    = room.Bounds.Center.Z;
        var halfW = room.Bounds.Size.X * 0.5f;
        var halfD = room.Bounds.Size.Z * 0.5f;
        const float tableH = 1.0f;  // tall enough to block the capsule body

        void AddTable(float x, float z, float hx, float hz) =>
            AddStaticBox(new Vector3(x, tableH * 0.5f, z), new Vector3(hx * 2f, tableH, hz * 2f));

        if (room.Id == "room_002")
        {
            AddTable(cx - halfW + 0.80f, cz - halfD + 0.60f, 0.60f, 0.40f);
            AddTable(cx + halfW - 0.80f, cz - halfD + 0.60f, 0.60f, 0.40f);
            AddTable(cx - halfW + 0.80f, cz + halfD - 0.60f, 0.60f, 0.40f);
            AddTable(cx + halfW - 0.80f, cz + halfD - 0.60f, 0.60f, 0.40f);
            AddTable(cx + halfW - 1.85f, cz - halfD + 0.92f, 0.30f, 0.30f);
        }
        else if (room.Id == "room_003")
        {
            // Central changing bench (3.0 × 0.50 m)
            AddTable(cx, cz, 1.50f, 0.25f);
        }
        else if (room.Id == "room_004")
        {
            AddTable(cx - 2.6f, cz - halfD + 0.70f, 1.20f, 0.43f);
            AddTable(cx + 2.6f, cz - halfD + 0.70f, 1.20f, 0.43f);
        }
        else if (room.Id == "room_001" ||
                 (room.Id != "room_005" && room.Id != "room_006"))
        {
            // Wood corner tables for room_001 and any unrecognised rooms
            AddTable(cx - halfW + 0.80f, cz - halfD + 0.60f, 0.60f, 0.40f);
            AddTable(cx + halfW - 0.80f, cz - halfD + 0.60f, 0.60f, 0.40f);
            AddTable(cx - halfW + 0.80f, cz + halfD - 0.60f, 0.60f, 0.40f);
            AddTable(cx + halfW - 0.80f, cz + halfD - 0.60f, 0.60f, 0.40f);
        }
    }

    private void AddFrontWallAroundDoor(RoomDefinition room, Vector3 center, Vector3 size, float wallThickness)
    {
        var halfW = size.X * 0.5f;
        var halfH = size.Y * 0.5f;
        var maxY = center.Y + halfH;
        var wallZ = center.Z - size.Z * 0.5f + wallThickness * 0.5f;

        var door = room.Door!;
        var doorLeft = door.Position.X - door.Size.X * 0.5f;
        var doorRight = door.Position.X + door.Size.X * 0.5f;
        var doorTop = door.Position.Y + door.Size.Y * 0.5f;

        var leftWidth = doorLeft - (center.X - halfW);
        if (leftWidth > 0.05f)
        {
            AddStaticBox(new Vector3(center.X - halfW + leftWidth * 0.5f, center.Y, wallZ), new Vector3(leftWidth, size.Y, wallThickness));
        }

        var rightWidth = (center.X + halfW) - doorRight;
        if (rightWidth > 0.05f)
        {
            AddStaticBox(new Vector3(doorRight + rightWidth * 0.5f, center.Y, wallZ), new Vector3(rightWidth, size.Y, wallThickness));
        }

        var topHeight = maxY - doorTop;
        if (topHeight > 0.05f)
        {
            AddStaticBox(new Vector3(door.Position.X, doorTop + topHeight * 0.5f, wallZ), new Vector3(door.Size.X, topHeight, wallThickness));
        }
    }

    private void AddBackWallWithWindows(Vector3 center, Vector3 size, float wallThickness)
    {
        var halfW = size.X * 0.5f;
        var halfH = size.Y * 0.5f;
        var minY = center.Y - halfH;
        var maxY = center.Y + halfH;
        var wallZ = center.Z + size.Z * 0.5f - wallThickness * 0.5f;

        var windowWidth = 2.2f;
        var windowHeight = 1.2f;
        var windowCenterY = 1.9f;
        var window1CenterX = center.X - 2.2f;
        var window2CenterX = center.X + 2.2f;

        var winBottom = windowCenterY - windowHeight * 0.5f;
        var winTop = windowCenterY + windowHeight * 0.5f;

        var bottomBand = winBottom - minY;
        if (bottomBand > 0.05f)
        {
            AddStaticBox(new Vector3(center.X, minY + bottomBand * 0.5f, wallZ), new Vector3(size.X, bottomBand, wallThickness));
        }

        var topBand = maxY - winTop;
        if (topBand > 0.05f)
        {
            AddStaticBox(new Vector3(center.X, winTop + topBand * 0.5f, wallZ), new Vector3(size.X, topBand, wallThickness));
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
            AddStaticBox(new Vector3(wallLeft + leftStrip * 0.5f, windowCenterY, wallZ), new Vector3(leftStrip, windowHeight, wallThickness));
        }

        var middleStrip = w2Left - w1Right;
        if (middleStrip > 0.05f)
        {
            AddStaticBox(new Vector3(w1Right + middleStrip * 0.5f, windowCenterY, wallZ), new Vector3(middleStrip, windowHeight, wallThickness));
        }

        var rightStrip = wallRight - w2Right;
        if (rightStrip > 0.05f)
        {
            AddStaticBox(new Vector3(w2Right + rightStrip * 0.5f, windowCenterY, wallZ), new Vector3(rightStrip, windowHeight, wallThickness));
        }
    }

    private void AddStaticBox(Vector3 center, Vector3 size)
    {
        if (_simulation is null)
        {
            return;
        }

        var shape = _simulation.Shapes.Add(new Box(size.X, size.Y, size.Z));
        _simulation.Statics.Add(new StaticDescription(
            new NumVector3(center.X, center.Y, center.Z),
            NumQuaternion.Identity,
            shape));
    }

    private static Vector3 ResolveDoorConstraint(Vector3 playerPosition, RoomDoor door, bool isDoorOpen)
    {
        if (isDoorOpen)
        {
            return playerPosition;
        }

        var min = door.Position - door.Size * 0.5f;
        var max = door.Position + door.Size * 0.5f;
        min.X -= PlayerRadius;
        max.X += PlayerRadius;
        min.Z -= PlayerRadius;
        max.Z += PlayerRadius;

        var inside =
            playerPosition.X >= min.X && playerPosition.X <= max.X &&
            playerPosition.Z >= min.Z && playerPosition.Z <= max.Z;

        if (!inside)
        {
            return playerPosition;
        }

        var dxToMin = MathF.Abs(playerPosition.X - min.X);
        var dxToMax = MathF.Abs(max.X - playerPosition.X);
        var dzToMin = MathF.Abs(playerPosition.Z - min.Z);
        var dzToMax = MathF.Abs(max.Z - playerPosition.Z);

        var smallest = MathF.Min(MathF.Min(dxToMin, dxToMax), MathF.Min(dzToMin, dzToMax));

        if (smallest == dxToMin)
        {
            playerPosition.X = min.X;
        }
        else if (smallest == dxToMax)
        {
            playerPosition.X = max.X;
        }
        else if (smallest == dzToMin)
        {
            playerPosition.Z = min.Z;
        }
        else
        {
            playerPosition.Z = max.Z;
        }

        return playerPosition;
    }

    private struct NarrowPhaseCallbacks : INarrowPhaseCallbacks
    {
        public readonly void Initialize(Simulation simulation)
        {
        }

        public readonly void Dispose()
        {
        }

        public readonly bool AllowContactGeneration(int workerIndex, CollidableReference a, CollidableReference b, ref float speculativeMargin)
        {
            return true;
        }

        public readonly bool AllowContactGeneration(int workerIndex, CollidablePair pair, int childIndexA, int childIndexB)
        {
            return true;
        }

        public readonly bool ConfigureContactManifold<TManifold>(
            int workerIndex,
            CollidablePair pair,
            ref TManifold manifold,
            out PairMaterialProperties pairMaterial)
            where TManifold : unmanaged, IContactManifold<TManifold>
        {
            pairMaterial.FrictionCoefficient = 2f;
            pairMaterial.MaximumRecoveryVelocity = 2f;
            pairMaterial.SpringSettings = new SpringSettings(30f, 1f);
            return true;
        }

        public readonly bool ConfigureContactManifold(
            int workerIndex,
            CollidablePair pair,
            int childIndexA,
            int childIndexB,
            ref ConvexContactManifold manifold)
        {
            return true;
        }
    }

    private struct PoseIntegratorCallbacks : IPoseIntegratorCallbacks
    {
        private readonly NumVector3 _gravity;

        public PoseIntegratorCallbacks(NumVector3 gravity)
        {
            _gravity = gravity;
        }

        public readonly AngularIntegrationMode AngularIntegrationMode => AngularIntegrationMode.Nonconserving;

        public readonly bool AllowSubstepsForUnconstrainedBodies => false;

        public readonly bool IntegrateVelocityForKinematics => false;

        public readonly void Initialize(Simulation simulation)
        {
        }

        public readonly void PrepareForIntegration(float dt)
        {
        }

        public readonly void IntegrateVelocity(
            System.Numerics.Vector<int> bodyIndices,
            Vector3Wide position,
            QuaternionWide orientation,
            BodyInertiaWide localInertia,
            System.Numerics.Vector<int> integrationMask,
            int workerIndex,
            System.Numerics.Vector<float> dt,
            ref BodyVelocityWide velocity)
        {
            var gravityWide = Vector3Wide.Broadcast(_gravity);
            Vector3Wide.Scale(gravityWide, dt, out var gravityDt);
            velocity.Linear += gravityDt;
        }
    }
}
