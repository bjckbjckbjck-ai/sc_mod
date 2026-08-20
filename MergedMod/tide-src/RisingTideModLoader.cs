namespace Game;

public sealed class RisingTideModLoader : ModLoader
{
    public override void __ModInitialize()
    {
        ModsManager.RegisterHook("DeadBeforeDrops", this);
        ModsManager.RegisterHook("InitializeCreatureTypes", this);
        ModsManager.RegisterHook("OnXdbLoad", this);

        // Explicit global and local caps. Values are deliberately finite so
        // the increased fish population cannot grow without bound.
        SubsystemCreatureSpawn.m_totalLimit = 64;
        SubsystemCreatureSpawn.m_totalLimitConstant = 16;
        SubsystemCreatureSpawn.m_areaLimit = 8;
        SubsystemCreatureSpawn.m_areaLimitConstant = 6;
        SubsystemCreatureSpawn.m_maxPlayerAreaLimit = 96;
        SubsystemCreatureSpawn.m_maxPointLimit = 8;
        SubsystemCreatureSpawn.m_areaRadius = 32;
        SubsystemCreatureSpawn.m_areaRadiusConstant = 64;
        SubsystemCreatureSpawn.m_spawnIntervalTime = 40f;
        SubsystemCreatureSpawn.m_constantSpawnIntervalTime = 4f;
    }

    public override void InitializeCreatureTypes(
        SubsystemCreatureSpawn spawn,
        System.Collections.Generic.List<SubsystemCreatureSpawn.CreatureType> creatureTypes)
    {
        string[] plentifulFish =
        {
            "Barracudas", "Bass_Sea", "Bass_Freshwater", "Rays", "Piranhas"
        };

        foreach (SubsystemCreatureSpawn.CreatureType type in creatureTypes)
        {
            if (System.Array.IndexOf(plentifulFish, type.Name) < 0)
                continue;

            type.RandomSpawn = true;
            System.Func<SubsystemCreatureSpawn.CreatureType, Engine.Point3, float> original = type.SpawnSuitabilityFunction;
            type.SpawnSuitabilityFunction = (creatureType, point) =>
                3f * (original?.Invoke(creatureType, point) ?? 0f);
        }
    }

    public override void DeadBeforeDrops(ComponentHealth componentHealth, out bool Skip)
    {
        // Leave inventory removal, item creation and synchronization entirely
        // to the original server code. We only retain the tide death marker.
        Skip = false;
        if (componentHealth.m_componentPlayer != null
            && Game.NetWork.CommonLib.WorkType != Game.NetWork.WorkType.Client)
            SubsystemRisingTide.NotifyPlayerDeath();
    }

    public override void OnXdbLoad(System.Xml.Linq.XElement database)
    {
        foreach (System.Xml.Linq.XElement entity in database.Descendants())
        {
            if (entity.Name.LocalName != "EntityTemplate") continue;
            if ((string)entity.Attribute("Name") != "Boat") continue;


            foreach (System.Xml.Linq.XElement parameter in entity.Descendants("Parameter"))
            {
                string name = (string)parameter.Attribute("Name");
                string value = (string)parameter.Attribute("Value");
                if (name == "Class" && value == "Game.ComponentBoat")
                    parameter.SetAttributeValue("Value", "Game.EnhancedComponentBoat");
                else if (name == "Hitpoints")
                    parameter.SetAttributeValue("Value", "3");
                else if (name == "AttackResilience")
                {
                    if (float.TryParse(value, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out float resilience))
                        parameter.SetAttributeValue("Value", (resilience * 3f).ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
            }
        }
    }
}
