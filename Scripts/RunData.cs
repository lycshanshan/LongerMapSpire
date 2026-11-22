using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib;
using STS2RitsuLib.RunData;
using STS2RitsuLib.Patching;

namespace LongerMapSpire;

public sealed class MapRunData
{
    public MapSettings? Settings { get; set; }
    public Dictionary<int, ExtendedMapData> Maps { get; set; } = new();
}

public sealed class ExtendedMapData
{
    public int AddedRows { get; set; }
    public Dictionary<string, ModelId> SkullBosses { get; set; } = new();
}

public static class RunData
{
    private static readonly Func<RunManager, RunState?> ReadState =
        PrivateAccess.DeclaredGetterDelegate<RunManager, Func<RunManager, RunState?>>("State");

    public static RunSavedData<MapRunData> Slot { get; set; } = null!;
    public static RunState? CurrentRun => ReadState(RunManager.Instance);

    public static bool Supports(IRunState state) => Entry.Enabled && state.Players.Count == 1
        && state.GameMode is GameMode.Standard or GameMode.Dread;

    public static MapRunData? Get(IRunState? state) => state is RunState run && Supports(run)
        && Slot.TryGet(run, out var data) && data.Settings != null ? data : null;

    public static string CoordinateKey(MapCoord coord) => $"{coord.col},{coord.row}";

    public static ModelId? SkullBoss(IRunState? state)
    {
        var data = Get(state);
        return state?.CurrentMapCoord is { } coord && data != null
            && data.Maps.TryGetValue(state.CurrentActIndex, out var map)
            && map.SkullBosses.TryGetValue(CoordinateKey(coord), out var id) ? id : null;
    }

    public static bool IsSkullRoom(MegaCrit.Sts2.Core.Rooms.CombatRoom room) =>
        SkullBoss(room.CombatState.RunState) == room.Encounter.Id;

    public static decimal Multiplier(int percent, int actIndex)
    {
        decimal result = 1;
        for (int index = 3; index <= actIndex; index++)
            result *= 1 + percent / 100m;
        return result;
    }
}
