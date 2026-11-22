using System.Globalization;
using STS2RitsuLib;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Utils.Persistence;

namespace LongerMapSpire;

public static class ModSettings
{
    public static MapSettings Current => RitsuLibFramework.GetDataStore(Entry.ModId).Get<MapSettings>("settings");

    public static void Register()
    {
        using (RitsuLibFramework.BeginModDataRegistration(Entry.ModId))
        {
            RitsuLibFramework.GetDataStore(Entry.ModId).Register("settings", "settings.json", SaveScope.Global,
                defaultFactory: () => new MapSettings(), autoCreateIfMissing: true);
            RunData.Slot = RitsuLibFramework.GetRunSavedDataStore(Entry.ModId).Register(
                "run", () => new MapRunData());
        }
        RitsuLibFramework.RegisterModSettings(Entry.ModId, page => page
            .WithTitle(Text("更长的高塔"))
            .WithModDisplayName(Text("更长的高塔"))
            .AddSection("map", section => section.WithTitle(Text("地图与幕数"))
                .AddParagraph("scope", Text("适用于单人普通模式和恐惧模式。设置在新开局时生效，续玩沿用本局设置。"))
                .AddIntSlider("extra_rows", Text("每幕额外行数"), Bind(s => s.ExtraRows, (s, v) => s.ExtraRows = v), 0, 100)
                .AddIntSlider("extra_acts", Text("第三幕后追加幕数"), Bind(s => s.ExtraActs, (s, v) => s.ExtraActs = v), 0, 13))
            .AddSection("weights", ConfigureWeights)
            .AddSection("bosses", section => section.WithTitle(Text("骷髅首领"))
                .AddChoice("boss_pool", Text("首领候选范围"), Bind(s => s.BossPool, (s, v) => s.BossPool = v),
                    new[]
                    {
                        new ModSettingsChoiceOption<BossPool>(BossPool.CurrentAct, Text("本幕所有首领")),
                        new ModSettingsChoiceOption<BossPool>(BossPool.OtherBossesInAct, Text("本幕关底首领之外的首领")),
                        new ModSettingsChoiceOption<BossPool>(BossPool.AllActs, Text("全游戏所有首领"))
                    }, description: Text("骷髅房胜利后获得一套精英奖励，并继续本幕。排除关底首领时，双首领均被排除。")))
            .AddSection("difficulty", section => section.WithTitle(Text("追加幕难度"))
                .AddParagraph("scaling", Text("前三幕保持原版。从第四幕开始，每幕在上一幕倍率上继续相乘。"))
                .AddIntSlider("health_percent", Text("每幕生命值提升"), Bind(s => s.HealthPercent, (s, v) => s.HealthPercent = v),
                    0, 300, valueFormatter: v => $"{v}%")
                .AddIntSlider("damage_percent", Text("每幕攻击伤害提升"), Bind(s => s.DamagePercent, (s, v) => s.DamagePercent = v),
                    0, 300, valueFormatter: v => $"{v}%")));
    }

    private static void ConfigureWeights(ModSettingsSectionBuilder section)
    {
        section.WithTitle(Text("额外行房间权重"))
            .AddParagraph("rules", Text("填写整数，按权重占比分配。-1 采用本幕原版地图中该房间的数量作为权重，0 不生成。全部为 0 时恢复原版权重。骷髅房的 -1 和 0 均不生成。"));
        AddWeight(section, "unknown", "未知", s => s.UnknownWeight, (s, v) => s.UnknownWeight = v);
        AddWeight(section, "shop", "商店", s => s.ShopWeight, (s, v) => s.ShopWeight = v);
        AddWeight(section, "treasure", "宝箱", s => s.TreasureWeight, (s, v) => s.TreasureWeight = v);
        AddWeight(section, "elite", "精英", s => s.EliteWeight, (s, v) => s.EliteWeight = v);
        AddWeight(section, "rest", "火堆", s => s.RestWeight, (s, v) => s.RestWeight = v);
        AddWeight(section, "monster", "普通敌人", s => s.MonsterWeight, (s, v) => s.MonsterWeight = v);
        AddWeight(section, "skull", "骷髅首领", s => s.SkullWeight, (s, v) => s.SkullWeight = v);
    }

    private static void AddWeight(ModSettingsSectionBuilder section, string id, string label,
        Func<MapSettings, int> getter, Action<MapSettings, int> setter)
    {
        var binding = new ProjectedModSettingsValueBinding<int, string>(Bind(getter, setter), id,
            value => value.ToString(CultureInfo.InvariantCulture),
            (previous, input) => ValidWeight(input, out var value) ? value : previous);
        section.AddString(id, Text(label), binding, Text("-1"), 11,
            Text("-1 或非负整数"), input => ValidWeight(input, out _));
    }

    private static bool ValidWeight(string input, out int value) =>
        int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value >= -1;

    private static ModSettingsValueBinding<MapSettings, T> Bind<T>(Func<MapSettings, T> getter, Action<MapSettings, T> setter) =>
        new(Entry.ModId, "settings", SaveScope.Global, getter, setter);

    private static ModSettingsText Text(string text) => ModSettingsText.Literal(text);
}
