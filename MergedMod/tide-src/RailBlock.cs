using Engine;
using Engine.Graphics;

namespace Game;

/// <summary>Low straight rail. Data 0 runs north/south, data 1 east/west.</summary>
public sealed class RailBlock : CubeBlock
{
    public const int Index = 824;

    private static readonly BoundingBox[] s_boxes =
    {
        new(new Vector3(0f, 0f, 0f), new Vector3(1f, 0.08f, 1f))
    };

    public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry,
        int value, int x, int y, int z)
    {
        generator.GenerateCubeVertices(this, value, x, y, z,
            0.08f, 0.08f, 0.08f, 0.08f,
            Color.White, Color.White, Color.White, Color.White, Color.White,
            -1, geometry.OpaqueSubsetsByFace);
    }

    public override void DrawBlock(PrimitivesRenderer3D renderer, int value, Color color, float size,
        ref Matrix matrix, DrawBlockEnvironmentData environmentData)
    {
        BlocksManager.DrawCubeBlock(renderer, value, new Vector3(size, 0.08f * size, size),
            ref matrix, color, color, environmentData);
    }

    public override BlockPlacementData GetPlacementValue(SubsystemTerrain terrain, ComponentMiner miner,
        int value, TerrainRaycastResult result)
    {
        Vector3 forward = Matrix.CreateFromQuaternion(miner.ComponentCreature.ComponentCreatureModel.EyeRotation).Forward;
        int direction = MathUtils.Abs(forward.X) > MathUtils.Abs(forward.Z) ? 1 : 0;
        return new BlockPlacementData
        {
            Value = Terrain.MakeBlockValue(Index, 0, direction),
            CellFace = result.CellFace
        };
    }

    public override BoundingBox[] GetCustomCollisionBoxes(SubsystemTerrain terrain, int value) => s_boxes;

    public static int GetDirection(int value) => Terrain.ExtractData(value) & 1;
}
