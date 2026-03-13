using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ShadowFighter.HorrorGame.Gameplay;

public sealed class PlayerController
{
    public Vector3 Position { get; private set; }

    public float Yaw { get; private set; }

    public float Pitch { get; private set; }

    public Vector3 CameraPosition => Position + new Vector3(0f, EyeHeight, 0f);

    public Vector3 Forward
    {
        get
        {
            var cosPitch = MathF.Cos(Pitch);
            return Vector3.Normalize(new Vector3(
                MathF.Sin(Yaw) * cosPitch,
                MathF.Sin(Pitch),
                -MathF.Cos(Yaw) * cosPitch));
        }
    }

    public Vector3 Right => Vector3.Normalize(new Vector3(MathF.Cos(Yaw), 0f, MathF.Sin(Yaw)));

    public float MoveSpeed { get; set; } = 4f;

    public Vector3 DesiredVelocity { get; private set; }

    public float MouseSensitivity { get; set; } = 0.0032f;

    public bool InvertMouseY { get; set; } = false;

    public float EyeHeight { get; set; } = 1.7f;

    public void Spawn(Vector3 spawnPoint)
    {
        Position = spawnPoint;
        Yaw = 0f;
        Pitch = 0f;
        DesiredVelocity = Vector3.Zero;
    }

    public void SetYaw(float yaw) => Yaw = yaw;

    public void SetPosition(Vector3 position)
    {
        Position = position;
    }

    public void Update(GameTime gameTime, KeyboardState keyboard, Point mouseDelta)
    {
        Yaw   += mouseDelta.X * MouseSensitivity;
        Pitch += mouseDelta.Y * MouseSensitivity * (InvertMouseY ? 1f : -1f);
        Pitch  = MathHelper.Clamp(Pitch, -1.45f, 1.45f);

        var input = Vector3.Zero;

        if (keyboard.IsKeyDown(Keys.W))
        {
            input += Forward;
        }

        if (keyboard.IsKeyDown(Keys.S))
        {
            input -= Forward;
        }

        if (keyboard.IsKeyDown(Keys.A))
        {
            input -= Right;
        }

        if (keyboard.IsKeyDown(Keys.D))
        {
            input += Right;
        }

        input.Y = 0f;

        if (input != Vector3.Zero)
        {
            input.Normalize();
            DesiredVelocity = input * MoveSpeed;
        }
        else
        {
            DesiredVelocity = Vector3.Zero;
        }
    }

    public Matrix BuildViewMatrix()
    {
        return Matrix.CreateLookAt(CameraPosition, CameraPosition + Forward, Vector3.Up);
    }
}
