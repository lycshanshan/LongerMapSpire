using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace LongerMapSpire;

public sealed class MapRunModel : RunModel
{
    public override void AfterRunCreated()
    {
        if (!RunData.Supports(RunState))
            return;
        var settings = ModSettings.Current.Snapshot();
        RunData.Slot.Set(RunState, new MapRunData { Settings = settings });
        ActExpansion.Append(RunState, settings.ExtraActs);
    }

    public override ActMap ModifyGeneratedMap(IRunState runState, ActMap map, int actIndex)
    {
        var data = RunData.Get(runState);
        return data?.Settings is { ExtraRows: > 0 } settings && runState is RunState run
            ? MapExpansion.Extend(run, map, settings) : map;
    }

    public override decimal ModifyDamageMultiplicativeLate(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        var data = RunData.Get(RunState);
        if (data?.Settings == null || dealer?.Side != CombatSide.Enemy || !props.HasFlag(ValueProp.Move))
            return 1;
        var multiplier = RunData.Multiplier(data.Settings.DamagePercent, RunState.CurrentActIndex);
        return amount > 0 ? Math.Min(multiplier, 999999999m / amount) : multiplier;
    }

    public override bool TryReplaceDefaultRoomRewards(Player player, List<Reward> rewards, AbstractRoom room)
    {
        if (room is not CombatRoom combat || !RunData.IsSkullRoom(combat))
            return false;
        var elite = RunState.Act.AllEliteEncounters.First();
        rewards.Add(new GoldReward(elite.MinGoldReward, elite.MaxGoldReward, player));
        if (player.PlayerOdds.PotionReward.Roll(player, RoomType.Elite))
            rewards.Add(new PotionReward(player));
        rewards.Add(new CardReward(CardCreationOptions.ForRoom(player, RoomType.Elite)
            .WithFlags(CardCreationFlags.IsFromCombat), 3, player));
        rewards.Add(new RelicReward(player));
        return true;
    }
}
