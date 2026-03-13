using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ShadowFighter.HorrorGame.Rendering;

public sealed class DebugPrimitiveRenderer
{
    private static readonly VertexPositionColor[] UnitCubeVertices = CreateUnitCubeVertices();
    // Per-vertex face shading factors (Front=1.0, Back=0.40, Left/Right=0.68, Top=0.85, Bottom=0.48)
    // Simulates a directional light so side faces are darker than the facing surface,
    // eliminating harsh rectangle-edge silhouettes on all geometry.
    private static readonly float[] VertexFaceShading = BuildFaceShading();

    private readonly GraphicsDevice _graphicsDevice;
    private readonly BasicEffect _effect;

    public DebugPrimitiveRenderer(GraphicsDevice graphicsDevice)
    {
        _graphicsDevice = graphicsDevice;
        _effect = new BasicEffect(graphicsDevice)
        {
            VertexColorEnabled = true,
            LightingEnabled = false
        };
    }

    public void Begin(Matrix view, Matrix projection)
    {
        _effect.View = view;
        _effect.Projection = projection;
        _effect.World = Matrix.Identity;
    }

    public void DrawBox(Vector3 center, Vector3 size, Color color)
    {
        DrawOrientedBox(center, size, Quaternion.Identity, color);
    }

    public void DrawOrientedBox(Vector3 center, Vector3 size, Quaternion rotation, Color color)
    {
        _effect.World =
            Matrix.CreateScale(size) *
            Matrix.CreateFromQuaternion(rotation) *
            Matrix.CreateTranslation(center);

        var vertices = new VertexPositionColor[UnitCubeVertices.Length];
        for (var i = 0; i < UnitCubeVertices.Length; i++)
        {
            var s = VertexFaceShading[i];
            vertices[i] = new VertexPositionColor(
                UnitCubeVertices[i].Position,
                new Color((byte)(color.R * s), (byte)(color.G * s), (byte)(color.B * s)));
        }

        DrawTriangles(vertices);
        _effect.World = Matrix.Identity;
    }

    private static float[] BuildFaceShading()
    {
        // 6 faces × 6 vertices = 36.  Order: Front, Back, Left, Right, Top, Bottom.
        var factors = new float[] { 1.00f, 0.40f, 0.68f, 0.68f, 0.85f, 0.48f };
        var arr = new float[36];
        for (var face = 0; face < 6; face++)
            for (var v = 0; v < 6; v++)
                arr[face * 6 + v] = factors[face];
        return arr;
    }

    private static VertexPositionColor[] CreateUnitCubeVertices()
    {
        var h = 0.5f;

        var p000 = new Vector3(-h, -h, -h);
        var p001 = new Vector3(-h, -h, h);
        var p010 = new Vector3(-h, h, -h);
        var p011 = new Vector3(-h, h, h);
        var p100 = new Vector3(h, -h, -h);
        var p101 = new Vector3(h, -h, h);
        var p110 = new Vector3(h, h, -h);
        var p111 = new Vector3(h, h, h);

        return new VertexPositionColor[]
        {
            // Front
            new(p001, Color.White), new(p101, Color.White), new(p111, Color.White),
            new(p001, Color.White), new(p111, Color.White), new(p011, Color.White),
            // Back
            new(p100, Color.White), new(p000, Color.White), new(p010, Color.White),
            new(p100, Color.White), new(p010, Color.White), new(p110, Color.White),
            // Left
            new(p000, Color.White), new(p001, Color.White), new(p011, Color.White),
            new(p000, Color.White), new(p011, Color.White), new(p010, Color.White),
            // Right
            new(p101, Color.White), new(p100, Color.White), new(p110, Color.White),
            new(p101, Color.White), new(p110, Color.White), new(p111, Color.White),
            // Top
            new(p010, Color.White), new(p011, Color.White), new(p111, Color.White),
            new(p010, Color.White), new(p111, Color.White), new(p110, Color.White),
            // Bottom
            new(p000, Color.White), new(p100, Color.White), new(p101, Color.White),
            new(p000, Color.White), new(p101, Color.White), new(p001, Color.White)
        };
    }

    public void DrawFloor(float width, float depth, float y, Color color)
    {
        var hw = width * 0.5f;
        var hd = depth * 0.5f;

        var vertices = new VertexPositionColor[]
        {
            new(new Vector3(-hw, y, -hd), color),
            new(new Vector3(hw, y, -hd), color),
            new(new Vector3(hw, y, hd), color),
            new(new Vector3(-hw, y, -hd), color),
            new(new Vector3(hw, y, hd), color),
            new(new Vector3(-hw, y, hd), color)
        };

        DrawTriangles(vertices);
    }

    /// <summary>
    /// Draws a vertical oval cylinder (elliptical cross-section) using N-sided prism triangles.
    /// radiusX/radiusZ control the ellipse radii; height is the full height along Y.
    /// segments=10 gives a smooth-looking oval at normal game distance.
    /// </summary>
    public void DrawOvalCylinder(Vector3 center, float radiusX, float radiusZ, float height,
        Quaternion rotation, Color color, int segments = 10)
    {
        var verts = new List<VertexPositionColor>(segments * 12);
        var halfH = height * 0.5f;
        var step  = MathF.PI * 2f / segments;

        for (var i = 0; i < segments; i++)
        {
            var a0 = i       * step;
            var a1 = (i + 1) * step;

            var x0 = MathF.Cos(a0); var z0 = MathF.Sin(a0);
            var x1 = MathF.Cos(a1); var z1 = MathF.Sin(a1);

            // Side face — compute a shading factor from the outward normal
            var nx     = (x0 + x1) * 0.5f;
            var nz     = (z0 + z1) * 0.5f;
            // nz < 0 = segment faces toward player (local -Z = toPlayer in MonoGame's right-hand convention)
            var shade  = MathHelper.Clamp(0.54f - nz * 0.46f, 0.15f, 1.00f);
            var sideC  = new Color((byte)(color.R * shade), (byte)(color.G * shade), (byte)(color.B * shade));

            var b0 = Vector3.Transform(new Vector3(x0 * radiusX,  halfH, z0 * radiusZ), rotation) + center;
            var b1 = Vector3.Transform(new Vector3(x1 * radiusX,  halfH, z1 * radiusZ), rotation) + center;
            var t0 = Vector3.Transform(new Vector3(x0 * radiusX, -halfH, z0 * radiusZ), rotation) + center;
            var t1 = Vector3.Transform(new Vector3(x1 * radiusX, -halfH, z1 * radiusZ), rotation) + center;

            // Side quad (2 tris)
            verts.Add(new(t0, sideC)); verts.Add(new(b0, sideC)); verts.Add(new(b1, sideC));
            verts.Add(new(t0, sideC)); verts.Add(new(b1, sideC)); verts.Add(new(t1, sideC));

            // Top cap (light from above)
            var topC = new Color((byte)(color.R * 0.85f), (byte)(color.G * 0.85f), (byte)(color.B * 0.85f));
            var topO = Vector3.Transform(new Vector3(0f, halfH, 0f), rotation) + center;
            verts.Add(new(topO, topC)); verts.Add(new(b0, topC)); verts.Add(new(b1, topC));

            // Bottom cap (darker)
            var botC = new Color((byte)(color.R * 0.45f), (byte)(color.G * 0.45f), (byte)(color.B * 0.45f));
            var botO = Vector3.Transform(new Vector3(0f, -halfH, 0f), rotation) + center;
            verts.Add(new(botO, botC)); verts.Add(new(t1, botC)); verts.Add(new(t0, botC));
        }

        _effect.World = Matrix.Identity;
        DrawTriangles(verts.ToArray());
    }

    private void DrawTriangles(VertexPositionColor[] vertices)
    {
        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            _graphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList, vertices, 0, vertices.Length / 3);
        }
    }
}
