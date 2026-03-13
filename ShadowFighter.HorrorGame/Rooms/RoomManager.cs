using Microsoft.Xna.Framework;
using System.Text.Json;

namespace ShadowFighter.HorrorGame.Rooms;

public sealed class RoomManager
{
    private readonly Dictionary<string, RoomDefinition> _rooms;
    private readonly List<string> _roomOrder;
    private int _roomOrderIndex;

    public RoomDefinition CurrentRoom { get; private set; }

    public RoomManager()
    {
        _rooms = LoadRoomsFromJson() ?? BuildFallbackRooms();
        _roomOrder = _rooms.Keys.OrderBy(id => id).ToList();
        _roomOrderIndex = 0;

        CurrentRoom = _rooms[_roomOrder[_roomOrderIndex]];
    }

    public void LoadRoom(string roomId)
    {
        if (!_rooms.TryGetValue(roomId, out var room))
        {
            return;
        }

        CurrentRoom = room;
        _roomOrderIndex = _roomOrder.IndexOf(roomId);
    }

    public string GetDisplayName(string roomId) =>
        _rooms.TryGetValue(roomId, out var r) ? r.DisplayName : roomId;

    public void LoadNextRoom()
    {
        _roomOrderIndex = (_roomOrderIndex + 1) % _roomOrder.Count;
        CurrentRoom = _rooms[_roomOrder[_roomOrderIndex]];
    }

    private static Dictionary<string, RoomDefinition>? LoadRoomsFromJson()
    {
        try
        {
            var dataPath = Path.Combine(AppContext.BaseDirectory, "Data", "rooms.json");
            if (!File.Exists(dataPath))
            {
                return null;
            }

            var json = File.ReadAllText(dataPath);
            var dto = JsonSerializer.Deserialize<RoomsFileDto>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (dto?.Rooms is null || dto.Rooms.Count == 0)
            {
                return null;
            }

            return dto.Rooms.ToDictionary(r => r.Id, MapRoom);
        }
        catch
        {
            return null;
        }
    }

    private static RoomDefinition MapRoom(RoomDefinitionDto dto)
    {
        var room = new RoomDefinition
        {
            Id = dto.Id,
            DisplayName = dto.DisplayName,
            PlayerSpawnPoint = ToVector3(dto.PlayerSpawnPoint),
            ClearColor = ToColor(dto.ClearColor),
            ConnectedRoomIds = dto.ConnectedRoomIds,
            ZombieCount    = dto.ZombieCount,
            ZombieVariants = dto.ZombieVariants,
            IsBossRoom     = dto.IsBossRoom,
            Bounds = new RoomBounds
            {
                Center = ToVector3(dto.Bounds.Center),
                Size = ToVector3(dto.Bounds.Size)
            },
            Door = dto.Door is null
                ? null
                : new RoomDoor
                {
                    Position = ToVector3(dto.Door.Position),
                    Size = ToVector3(dto.Door.Size),
                    TargetRoomId = dto.Door.TargetRoomId,
                    InteractDistance = dto.Door.InteractDistance,
                    IsLocked = dto.Door.IsLocked,
                    RequiredKeyId = dto.Door.RequiredKeyId,
                    KeyDisplayName = dto.Door.KeyDisplayName,
                },
            BackDoor = dto.BackDoor is null
                ? null
                : new RoomDoor
                {
                    Position = ToVector3(dto.BackDoor.Position),
                    Size = ToVector3(dto.BackDoor.Size),
                    TargetRoomId = dto.BackDoor.TargetRoomId,
                    InteractDistance = dto.BackDoor.InteractDistance,
                    IsLocked = false,
                    RequiredKeyId = null,
                    KeyDisplayName = null,
                },
            Transition = dto.Transition is null
                ? null
                : new RoomTransition
                {
                    Min = ToVector3(dto.Transition.Min),
                    Max = ToVector3(dto.Transition.Max),
                    TargetRoomId = dto.Transition.TargetRoomId
                }
        };

        room.Items.AddRange(dto.Items.Select(d => new WorldItemData
        {
            ItemId      = d.ItemId,
            Type        = d.Type,
            DisplayName = d.DisplayName,
            Position    = d.Position,
            PickupRadius = d.PickupRadius,
        }));

        return room;
    }

    private static Vector3 ToVector3(float[] values)
    {
        return new Vector3(values[0], values[1], values[2]);
    }

    private static Color ToColor(int[] values)
    {
        return new Color(values[0], values[1], values[2]);
    }

    private static Dictionary<string, RoomDefinition> BuildFallbackRooms()
    {
        return new Dictionary<string, RoomDefinition>
        {
            ["room_001"] = new RoomDefinition
            {
                Id = "room_001",
                DisplayName = "Security Office",
                PlayerSpawnPoint = new Vector3(0f, 0f, 0f),
                ClearColor = new Color(8, 15, 20),
                ConnectedRoomIds = ["room_002"],
                ZombieCount = 1,
                Bounds = new RoomBounds
                {
                    Center = new Vector3(0f, 1.5f, 0f),
                    Size = new Vector3(12f, 4.6f, 12f)
                },
                Door = new RoomDoor
                {
                    Position = new Vector3(0f, 1.1f, -5.7f),
                    Size = new Vector3(1.4f, 2.2f, 0.2f),
                    TargetRoomId = "room_002",
                    InteractDistance = 2.2f
                },
                Transition = new RoomTransition
                {
                    Min = new Vector3(-0.8f, 0f, -6.2f),
                    Max = new Vector3(0.8f, 2.2f, -5.8f),
                    TargetRoomId = "room_002"
                }
            },
            ["room_002"] = new RoomDefinition
            {
                Id = "room_002",
                DisplayName = "Maintenance Hall",
                PlayerSpawnPoint = new Vector3(2f, 0f, -3f),
                ClearColor = new Color(20, 10, 10),
                ConnectedRoomIds = ["room_001", "room_003"],
                ZombieCount = 1,
                Bounds = new RoomBounds
                {
                    Center = new Vector3(0f, 1.5f, 0f),
                    Size = new Vector3(18f, 4.6f, 12f)
                },
                Transition = new RoomTransition
                {
                    Min = new Vector3(-8.8f, 0f, -1f),
                    Max = new Vector3(-8.2f, 2.2f, 1f),
                    TargetRoomId = "room_001"
                }
            },
            ["room_003"] = new RoomDefinition
            {
                Id = "room_003",
                DisplayName = "Cold Storage",
                PlayerSpawnPoint = new Vector3(-2f, 0f, 1f),
                ClearColor = new Color(5, 10, 22),
                ConnectedRoomIds = ["room_002", "room_004"],
                ZombieCount = 2,
                Bounds = new RoomBounds
                {
                    Center = new Vector3(0f, 1.5f, 0f),
                    Size = new Vector3(12f, 4.6f, 18f)
                },
                Door = new RoomDoor
                {
                    Position = new Vector3(0f, 1.1f, -8.7f),
                    Size = new Vector3(1.4f, 2.2f, 0.2f),
                    TargetRoomId = "room_004",
                    InteractDistance = 2.2f,
                    IsLocked = true
                },
                Transition = new RoomTransition
                {
                    Min = new Vector3(-0.9f, 0f, -9.1f),
                    Max = new Vector3(0.9f, 2.2f, -8.5f),
                    TargetRoomId = "room_004"
                }
            },
            ["room_004"] = new RoomDefinition
            {
                Id = "room_004",
                DisplayName = "Generator Room",
                PlayerSpawnPoint = new Vector3(0f, 0f, 4f),
                ClearColor = new Color(18, 12, 5),
                ConnectedRoomIds = ["room_003"],
                ZombieCount = 3,
                Bounds = new RoomBounds
                {
                    Center = new Vector3(0f, 1.5f, 0f),
                    Size = new Vector3(14f, 4.6f, 14f)
                },
                Door = new RoomDoor
                {
                    Position = new Vector3(0f, 1.1f, 6.7f),
                    Size = new Vector3(1.4f, 2.2f, 0.2f),
                    TargetRoomId = "room_003",
                    InteractDistance = 2.2f
                },
                Transition = new RoomTransition
                {
                    Min = new Vector3(-0.9f, 0f, 7.0f),
                    Max = new Vector3(0.9f, 2.2f, 7.4f),
                    TargetRoomId = "room_003"
                }
            }
        };
    }

    private sealed class RoomsFileDto
    {
        public List<RoomDefinitionDto> Rooms { get; set; } = [];
    }

    private sealed class RoomDefinitionDto
    {
        public required string Id { get; set; }

        public required string DisplayName { get; set; }

        public required float[] PlayerSpawnPoint { get; set; }

        public required int[] ClearColor { get; set; }

        public required List<string> ConnectedRoomIds { get; set; }

        public int ZombieCount { get; set; }

        public List<string> ZombieVariants { get; set; } = [];

        public bool IsBossRoom { get; set; }

        public required RoomBoundsDto Bounds { get; set; }

        public RoomDoorDto? Door { get; set; }

        public RoomDoorDto? BackDoor { get; set; }

        public RoomTransitionDto? Transition { get; set; }

        public List<WorldItemDataDto> Items { get; set; } = [];
    }

    private sealed class RoomBoundsDto
    {
        public required float[] Center { get; set; }

        public required float[] Size { get; set; }
    }

    private sealed class RoomDoorDto
    {
        public required float[] Position { get; set; }

        public required float[] Size { get; set; }

        public required string TargetRoomId { get; set; }

        public float InteractDistance { get; set; } = 2f;

        public bool IsLocked { get; set; }

        public string? RequiredKeyId { get; set; }

        public string? KeyDisplayName { get; set; }
    }

    private sealed class WorldItemDataDto
    {
        public required string  ItemId       { get; set; }
        public required string  Type         { get; set; }
        public string           DisplayName  { get; set; } = "";
        public required float[] Position     { get; set; }
        public float            PickupRadius { get; set; } = 1.2f;
    }

    private sealed class RoomTransitionDto
    {
        public required float[] Min { get; set; }

        public required float[] Max { get; set; }

        public required string TargetRoomId { get; set; }
    }
}
