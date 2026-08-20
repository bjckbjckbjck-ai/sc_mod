using Engine;
using Engine.Graphics;

namespace Game;

public sealed class WatertightTrapdoorBlock : TrapdoorBlock
{
    public const int Index = 827;

    public WatertightTrapdoorBlock() : base("Models/WoodenTrapdoor")
    {
    }
}

public sealed class ReinforcedGlassBlock : AlphaTestCubeBlock
{
    public const int Index = 828;
}

public sealed class SealedBulkheadBlock : CubeBlock
{
    public const int Index = 829;
}

public sealed class PassiveUnderwaterLampBlock : CubeBlock
{
    public const int Index = 830;
}

/// <summary>
/// Keeps the original lightbulb's voltage/data protocol but presents it as a
/// full waterproof cube. This preserves native electrical synchronization.
/// </summary>
public sealed class PoweredUnderwaterLampBlock : LightbulbBlock
{
    public new const int Index = 831;
    private static readonly BoundingBox[] s_collisionBoxes =
        { new(Vector3.Zero, Vector3.One) };

    public override BoundingBox[] GetCustomCollisionBoxes(SubsystemTerrain terrain, int value)
        => s_collisionBoxes;

    public override void GenerateTerrainVertices(BlockGeometryGenerator generator,
        TerrainGeometry geometry, int value, int x, int y, int z)
    {
        generator.GenerateCubeVertices(this, value, x, y, z, Color.White,
            geometry.OpaqueSubsetsByFace);
    }

    public override void DrawBlock(PrimitivesRenderer3D renderer, int value,
        Color color, float size, ref Matrix matrix, DrawBlockEnvironmentData environmentData)
    {
        BlocksManager.DrawCubeBlock(renderer, value, new Vector3(size),
            ref matrix, color, color, environmentData);
    }
}
