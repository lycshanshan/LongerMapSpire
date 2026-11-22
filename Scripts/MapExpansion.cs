using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace LongerMapSpire;

public static class MapExpansion
{
    private static readonly MapPointType[] Types =
    [
        MapPointType.Unknown, MapPointType.Shop, MapPointType.Treasure,
        MapPointType.Elite, MapPointType.RestSite, MapPointType.Monster
    ];

    public static ActMap Extend(RunState run, ActMap original, MapSettings settings)
    {
        var saved = SerializableActMap.FromActMap(original);
        var insertionRow = saved.Points.Where(p => p.PointType == MapPointType.RestSite
                && p.Coord.row >= saved.GridHeight - 2)
            .Select(p => p.Coord.row).DefaultIfEmpty(saved.GridHeight - 1).Min();
        var parents = saved.Points.Where(p => p.Coord.row == insertionRow - 1)
            .OrderBy(p => p.Coord.col).ToArray();
        var bosses = BossCandidates(run, settings.BossPool);
        var weights = Weights(saved.Points, settings, bosses.Length > 0);
        var rng = new Rng(run.Rng.Seed, $"LongerMapSpire.map.{run.CurrentActIndex}");
        var metadata = new ExtendedMapData { AddedRows = settings.ExtraRows };
        var added = CreateRows(parents, insertionRow, settings.ExtraRows, weights, bosses, rng, metadata);

        foreach (var point in saved.Points.Concat([saved.StartingPoint, saved.BossPoint])
                     .Concat(saved.SecondBossPoint is { } second ? [second] : []))
            ShiftPoint(point, insertionRow, settings.ExtraRows);
        saved.Points.AddRange(added);
        saved.GridHeight += settings.ExtraRows;
        saved.StartMapPointCoords = saved.StartMapPointCoords?.Select(c => Shift(c, insertionRow, settings.ExtraRows)).ToList();
        RunData.Slot.Modify(run, data => data.Maps[run.CurrentActIndex] = metadata);
        return new SavedActMap(saved);
    }

    public static EncounterModel[] BossCandidates(RunState run, BossPool pool)
    {
        var candidates = pool == BossPool.AllActs
            ? ModelDb.ActsByIndex.SelectMany(acts => acts).SelectMany(act => act.AllBossEncounters)
            : run.Act.AllBossEncounters;
        if (pool == BossPool.OtherBossesInAct)
            candidates = candidates.Where(b => b.Id != run.Act.BossEncounter.Id && b.Id != run.Act.SecondBossEncounter?.Id);
        return candidates.Where(b => !b.IsMock).DistinctBy(b => b.Id).OrderBy(b => b.Id).ToArray();
    }

    private static long[] Weights(List<SerializableMapPoint> points, MapSettings settings, bool hasBosses)
    {
        int[] configured = [settings.UnknownWeight, settings.ShopWeight, settings.TreasureWeight,
            settings.EliteWeight, settings.RestWeight, settings.MonsterWeight];
        var native = Types.Select(type => (long)points.Count(p => p.PointType == type)).Append(0L).ToArray();
        var weights = configured.Select((value, index) => value == -1 ? native[index] : value)
            .Append(hasBosses ? Math.Max(0L, settings.SkullWeight) : 0L).ToArray();
        return weights.Sum() == 0 ? native : weights;
    }

    private static List<SerializableMapPoint> CreateRows(SerializableMapPoint[] parents, int firstRow, int count,
        long[] weights, EncounterModel[] bosses, Rng rng, ExtendedMapData metadata)
    {
        var result = new List<SerializableMapPoint>();
        for (int offset = 0; offset < count; offset++)
        {
            var row = parents.Select(parent => CreatePoint(parent.Coord.col, firstRow + offset,
                weights, bosses, rng, metadata)).ToArray();
            for (int column = 0; column < row.Length; column++)
            {
                var point = row[column];
                point.ChildCoords = offset == count - 1
                    ? parents[column].ChildCoords!.Select(c => Shift(c, firstRow, count)).ToList()
                    : [new MapCoord(point.Coord.col, point.Coord.row + 1)];
            }
            if (offset < count - 1)
                ConnectAdjacentLanes(row, rng);
            result.AddRange(row);
        }
        return result;
    }

    private static void ConnectAdjacentLanes(SerializableMapPoint[] row, Rng rng)
    {
        for (int index = 0; index < row.Length - 1; index++)
        {
            var left = row[index];
            var right = row[index + 1];
            if (right.Coord.col - left.Coord.col != 1)
                continue;
            var direction = rng.NextInt(3);
            if (direction == 0)
                left.ChildCoords!.Add(new MapCoord(right.Coord.col, right.Coord.row + 1));
            else if (direction == 1)
                right.ChildCoords!.Add(new MapCoord(left.Coord.col, left.Coord.row + 1));
        }
    }

    private static SerializableMapPoint CreatePoint(int col, int row, long[] weights,
        EncounterModel[] bosses, Rng rng, ExtendedMapData metadata)
    {
        var roll = rng.NextDouble() * weights.Sum();
        var typeIndex = 0;
        while (typeIndex < weights.Length - 1 && roll >= weights[typeIndex])
            roll -= weights[typeIndex++];
        var point = new SerializableMapPoint
        {
            Coord = new MapCoord(col, row),
            PointType = typeIndex == 6 ? MapPointType.Elite : Types[typeIndex],
            CanBeModified = true
        };
        if (typeIndex == 6)
            metadata.SkullBosses.Add(RunData.CoordinateKey(point.Coord), rng.NextItem(bosses)!.Id);
        return point;
    }

    private static void ShiftPoint(SerializableMapPoint point, int firstRow, int count)
    {
        point.ChildCoords = point.ChildCoords?.Select(child =>
            point.Coord.row < firstRow && child.row >= firstRow
                ? new MapCoord(point.Coord.col, firstRow) : Shift(child, firstRow, count)).Distinct().ToList();
        point.Coord = Shift(point.Coord, firstRow, count);
    }

    private static MapCoord Shift(MapCoord coord, int firstRow, int count) =>
        new(coord.col, coord.row >= firstRow ? coord.row + count : coord.row);
}
