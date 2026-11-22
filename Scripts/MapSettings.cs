namespace LongerMapSpire;

public enum BossPool
{
    CurrentAct,
    OtherBossesInAct,
    AllActs
}

public sealed class MapSettings
{
    public int ExtraRows { get; set; }
    public int ExtraActs { get; set; }
    public int HealthPercent { get; set; } = 50;
    public int DamagePercent { get; set; } = 25;
    public BossPool BossPool { get; set; }
    public int UnknownWeight { get; set; } = -1;
    public int ShopWeight { get; set; } = -1;
    public int TreasureWeight { get; set; } = -1;
    public int EliteWeight { get; set; } = -1;
    public int RestWeight { get; set; } = -1;
    public int MonsterWeight { get; set; } = -1;
    public int SkullWeight { get; set; } = -1;

    public MapSettings Snapshot()
    {
        var copy = (MapSettings)MemberwiseClone();
        copy.ExtraRows = Math.Clamp(ExtraRows, 0, 100);
        copy.ExtraActs = Math.Clamp(ExtraActs, 0, 13);
        copy.HealthPercent = Math.Clamp(HealthPercent, 0, 300);
        copy.DamagePercent = Math.Clamp(DamagePercent, 0, 300);
        copy.BossPool = Enum.IsDefined(BossPool) ? BossPool : BossPool.CurrentAct;
        copy.UnknownWeight = Math.Max(-1, UnknownWeight);
        copy.ShopWeight = Math.Max(-1, ShopWeight);
        copy.TreasureWeight = Math.Max(-1, TreasureWeight);
        copy.EliteWeight = Math.Max(-1, EliteWeight);
        copy.RestWeight = Math.Max(-1, RestWeight);
        copy.MonsterWeight = Math.Max(-1, MonsterWeight);
        copy.SkullWeight = Math.Max(-1, SkullWeight);
        return copy;
    }
}
