using Engine;
using Game.NetWork;
using Game.NetWork.Packages;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game;

/// <summary>
/// Uses the native SeaLevelOffset setting. A completed sleep changes the
/// offset and saves the project. Players reload the world manually so the
/// multiplayer connection lifecycle remains entirely under their control.
/// </summary>
public sealed class SubsystemRisingTide : Subsystem, IUpdateable
{
    private const int BaseSeaLevel = 64;
    private static bool s_playerDiedSinceLastSleep;
    private static bool s_minecartValidated;
    private static bool s_underwaterBuildingsValidated;
    private static string s_underwaterValidationMessage;

    private SubsystemGameInfo m_gameInfo;
    private SubsystemGameWidgets m_widgets;
    private SubsystemPlayers m_players;
    private SubsystemTerrain m_terrain;
    private SubsystemWaterBlockBehavior m_waterBehavior;
    private int m_tideOffset;
    private bool m_deathPending;
    private bool m_sleepWasObserved;
    private bool m_reloadInProgress;
    private bool m_flowRecoveryPending;
    private bool m_validationMessageShown;

    public UpdateOrder UpdateOrder => UpdateOrder.Default;

    public static void NotifyPlayerDeath() => s_playerDiedSinceLastSleep = true;

    public override void Load(ValuesDictionary values)
    {
        m_gameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
        m_widgets = Project.FindSubsystem<SubsystemGameWidgets>(true);
        m_players = Project.FindSubsystem<SubsystemPlayers>(true);
        m_terrain = Project.FindSubsystem<SubsystemTerrain>(true);
        m_waterBehavior = Project.FindSubsystem<SubsystemWaterBlockBehavior>(true);
        m_tideOffset = values.GetValue("TideOffset", m_gameInfo.WorldSettings.SeaLevelOffset);
        m_deathPending = values.GetValue("DeathPending", false);
        m_flowRecoveryPending = values.GetValue("FlowRecoveryPending", false);
        m_gameInfo.WorldSettings.SeaLevelOffset = m_tideOffset;
        FixWoodToPlanksRecipe();
        ValidateMinecartFeature();
        ValidateUnderwaterBuildings();
    }

    public override void Save(ValuesDictionary values)
    {
        values.SetValue("TideOffset", m_tideOffset);
        values.SetValue("DeathPending", m_deathPending || s_playerDiedSinceLastSleep);
        values.SetValue("FlowRecoveryPending", m_flowRecoveryPending);
    }

    public void Update(float dt)
    {
        if (CommonLib.WorkType == WorkType.Client)
            return;

        if (!m_validationMessageShown && m_players.ComponentPlayers.Count > 0 &&
            !string.IsNullOrEmpty(s_underwaterValidationMessage))
        {
            m_validationMessageShown = true;
            m_widgets.AddMessage(s_underwaterValidationMessage);
        }

        if (m_reloadInProgress)
            return;

        if (s_playerDiedSinceLastSleep)
        {
            m_deathPending = true;
            s_playerDiedSinceLastSleep = false;
        }

        if (m_flowRecoveryPending && m_players.ComponentPlayers.Count > 0)
        {
            RecoverNearbyWaterFlow();
            m_flowRecoveryPending = false;
        }

        bool sleeping = AnyPlayerSleeping();
        if (sleeping)
        {
            m_sleepWasObserved = true;
            return;
        }

        if (!m_sleepWasObserved)
            return;

        m_sleepWasObserved = false;
        SettleTideAndRequestManualReload();
    }

    private bool AnyPlayerSleeping()
    {
        foreach (ComponentPlayer player in m_players.ComponentPlayers)
        {
            if (player.ComponentSleep != null && player.ComponentSleep.IsSleeping)
                return true;
        }
        return false;
    }

    private void SettleTideAndRequestManualReload()
    {
        bool receded = m_deathPending;
        m_tideOffset += receded ? -1 : 1;
        m_deathPending = false;
        m_gameInfo.WorldSettings.SeaLevelOffset = m_tideOffset;
        m_flowRecoveryPending = true;
        m_reloadInProgress = true;

        GameManager.SaveProject(true, true);

        string action = receded ? "退潮" : "涨潮";
        string message = $"[涨水危机] {action}一格，海平面已保存为 {BaseSeaLevel + m_tideOffset} 格。主机请手动返回世界列表并重新进入，客机随后手动重连。";
        m_widgets.AddMessage(message);

        if (CommonLib.WorkType == WorkType.Server)
        {
            var recipients = new System.Collections.Generic.List<byte>();
            foreach (Client peer in CommonLib.Net.Peers)
                recipients.Add(peer.ID);

            if (recipients.Count > 0)
                CommonLib.Net.QueuePackage(new MessagePackage(null, message, 0, recipients));
        }
    }

    private static void FixWoodToPlanksRecipe()
    {
        foreach (CraftingRecipe recipe in CraftingRecipesManager.m_recipes)
        {
            if (Terrain.ExtractContents(recipe.ResultValue) != PlanksBlock.Index)
                continue;

            int ingredientCount = 0;
            bool hasWood = false;
            foreach (string ingredient in recipe.Ingredients)
            {
                if (string.IsNullOrEmpty(ingredient)) continue;
                ingredientCount++;
                if (ingredient == "wood" || ingredient.StartsWith("wood:"))
                    hasWood = true;
            }

            if (hasWood && ingredientCount == 1)
                recipe.ResultCount = 8;
        }
    }

    private void ValidateMinecartFeature()
    {
        if (s_minecartValidated)
            return;

        s_minecartValidated = true;
        try
        {
            if (BlocksManager.Blocks[RailBlock.Index] is not RailBlock)
                throw new System.InvalidOperationException("铁轨方块未注册。");
            if (BlocksManager.Blocks[MinecartBlock.Index] is not MinecartBlock)
                throw new System.InvalidOperationException("矿车物品未注册。");
            if (Project.FindSubsystem<SubsystemMinecartBlockBehavior>(false) == null)
                throw new System.InvalidOperationException("矿车放置子系统未加载。");

            ValuesDictionary boat = DatabaseManager.FindEntityValuesDictionary("Boat", true);
            ValuesDictionary values = new();
            values.PopulateFromDatabaseObject(boat.DatabaseObject);
            ValuesDictionary controller = DatabaseManager.FindValuesDictionaryForComponent(values, typeof(ComponentBoat));
            controller.SetValue("Class", typeof(ComponentMinecart).FullName);
            GameEntitySystem.Entity entity = Project.CreateEntity(values);
            if (entity.FindComponent<ComponentMinecart>() == null)
                throw new System.InvalidOperationException("矿车载具组件创建失败。");
            entity.Dispose();

            bool railRecipe = false;
            bool cartRecipe = false;
            foreach (CraftingRecipe recipe in CraftingRecipesManager.m_recipes)
            {
                int contents = Terrain.ExtractContents(recipe.ResultValue);
                railRecipe |= contents == RailBlock.Index;
                cartRecipe |= contents == MinecartBlock.Index;
            }
            if (!railRecipe || !cartRecipe)
                throw new System.InvalidOperationException("铁轨或矿车配方未加载。");

            Log.Information("[矿车自检] 通过：铁轨、矿车、放置子系统、载具组件和配方均已加载。");
        }
        catch (System.Exception ex)
        {
            Log.Error("[矿车自检] 失败: " + ex);
        }
    }

    private void ValidateUnderwaterBuildings()
    {
        if (s_underwaterBuildingsValidated)
            return;

        s_underwaterBuildingsValidated = true;
        try
        {
            int[] indexes =
            {
                WatertightDoorBlock.Index,
                WatertightTrapdoorBlock.Index,
                ReinforcedGlassBlock.Index,
                SealedBulkheadBlock.Index,
                PassiveUnderwaterLampBlock.Index,
                PoweredUnderwaterLampBlock.Index
            };
            foreach (int index in indexes)
            {
                Block block = BlocksManager.Blocks[index];
                if (block == null || block.BlockIndex != index)
                    throw new System.InvalidOperationException($"水下建筑方块 {index} 未注册。");
                if (!block.IsFluidBlocker)
                    throw new System.InvalidOperationException($"{block.GetType().Name} 未设置为流体阻挡方块。");
            }

            if (Project.FindSubsystem<SubsystemWatertightDoorBlockBehavior>(false) == null ||
                Project.FindSubsystem<SubsystemWatertightTrapdoorBlockBehavior>(false) == null)
                throw new System.InvalidOperationException("水密门或水密活板门行为子系统未加载。");

            var recipes = new System.Collections.Generic.HashSet<int>();
            foreach (CraftingRecipe recipe in CraftingRecipesManager.m_recipes)
                recipes.Add(Terrain.ExtractContents(recipe.ResultValue));
            foreach (int index in indexes)
            {
                if (!recipes.Contains(index))
                    throw new System.InvalidOperationException($"水下建筑 {index} 的配方未加载。");
            }

            string[] requiredCraftingIds =
            {
                "woodendoor", "woodentrapdoor", "framedglass", "ironingot",
                "stonebrickblock", "dirt", "glass", "copperingot", "sulphurblock", "lightbulb"
            };
            foreach (string craftingId in requiredCraftingIds)
            {
                bool exists = false;
                foreach (Block block in BlocksManager.Blocks)
                    exists |= block != null && block.CraftingId == craftingId;
                if (!exists)
                    throw new System.InvalidOperationException($"配方材料标识不存在: {craftingId}");
            }

            const string success = "[水下建筑自检] 通过：6种构件、隔水属性、行为、配方和材料均已加载。";
            Log.Information(success);
            WriteMergedModLog(success);
            s_underwaterValidationMessage = success;
        }
        catch (System.Exception ex)
        {
            Log.Error("[水下建筑自检] 失败: " + ex);
            WriteMergedModLog("[水下建筑自检] 失败: " + ex);
            s_underwaterValidationMessage = "[水下建筑自检] 失败：" + ex.Message;
        }
    }

    private static void WriteMergedModLog(string message)
    {
        try
        {
            System.Type logger = System.Type.GetType("ModLogger, SCPAK", false);
            System.Reflection.MethodInfo method = logger?.GetMethod("WriteLine",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (method != null)
            {
                method.Invoke(null, new object[] { message });
                return;
            }

            string path = System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory,
                "ModLogs.txt");
            System.IO.File.AppendAllText(path,
                $"[{System.DateTime.Now:HH:mm:ss.fff}] {message}{System.Environment.NewLine}");
        }
        catch
        {
            // Diagnostics must never prevent a world from loading.
        }
    }

    private void RecoverNearbyWaterFlow()
    {
        const int radius = 48;
        int seaY = BaseSeaLevel + m_tideOffset;
        int awakened = 0;

        foreach (ComponentPlayer player in m_players.ComponentPlayers)
        {
            int centerX = Terrain.ToCell(player.ComponentBody.Position.X);
            int centerZ = Terrain.ToCell(player.ComponentBody.Position.Z);
            for (int x = centerX - radius; x <= centerX + radius; x++)
            for (int z = centerZ - radius; z <= centerZ + radius; z++)
            {
                int value = m_terrain.Terrain.GetCellValueFast(x, seaY, z);
                if (Terrain.ExtractContents(value) != WaterBlock.Index)
                    continue;

                if (!HasOpenNeighbor(x, seaY, z))
                    continue;

                m_waterBehavior.OnNeighborBlockChanged(x, seaY, z, x, seaY + 1, z);
                awakened++;
            }
        }

        m_widgets.AddMessage($"[涨水危机] 已恢复附近海岸水流，共唤醒 {awakened} 个水源边缘。水会按原版规则填充连通凹陷。");
    }

    private bool HasOpenNeighbor(int x, int y, int z)
    {
        return Terrain.ExtractContents(m_terrain.Terrain.GetCellValueFast(x + 1, y, z)) == 0
            || Terrain.ExtractContents(m_terrain.Terrain.GetCellValueFast(x - 1, y, z)) == 0
            || Terrain.ExtractContents(m_terrain.Terrain.GetCellValueFast(x, y, z + 1)) == 0
            || Terrain.ExtractContents(m_terrain.Terrain.GetCellValueFast(x, y, z - 1)) == 0
            || Terrain.ExtractContents(m_terrain.Terrain.GetCellValueFast(x, y - 1, z)) == 0;
    }
}
