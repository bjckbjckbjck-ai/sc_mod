using Engine;
using Game.NetWork;
using TemplatesDatabase;

namespace Game;

/// <summary>Boat-compatible mount controller constrained to straight rails.</summary>
public sealed class ComponentMinecart : ComponentBoat, IUpdateable
{
    private SubsystemTerrain m_terrain;
    private float m_speed;

    public new UpdateOrder UpdateOrder => UpdateOrder.Default;

    public override void Load(ValuesDictionary values, GameEntitySystem.IdToEntityMap idMap)
    {
        base.Load(values, idMap);
        m_terrain = Project.FindSubsystem<SubsystemTerrain>(true);
    }

    public new void Update(float dt)
    {
        // Only the host simulates vehicle physics. ComponentBody replication
        // supplies the same position/rotation to all clients.
        if (CommonLib.WorkType == WorkType.Client)
        {
            MoveOrder = 0f;
            TurnOrder = 0f;
            return;
        }

        if (!TryGetRail(out int x, out int y, out int z, out int railValue))
        {
            m_speed *= MathUtils.Pow(0.2f, dt);
            m_componentBody.Velocity = new Vector3(0f, m_componentBody.Velocity.Y, 0f);
            MoveOrder = 0f;
            TurnOrder = 0f;
            return;
        }

        bool eastWest = RailBlock.GetDirection(railValue) == 1;
        Vector3 axis = eastWest ? Vector3.UnitX : Vector3.UnitZ;
        float currentAlong = Vector3.Dot(m_componentBody.Velocity, axis);
        if (MathUtils.Abs(m_speed) < 0.05f && MathUtils.Abs(currentAlong) > 0.05f)
            m_speed = currentAlong;

        // Forward/backward controls choose travel direction. A cart coasts
        // when controls are released, like a simple unpowered MC minecart.
        float input = MoveOrder;
        if (input != 0f)
        {
            float facing = Vector3.Dot(m_componentBody.Matrix.Forward, axis);
            float sign = MathUtils.Abs(facing) > 0.2f ? MathUtils.Sign(facing) : 1f;
            m_speed += input * sign * 9f * dt;
        }
        m_speed *= MathUtils.Pow(0.82f, dt);
        m_speed = MathUtils.Clamp(m_speed, -12f, 12f);

        // Stop cleanly at an absent next rail instead of flying off as a boat.
        int step = m_speed > 0f ? 1 : (m_speed < 0f ? -1 : 0);
        if (step != 0 && NearRailEnd(eastWest, x, z, step)
            && !HasCompatibleRail(x + (eastWest ? step : 0), y, z + (eastWest ? 0 : step), eastWest))
            m_speed = 0f;

        Vector3 p = m_componentBody.Position;
        float targetX = eastWest ? p.X : x + 0.5f;
        float targetZ = eastWest ? z + 0.5f : p.Z;
        p.X = MathUtils.Lerp(p.X, targetX, MathUtils.Saturate(12f * dt));
        p.Z = MathUtils.Lerp(p.Z, targetZ, MathUtils.Saturate(12f * dt));
        p.Y = MathUtils.Lerp(p.Y, y + 0.42f, MathUtils.Saturate(10f * dt));
        m_componentBody.Position = p;
        m_componentBody.Velocity = axis * m_speed;

        float yaw = eastWest ? MathUtils.PI / 2f : 0f;
        if (m_speed < 0f) yaw += MathUtils.PI;
        m_componentBody.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);

        MoveOrder = 0f;
        TurnOrder = 0f;
    }

    void IUpdateable.Update(float dt) => Update(dt);

    private bool TryGetRail(out int x, out int y, out int z, out int value)
    {
        x = Terrain.ToCell(m_componentBody.Position.X);
        z = Terrain.ToCell(m_componentBody.Position.Z);
        int baseY = Terrain.ToCell(m_componentBody.Position.Y - 0.1f);
        for (int dy = 0; dy >= -2; dy--)
        {
            y = baseY + dy;
            value = m_terrain.Terrain.GetCellValue(x, y, z);
            if (Terrain.ExtractContents(value) == RailBlock.Index)
                return true;
        }
        y = baseY;
        value = 0;
        return false;
    }

    private bool HasCompatibleRail(int x, int y, int z, bool eastWest)
    {
        int value = m_terrain.Terrain.GetCellValue(x, y, z);
        return Terrain.ExtractContents(value) == RailBlock.Index
            && (RailBlock.GetDirection(value) == 1) == eastWest;
    }

    private bool NearRailEnd(bool eastWest, int x, int z, int step)
    {
        float coordinate = eastWest ? m_componentBody.Position.X - x : m_componentBody.Position.Z - z;
        return step > 0 ? coordinate > 0.82f : coordinate < 0.18f;
    }
}
