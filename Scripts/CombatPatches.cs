using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Dread;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Patching.Models;

namespace LongerMapSpire;

public sealed class SkullRoomPatch : IPatchMethod
{
    public static string PatchId => "skull_room";
    public static string Description => "骷髅房首领遭遇";
    public static bool IsCritical => true;
    public static ModPatchTarget[] GetTargets() => [new(typeof(RunManager), "CreateRoom")];

    public static bool Prefix(RunManager __instance, RoomType roomType, ref AbstractRoom __result)
    {
        if (roomType != RoomType.Elite || RunData.SkullBoss(RunData.CurrentRun) is not { } id)
            return true;
        __result = new CombatRoom(ModelDb.GetById<EncounterModel>(id).ToMutable(), RunData.CurrentRun);
        return false;
    }
}

public sealed class SkullRoomTypePatch : IPatchMethod
{
    public static string PatchId => "skull_room_type";
    public static string Description => "骷髅房精英奖励与地图推进";
    public static bool IsCritical => true;
    public static ModPatchTarget[] GetTargets() => [PatchTarget.Getter<CombatRoom>(nameof(CombatRoom.RoomType))];

    public static void Postfix(CombatRoom __instance, ref RoomType __result)
    {
        if (RunData.IsSkullRoom(__instance))
            __result = RoomType.Elite;
    }
}

public sealed class SkullDominionPatch : IPatchMethod
{
    public static string PatchId => "skull_dominion";
    public static string Description => "骷髅房保留本幕恐惧强化";
    public static bool IsCritical => true;
    public static ModPatchTarget[] GetTargets() => [new(typeof(DreadRunModel), nameof(DreadRunModel.BeforeRoomEntered))];

    public static bool Prefix(AbstractRoom room, ref Task __result)
    {
        if (room is not CombatRoom combat || !RunData.IsSkullRoom(combat))
            return true;
        __result = Task.CompletedTask;
        return false;
    }
}

public sealed class TreasureActPatch : IPatchMethod
{
    public static string PatchId => "treasure_act_index";
    public static string Description => "追加幕宝箱房";
    public static bool IsCritical => true;
    public static ModPatchTarget[] GetTargets() => [PatchTarget.Constructor<TreasureRoom>(typeof(int))];

    public static void Prefix(ref int actIndex)
    {
        if (actIndex > 2 && RunData.Get(RunData.CurrentRun) != null)
            actIndex %= 3;
    }
}

public sealed class EnemyHealthPatch : IPatchMethod
{
    public static string PatchId => "enemy_health";
    public static string Description => "追加幕敌人生命值";
    public static bool IsCritical => true;
    public static ModPatchTarget[] GetTargets() =>
        [new(typeof(CombatState), nameof(CombatState.CreateCreature), [typeof(MonsterModel), typeof(CombatSide), typeof(string)])];

    public static void Postfix(CombatState __instance, Creature __result)
    {
        var data = RunData.Get(__instance.RunState);
        if (data?.Settings == null || __result.Side != CombatSide.Enemy)
            return;
        var multiplier = RunData.Multiplier(data.Settings.HealthPercent, __instance.RunState.CurrentActIndex);
        if (multiplier == 1)
            return;
        var health = Math.Min(999999999m, Math.Ceiling(__result.MaxHp * multiplier));
        var currentHealth = Math.Min(health, Math.Ceiling(__result.CurrentHp * multiplier));
        __result.SetMaxHpInternal(health);
        __result.SetCurrentHpInternal(currentHealth);
    }
}
