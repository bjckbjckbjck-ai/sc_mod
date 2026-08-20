using System.Linq;
using Engine;
using Game.NetWork;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game;

/// <summary>Places a server-authoritative minecart on a rail.</summary>
public sealed class SubsystemMinecartBlockBehavior : SubsystemBlockBehavior
{
    private SubsystemBodies m_bodies;

    public override int[] HandledBlocks => new[] { MinecartBlock.Index };

    public override void Load(ValuesDictionary values)
    {
        base.Load(values);
        m_bodies = Project.FindSubsystem<SubsystemBodies>(true);
    }

    public override bool OnUse(Ray3 ray, ComponentMiner miner)
    {
        if (Terrain.ExtractContents(miner.ActiveBlockValue) != MinecartBlock.Index)
            return false;

        TerrainRaycastResult? hit = miner.Raycast<TerrainRaycastResult>(ray, RaycastMode.Digging);
        if (!hit.HasValue)
            return false;

        Point3 cell = hit.Value.CellFace.Point;
        int railValue = Project.FindSubsystem<SubsystemTerrain>(true).Terrain.GetCellValue(cell.X, cell.Y, cell.Z);
        if (Terrain.ExtractContents(railValue) != RailBlock.Index)
        {
            miner.ComponentPlayer?.ComponentGui.DisplaySmallMessage("矿车只能放在铁轨上。",
                Color.White, false, false);
            return true;
        }

        if (CommonLib.WorkType == WorkType.Client)
            return true;

        DynamicArray<ComponentBody> nearby = new();
        Vector3 position = new(cell.X + 0.5f, cell.Y + 0.42f, cell.Z + 0.5f);
        m_bodies.FindBodiesInArea(position.XZ - new Vector2(1.2f), position.XZ + new Vector2(1.2f), nearby);
        if (nearby.Any(b => b.Entity.FindComponent<ComponentMinecart>() != null))
        {
            miner.ComponentPlayer?.ComponentGui.DisplaySmallMessage("这段铁轨上已有矿车。",
                Color.White, false, false);
            return true;
        }

        Entity cart = CreateMinecart(position, RailBlock.GetDirection(railValue));
        if (cart != null)
            miner.RemoveActiveTool(1);
        return true;
    }

    private Entity CreateMinecart(Vector3 position, int direction)
    {
        try
        {
            ValuesDictionary boat = DatabaseManager.FindEntityValuesDictionary("Boat", true);
            ValuesDictionary values = new();
            values.PopulateFromDatabaseObject(boat.DatabaseObject);

            ValuesDictionary controller = DatabaseManager.FindValuesDictionaryForComponent(values, typeof(ComponentBoat));
            controller.SetValue("Class", typeof(ComponentMinecart).FullName);

            ValuesDictionary damage = DatabaseManager.FindValuesDictionaryForComponent(values, typeof(ComponentDamage));
            if (damage != null)
            {
                damage.SetValue("Hitpoints", 5f);
                damage.SetValue("AttackResilience", 80f);
            }

            Entity entity = Project.CreateEntity(values);
            ComponentBody body = entity.FindComponent<ComponentBody>(true);
            body.Position = position;
            body.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY,
                direction == 1 ? MathUtils.PI / 2f : 0f);
            Project.AddEntity(entity);
            return entity;
        }
        catch (System.Exception ex)
        {
            Log.Error("[矿车] 创建失败: " + ex);
            return null;
        }
    }
}
