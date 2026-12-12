using Godot;
using LongerMapSpire;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.TestSupport;
using System.Runtime.CompilerServices;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Debug;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Managers;
using MegaCrit.Sts2.Core.Saves.Migrations;
using MegaCrit.Sts2.Core.Saves.Test;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using STS2RitsuLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Dread;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;

public static class IntegrationChecks
{
    private static int _assertions;
    private static int _maps;
    private static string _releaseInfoPath = null!;
    private static readonly MockGodotFileIo MemorySaves = new("user://LongerMapSpireChecks-memory");

    public static async Task Run(string gameDir, Assembly loader)
    {
        Initialize(gameDir, loader);
        CheckMapGeneration();
        await CheckSkullCombat(GameMode.Standard);
        await CheckSkullCombat(GameMode.Dread);
        await CheckActProgression(GameMode.Standard);
        await CheckActProgression(GameMode.Dread);
        CheckScalingLimits();
        CheckScope();
        GD.Print($"复杂功能检查完成：{_maps} 张地图，{_assertions} 项断言。");
    }

    private static void UseGameReleaseInfo(ref string[] __result) => __result = [_releaseInfoPath];

    private static void Initialize(string gameDir, Assembly loader)
    {
        // 隔离运行的 Godot 与游戏分处两个目录，版本信息取自本次挂载的游戏。
        _releaseInfoPath = System.IO.Path.Combine(gameDir, "release_info.json");
        new Harmony("LongerMapSpire.Checks").Patch(
            AccessTools.Method(typeof(ReleaseInfoManager), "GetPossibleReleaseInfoPaths"),
            postfix: new HarmonyMethod(typeof(IntegrationChecks), nameof(UseGameReleaseInfo)));
        Require(ReleaseInfoManager.Instance.SemVer != null, "读取游戏版本信息");
        TestMode.IsOn = true;
        SaveManager.MockInstanceForTesting(new SaveManager(MemorySaves, forceSynchronous: true));
        AccessTools.PropertySetter(typeof(ModManager), nameof(ModManager.State)).Invoke(null, [ModManagerState.Initialized]);
        RegisterAssembly(loader, System.IO.Path.Combine(System.IO.Path.GetDirectoryName(loader.Location)!, "mod_manifest.json"));
        RegisterAssembly(typeof(MapRunModel).Assembly, ProjectSettings.GlobalizePath("res://../../LongerMapSpire.json"));
        SaveManager.Instance.InitProfileId(1);
        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.InitPrefsDataForTest();
        loader.GetType("STS2RitsuLib.Loader.Bootstrap", true)!.GetMethod("Initialize")!.Invoke(null, null);
        InitializeMod();
        LocManager.Initialize();
        MegaCrit.Sts2.Core.Modding.AssemblyInfo.Init();
        ModelDb.Init();
        ModelIdSerializationCache.Init();
        ModelDb.InitIds();
        SaveManager.Instance.InitProgressData();
        GD.Print($"初始化完成，模组启用：{Entry.Enabled}");
    }

    private static void RegisterAssembly(Assembly assembly, string manifestPath)
    {
        using var stream = System.IO.File.OpenRead(manifestPath);
        var manifest = ModManifest.ReadFromStream(stream, out var errors);
        if (manifest == null || errors?.Count > 0)
            throw new InvalidDataException($"模组清单读取失败：{manifestPath}");
        var mods = (List<Mod>)AccessTools.Field(typeof(ModManager), "_mods").GetValue(null)!;
        mods.Add(new Mod
        {
            path = System.IO.Path.GetDirectoryName(assembly.Location)!,
            manifest = manifest,
            version = SemanticVersion.FromString(manifest.version!),
            state = ModLoadState.Loaded,
            assemblies = [assembly]
        });
    }

    private static RunState NewRun(MapSettings settings, GameMode mode, int seed = 0, int players = 1)
    {
        RunManager.Instance.CleanUp(false);
        foreach (var property in typeof(MapSettings).GetProperties())
            property.SetValue(LongerMapSpire.ModSettings.Current, property.GetValue(settings));
        var party = Enumerable.Range(1, players).Select(id => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)id)).ToArray();
        var run = RunState.CreateForTest(players: party, gameMode: mode,
            ascensionLevel: mode == GameMode.Blitz ? 0 : 10, seed: $"A{seed:D7}");
        RunManager.Instance.SetUpTest(run, new NetSingleplayerGameService());
        RunManager.Instance.GenerateRooms();
        return run;
    }

    private static void CheckMapGeneration()
    {
        foreach (var mode in new[] { GameMode.Standard, GameMode.Dread })
        foreach (var extraRows in new[] { 0, 1, 100 })
        {
            var run = NewRun(new MapSettings { ExtraRows = extraRows, ExtraActs = 13 }, mode, extraRows);
            Require(run.Acts.Count == 16, "总幕数");
            for (int act = 0; act < 16; act++)
            {
                run.CurrentActIndex = act;
                Require(run.Act.Index == act % 3, "区域候选阶段");
                var original = run.Act.CreateMap(run, false);
                var map = Hook.ModifyGeneratedMap(run, original, act);
                Require(map.GetRowCount() == original.GetRowCount() + extraRows, "额外行数");
                Require((map.SecondBossMapPoint != null) == (act == 15), "进阶十仅最后一幕生成双首领");
                Require(Shape(map) == Shape(new SavedActMap(SerializableActMap.FromActMap(map))), "地图拓扑恢复");
                CheckTopology(map);
                CheckPointLayout(run, map, extraRows);
                if (extraRows > 0)
                {
                    var repeated = Hook.ModifyGeneratedMap(run, run.Act.CreateMap(run, false), act);
                    Require(Shape(map) == Shape(repeated), "相同种子地图一致");
                }
            }
        }
        CheckWeightCases();
        GD.Print($"地图与权重检查完成：{_maps} 张地图。");
    }

    private static void CheckPointLayout(RunState run, ActMap map, int extraRows)
    {
        // 用固定节点尺寸调用游戏的实际排布方法，保留原生的随机偏移。
        var layoutMethod = AccessTools.Method(typeof(NMapScreen), "LayOutPoints");
        var sizeType = layoutMethod.GetParameters()[3].ParameterType.GenericTypeArguments[1];
        var sizes = (System.Collections.IDictionary)Activator.CreateInstance(
            typeof(Dictionary<,>).MakeGenericType(typeof(MapCoord), sizeType))!;
        const float height = 64;
        var size = Activator.CreateInstance(sizeType, height, Vector2.Zero)!;
        foreach (var point in map.GetAllMapPoints())
            sizes.Add(point.coord, size);
        var layout = layoutMethod.Invoke(null, [map, run.Rng.Seed, run.CurrentActIndex, sizes])!;
        var positions = (IReadOnlyDictionary<MapCoord, Vector2>)AccessTools.Property(layout.GetType(), "GridPointPositions").GetValue(layout)!;
        var lastRow = map.GetRowCount() - 1;
        var top = 1280f + height - 2325f * (map.SecondBossMapPoint == null ? 1f : 0.9f) - 150f * extraRows;
        Require(map.GetPointsInRow(lastRow).All(p => Mathf.Abs(positions[p.coord].Y - top) <= 25.01f), "关底前地图行高度");
        Require(map.GetAllMapPoints().All(p => p.Children.Where(c => c.coord.row <= lastRow)
            .All(c => positions[p.coord].Y - positions[c.coord].Y > height)), "相邻地图行的节点无重叠");
    }

    private static void CheckWeightCases()
    {
        var zero = new MapSettings
        {
            ExtraRows = 100, UnknownWeight = 0, ShopWeight = 0, TreasureWeight = 0,
            EliteWeight = 0, RestWeight = 0, MonsterWeight = 0, SkullWeight = 0
        };
        var run = NewRun(zero, GameMode.Standard);
        var map = Hook.ModifyGeneratedMap(run, run.Act.CreateMap(run, false), 0);
        Require(map.GetAllMapPoints().Any(p => p.PointType == MapPointType.Monster), "全零回退原版");
        CheckTopology(map);
        for (int type = 0; type < 7; type++)
        {
            var settings = zero.Snapshot();
            string[] names = ["UnknownWeight", "ShopWeight", "TreasureWeight", "EliteWeight", "RestWeight", "MonsterWeight", "SkullWeight"];
            typeof(MapSettings).GetProperty(names[type])!.SetValue(settings, int.MaxValue);
            run = NewRun(settings, GameMode.Standard, type);
            var original = run.Act.CreateMap(run, false);
            map = Hook.ModifyGeneratedMap(run, original, 0);
            var expected = new[] { MapPointType.Unknown, MapPointType.Shop, MapPointType.Treasure,
                MapPointType.Elite, MapPointType.RestSite, MapPointType.Monster, MapPointType.Elite }[type];
            var startRow = original.GetAllMapPoints().Where(p => p.PointType == MapPointType.RestSite
                && p.coord.row >= original.GetRowCount() - 2).Min(p => p.coord.row);
            Require(map.GetAllMapPoints().Where(p => p.coord.row >= startRow && p.coord.row < startRow + 100)
                .All(p => p.PointType == expected), "单一权重房间类型");
            Require((RunData.Get(run)!.Maps[0].SkullBosses.Count > 0) == (type == 6), "骷髅权重控制");
            CheckTopology(map);
        }
    }

    private static void CheckTopology(ActMap map)
    {
        _maps++;
        var points = map.GetAllMapPoints().Concat([map.StartingMapPoint, map.BossMapPoint])
            .Concat(map.SecondBossMapPoint is { } second ? [second] : []).ToArray();
        var reachable = new HashSet<MapPoint>();
        var queue = new Queue<MapPoint>([map.StartingMapPoint]);
        while (queue.TryDequeue(out var point))
        {
            if (!reachable.Add(point))
                continue;
            foreach (var child in point.Children)
            {
                Require(child.coord.row == point.coord.row + 1, "相邻行连接");
                Require(child.parents.Contains(point), "父子连接一致");
                queue.Enqueue(child);
            }
        }
        Require(points.All(reachable.Contains), "全部节点可达");
        Require(points.All(p => p.Children.Count > 0 || p == (map.SecondBossMapPoint ?? map.BossMapPoint)), "全部路径通往关底");
    }

    private static async Task CheckSkullCombat(GameMode mode)
    {
        var settings = new MapSettings
        {
            ExtraRows = 100, ExtraActs = 13, UnknownWeight = 0, ShopWeight = 0, TreasureWeight = 0,
            EliteWeight = 0, RestWeight = 0, MonsterWeight = 0, SkullWeight = 1
        };
        var run = NewRun(settings, mode);
        foreach (int act in new[] { 3, 4, 15 })
        {
            run.CurrentActIndex = act;
            run.Map = Hook.ModifyGeneratedMap(run, run.Act.CreateMap(run, false), act);
            CheckTopology(run.Map);
            foreach (var pool in Enum.GetValues<BossPool>())
            {
                var candidates = MapExpansion.BossCandidates(run, pool);
                Require(candidates.Length > 0, "首领候选池非空");
                if (pool == BossPool.OtherBossesInAct)
                    Require(candidates.All(b => b.Id != run.Act.BossEncounter.Id && b.Id != run.Act.SecondBossEncounter?.Id), "双首领排除");
                if (pool == BossPool.CurrentAct)
                    Require(candidates.All(b => run.Act.AllBossEncounters.Any(original => original.Id == b.Id)), "本幕首领范围");
            }
            await CheckSkullRoom(run, mode);
        }
        await CheckSaveRoundTrip(run);
        GD.Print($"{mode} 骷髅房、倍率和存档检查完成。");
    }

    private static async Task CheckSkullRoom(RunState run, GameMode mode)
    {
        var metadata = RunData.Get(run)!.Maps[run.CurrentActIndex];
        var entry = metadata.SkullBosses.First();
        var coordinates = entry.Key.Split(',').Select(int.Parse).ToArray();
        var coord = new MapCoord(coordinates[0], coordinates[1]);
        metadata.SkullBosses[entry.Key] = run.Act.BossEncounter.Id;
        if (mode == GameMode.Dread)
            await Hook.BeforeActEntered(run);
        run.AddVisitedMapCoord(coord);
        var dominion = run.Dominion;
        var room = (CombatRoom)AccessTools.Method(typeof(RunManager), "CreateRoom")
            .Invoke(RunManager.Instance, [RoomType.Elite, MapPointType.Elite, null])!;
        Require(room.Encounter.Id == run.Act.BossEncounter.Id && room.RoomType == RoomType.Elite, "首领遭遇与精英房分类");
        if (mode == GameMode.Dread)
        {
            await run.RunModels.OfType<DreadRunModel>().Single().BeforeRoomEntered(room);
            Require(dominion != null && ReferenceEquals(run.Dominion, dominion), "同名关底首领不移除本幕强化");
            Require(ReferenceEquals(room.CombatState.Dominion, dominion), "骷髅战斗继承本幕强化");
        }
        room.CombatState.AddPlayer(run.Players[0]);
        room.Encounter.GenerateMonstersWithSlots(run);
        foreach (var (monster, slot) in room.Encounter.MonstersWithSlots)
            CheckCreature(room.CombatState, monster, slot);
        CheckCreature(room.CombatState, run.Act.AllRegularEncounters.First().AllPossibleMonsters.First().ToMutable(), null);
        CheckRewards(run, room);
        var treasure = new TreasureRoom(run.CurrentActIndex);
        Require(treasure.RoomType == RoomType.Treasure, "追加幕宝箱房");
        Require(MapVisuals.ExpandHeight(1800) >= 16800, "滚动范围扩展");
        Require(MapVisuals.VisualActIndex(run.CurrentActIndex) == run.CurrentActIndex % 3, "火堆动画阶段");
        if (mode == GameMode.Dread)
        {
            run.AddVisitedMapCoord(run.Map.BossMapPoint.coord);
            var bossRoom = new CombatRoom(run.Act.BossEncounter.ToMutable(), run);
            await Hook.BeforeRoomEntered(run, bossRoom);
            Require(run.Dominion == null && bossRoom.CombatState.Dominion == null, "实际关底首领解除本幕强化");
        }
    }

    private static void CheckCreature(CombatState combat, MonsterModel monster, string? slot)
    {
        var creature = combat.CreateCreature(monster, CombatSide.Enemy, slot);
        var run = (RunState)combat.RunState;
        var settings = RunData.Get(run)!.Settings!;
        var expected = Math.Min(999999999m, Math.Ceiling(creature.MonsterMaxHpBeforeModification!.Value
            * RunData.Multiplier(settings.HealthPercent, run.CurrentActIndex)));
        Require(creature.MaxHp == expected && creature.CurrentHp == expected, "初始与召唤敌人生命加成");
        var damage = Hook.ModifyDamage(run, combat, run.Players[0].Creature, creature, 20, ValueProp.Move,
            null, null, ModifyDamageHookType.All, CardPreviewMode.None, out _);
        var multiplier = RunData.Multiplier(settings.DamagePercent, run.CurrentActIndex);
        Require(damage == Math.Min(999999999m, 20 * multiplier), "原版伤害钩子倍率");
        var unpowered = Hook.ModifyDamage(run, combat, run.Players[0].Creature, creature, 20, ValueProp.Unpowered,
            null, null, ModifyDamageHookType.All, CardPreviewMode.None, out _);
        Require(unpowered == 20, "非攻击伤害保持原版");
    }

    private static void CheckRewards(RunState run, CombatRoom room)
    {
        var rewards = new RewardsSet(run.Players[0]).WithRewardsFromRoom(room).Rewards;
        Require(rewards.OfType<RelicReward>().Count() == 1 && rewards.OfType<CardReward>().Count() == 1
            && rewards.OfType<GoldReward>().Count() == 1 && rewards.OfType<PotionReward>().Count() <= 1, "一套精英奖励");
        var gold = rewards.OfType<GoldReward>().Single();
        gold.Populate();
        var elite = run.Act.AllEliteEncounters.First();
        Require(gold.Amount >= elite.MinGoldReward && gold.Amount <= elite.MaxGoldReward, "精英金币范围");
        Require(run.Act.GetRoomsDebug().bossEncountersVisited == 0, "骷髅房保留关底遭遇顺序");
    }

    private static async Task CheckSaveRoundTrip(RunState run)
    {
        var before = RunData.Get(run)!;
        var shape = Shape(run.Map);
        var save = RunManager.Instance.ToSave(null);
        var manager = new RunSaveManager(1, MemorySaves, new MigrationManager(MemorySaves), forceSynchronous: true);
        await manager.SaveRun(save, false);
        var read = manager.LoadRunSave();
        Require(read.Success, "原版存档写入与读取");
        var restored = RunState.FromSerializable(read.SaveData!);
        var after = RunData.Get(restored)!;
        Require(after.Settings!.ExtraRows == before.Settings!.ExtraRows && after.Settings.ExtraActs == 13, "设置快照恢复");
        Require(after.Maps[15].SkullBosses.Count == before.Maps[15].SkullBosses.Count, "骷髅遭遇恢复");
        Require(restored.Acts.Count == 16 && restored.CurrentActIndex == 15, "追加幕流程恢复");
        var restoredMap = new SavedActMap(read.SaveData!.Acts[15].SavedMap!);
        Require(Shape(restoredMap) == shape, "存档地图拓扑一致");
        LongerMapSpire.ModSettings.Current.ExtraRows = 0;
        Require(after.Settings.ExtraRows == 100, "续玩设置独立于全局设置");
    }

    private static void CheckScope()
    {
        var run = NewRun(new MapSettings { ExtraRows = 100, ExtraActs = 13 }, GameMode.Standard, players: 2);
        Require(run.Acts.Count == 3 && RunData.Get(run) == null, "多人不启用地图修改");
        run = NewRun(new MapSettings { ExtraRows = 100, ExtraActs = 13 }, GameMode.Blitz);
        Require(run.Acts.Count == 3 && RunData.Get(run) == null, "极速不启用地图修改");
        RunManager.Instance.CleanUp(false);
    }

    private static async Task CheckActProgression(GameMode mode)
    {
        var run = NewRun(new MapSettings { ExtraRows = 1, ExtraActs = 13 }, mode);
        await RunManager.Instance.SetActInternal(0);
        for (int act = 1; act < 16; act++)
        {
            await RunManager.Instance.EnterNextAct();
            Require(run.CurrentActIndex == act && run.Map != null, "原版追加幕衔接");
            Require(!RunManager.Instance.HasRunEnded, "追加幕结束前保持运行");
            if (mode == GameMode.Dread)
                Require(run.Dominion != null && run.Dominion.Id == run.Act.DominionBossEncounter.GetDominion()!.Id,
                    "追加幕强化来自游戏指定的恐惧首领");
        }
        await RunManager.Instance.EnterNextAct();
        Require(run.CurrentRoom is EventRoom { CanonicalEvent: MegaCrit.Sts2.Core.Models.Events.TheArchitect }, "最后一幕衔接终局事件");
        await RunManager.Instance.WinRun();
        Require(RunManager.Instance.HasRunEnded, "16 幕通关结算");
        GD.Print($"{mode} 原版幕间衔接与通关检查完成。");
    }

    private static void CheckScalingLimits()
    {
        foreach (var percent in new[] { 0, 300 })
        {
            var run = NewRun(new MapSettings { ExtraActs = 13, HealthPercent = percent, DamagePercent = percent }, GameMode.Standard);
            run.CurrentActIndex = 15;
            var combat = new CombatRoom(run.Act.AllRegularEncounters.First().ToMutable(), run).CombatState;
            combat.AddPlayer(run.Players[0]);
            CheckCreature(combat, run.Act.AllRegularEncounters.First().AllPossibleMonsters.First().ToMutable(), null);
        }
    }

    private static string Shape(ActMap map)
    {
        var points = map.GetAllMapPoints().Concat([map.StartingMapPoint, map.BossMapPoint])
            .Concat(map.SecondBossMapPoint is { } second ? [second] : []);
        return $"{map.GetColumnCount()}x{map.GetRowCount()}:" + string.Join(';', points
            .OrderBy(p => p.coord.row).ThenBy(p => p.coord.col)
            .Select(p => $"{p.coord.col},{p.coord.row}:{p.PointType}:" + string.Join('|', p.Children
                .OrderBy(c => c.coord.row).ThenBy(c => c.coord.col).Select(c => $"{c.coord.col},{c.coord.row}"))));
    }

    private static void Require(bool condition, string message)
    {
        _assertions++;
        if (!condition)
            throw new InvalidOperationException("检查失败：" + message);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void InitializeMod()
    {
        Entry.Initialize();
        if (!Entry.Enabled || !RitsuLibFramework.IsActive)
            throw new InvalidOperationException("模组或框架初始化失败。");
    }
}
