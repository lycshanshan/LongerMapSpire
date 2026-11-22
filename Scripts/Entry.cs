using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using STS2RitsuLib;
using STS2RitsuLib.Patching.Core;

namespace LongerMapSpire;

[ModInitializer(nameof(Initialize))]
public static class Entry
{
    public const string ModId = "LongerMapSpire";
    public static bool Enabled { get; private set; } = true;

    public static void Initialize()
    {
        ModSettings.Register();
        RitsuLibFramework.CreateContentPack(ModId).Singleton<MapRunModel>().Apply();
        var patcher = RitsuLibFramework.CreatePatcher(ModId, "map_and_combat");
        patcher.RegisterPatch<SkullRoomPatch>();
        patcher.RegisterPatch<SkullRoomTypePatch>();
        patcher.RegisterPatch<SkullDominionPatch>();
        patcher.RegisterPatch<TreasureActPatch>();
        patcher.RegisterPatch<EnemyHealthPatch>();
        patcher.RegisterPatch<MapLayoutPatch>();
        patcher.RegisterPatch<MapBackgroundPatch>();
        patcher.RegisterPatch<MapPaperTexturePatch>();
        patcher.RegisterPatch<MapBackgroundPositionPatch>();
        patcher.RegisterPatch<MapDrawingViewportPatch>();
        patcher.RegisterPatch<SkullIconPatch>();
        patcher.RegisterPatch<RestSiteAnimationPatch>();
        RitsuLibFramework.ApplyRequiredPatcher(patcher, () => Enabled = false);
        Log.Info("LongerMapSpire 已加载。");
    }
}
