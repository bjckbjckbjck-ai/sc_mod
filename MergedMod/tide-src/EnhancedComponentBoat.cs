using Engine;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game;

/// <summary>Long-range boat: twice the vanilla thrust and gentler sinking wear.</summary>
public sealed class EnhancedComponentBoat : Component, IUpdateable
{
    private SubsystemTime m_time;
    private SubsystemAudio m_audio;
    private ComponentMount m_mount;
    private ComponentBody m_body;
    private ComponentDamage m_damage;
    private float m_turnSpeed;

    public float MoveOrder { get; set; }
    public float TurnOrder { get; set; }
    public float Health { get; set; }
    public UpdateOrder UpdateOrder => UpdateOrder.Default;

    public void Injure(float amount, ComponentCreature attacker, bool ignoreInvulnerability)
    {
        if (amount > 0f) Health = MathUtils.Max(Health - amount, 0f);
    }

    public void Update(float dt)
    {
        if (m_damage.Hitpoints < 0.33f)
        {
            m_body.Density = 1.15f;
            if (m_damage.Hitpoints - m_damage.HitpointsChange >= 0.33f && m_body.ImmersionFactor > 0f)
                m_audio.PlaySound("Audio/Sinking", 1f, 0f, m_body.Position, 4f, false);
        }
        else if (m_damage.Hitpoints < 0.66f)
        {
            m_body.Density = 0.7f;
            if (m_damage.Hitpoints - m_damage.HitpointsChange >= 0.66f && m_body.ImmersionFactor > 0f)
                m_audio.PlaySound("Audio/Sinking", 1f, 0f, m_body.Position, 4f, false);
        }

        bool submerged = m_body.ImmersionFactor > 0.95f;
        bool afloat = !submerged && m_body.ImmersionFactor > 0.01f
            && !m_body.StandingOnValue.HasValue && m_body.StandingOnBody == null;
        m_turnSpeed += 2.5f * m_time.GameTimeDelta * (1f * TurnOrder - m_turnSpeed);
        Quaternion rotation = m_body.Rotation;
        float yaw = MathUtils.Atan2(2f * rotation.Y * rotation.W - 2f * rotation.X * rotation.Z,
            1f - 2f * rotation.Y * rotation.Y - 2f * rotation.Z * rotation.Z);
        if (afloat) yaw -= m_turnSpeed * dt;
        m_body.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
        if (afloat && MoveOrder != 0f)
            m_body.Velocity += dt * 6f * MoveOrder * m_body.Matrix.Forward;

        if (submerged)
        {
            m_damage.Damage(0.0015f * dt);
            if (m_mount.Rider != null) m_mount.Rider.StartDismounting();
        }
        MoveOrder = 0f;
        TurnOrder = 0f;
    }

    public override void Load(ValuesDictionary values, IdToEntityMap idMap)
    {
        m_time = Project.FindSubsystem<SubsystemTime>(true);
        m_audio = Project.FindSubsystem<SubsystemAudio>(true);
        m_mount = Entity.FindComponent<ComponentMount>(true);
        m_body = Entity.FindComponent<ComponentBody>(true);
        m_damage = Entity.FindComponent<ComponentDamage>(true);
    }
}
