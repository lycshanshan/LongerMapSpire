using System.Reflection;
using System.Reflection.Emit;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Patching.Models;

namespace LongerMapSpire;

public static class MapVisuals
{
    private static Texture2D? _skull;
    private static Texture2D? _outline;
    private static readonly MethodInfo RepositionBackground = AccessTools.Method(typeof(NMapBg), "OnViewportChange");

    public static int VisualActIndex(int index) => RunData.Get(RunData.CurrentRun) != null ? index % 3 : index;

    public static float ExpandHeight(float original)
    {
        var state = RunData.CurrentRun;
        var data = RunData.Get(state);
        var rows = state != null && data != null && data.Maps.TryGetValue(state.CurrentActIndex, out var map)
            ? map.AddedRows : 0;
        return original + Math.Sign(original) * rows * 150f;
    }

    public static void ResizeBackground(NMapScreen screen)
    {
        var background = screen.GetNode<NMapBg>("TheMap/MapBg");
        var middle = background.GetNode<TextureRect>("MapMid");
        var extraHeight = ExpandHeight(3240) - 3240;
        middle.CustomMinimumSize = new Vector2(0, 1080 + extraHeight);
        middle.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
        RefreshMiddle(middle);
        background.Size = new Vector2(background.Size.X, 3240 + extraHeight);
        screen.Drawings.Size = new Vector2(screen.Drawings.Size.X, 3240 + extraHeight);
        RepositionBackground.Invoke(background, null);
        ResizeDrawingViewports(screen.Drawings);
    }

    public static void RefreshMiddle(TextureRect middle)
    {
        var paper = middle.GetNodeOrNull<MapPaper>("LongerMapPaper");
        var extended = middle.CustomMinimumSize.Y > 1080;
        if (paper == null && extended)
        {
            paper = new MapPaper { Name = "LongerMapPaper", MouseFilter = Control.MouseFilterEnum.Ignore, UseParentMaterial = true };
            middle.AddChild(paper);
            paper.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        }
        middle.SelfModulate = extended ? Colors.Transparent : Colors.White;
        if (paper != null)
        {
            paper.Visible = extended;
            paper.QueueRedraw();
        }
    }

    public static void ResizeDrawingViewports(NMapDrawings drawings)
    {
        var size = new Vector2I(960, Mathf.CeilToInt(drawings.Size.Y / 2));
        foreach (var child in drawings.GetChildren().OfType<Control>())
        {
            var viewport = child.GetNode<SubViewport>("DrawViewport");
            if (viewport.Size != size)
                viewport.Size = size;
        }
    }

    public static void SetSkullIcon(NNormalMapPoint node)
    {
        var state = RunData.CurrentRun;
        var data = RunData.Get(state);
        if (node.Point.PointType != MapPointType.Elite || state == null || data == null
            || !data.Maps.TryGetValue(state.CurrentActIndex, out var map)
            || !map.SkullBosses.ContainsKey(RunData.CoordinateKey(node.Point.coord)))
            return;
        node.GetNode<TextureRect>("%Icon").Texture = _skull ??= LoadIcon("skull.svg");
        node.GetNode<TextureRect>("%Outline").Texture = _outline ??= LoadIcon("skull-outline.svg");
        node.TooltipText = "骷髅首领 · 精英奖励";
    }

    private static Texture2D LoadIcon(string name)
    {
        using var stream = typeof(Entry).Assembly.GetManifestResourceStream($"LongerMapSpire.Assets.{name}")!;
        using var reader = new StreamReader(stream);
        using var image = new Image();
        var error = image.LoadSvgFromString(reader.ReadToEnd());
        if (error != Error.Ok)
            throw new InvalidDataException($"骷髅地图图标加载失败：{error}");
        return ImageTexture.CreateFromImage(image);
    }
}

public sealed class MapPaperTexturePatch : IPatchMethod
{
    public static string PatchId => "map_paper_texture";
    public static string Description => "地图纸张纹理衔接";
    public static bool IsCritical => true;
    public static ModPatchTarget[] GetTargets() => [new(typeof(NMapBg), "OnVisibilityChanged")];
    public static void Postfix(NMapBg __instance) => MapVisuals.RefreshMiddle(__instance.GetNode<TextureRect>("MapMid"));
}

public sealed class MapBackgroundPatch : IPatchMethod
{
    public static string PatchId => "map_background";
    public static string Description => "加长地图纸张与涂鸦画布";
    public static bool IsCritical => true;
    public static ModPatchTarget[] GetTargets() => [new(typeof(NMapScreen), nameof(NMapScreen.SetMap))];
    public static void Postfix(NMapScreen __instance) => MapVisuals.ResizeBackground(__instance);
}

public sealed class MapBackgroundPositionPatch : IPatchMethod
{
    public static string PatchId => "map_background_position";
    public static string Description => "加长地图宽高比布局";
    public static bool IsCritical => true;
    public static ModPatchTarget[] GetTargets() => [new(typeof(NMapBg), "OnViewportChange")];

    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var matches = 0;
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (instruction.opcode != OpCodes.Ldc_R4 || instruction.operand is not float value || value is not (-1540f or -1620f))
                continue;
            yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(MapVisuals), nameof(MapVisuals.ExpandHeight)));
            matches++;
        }
        if (matches != 3)
            throw new InvalidOperationException("地图纸张布局接口发生变化。");
    }
}

public sealed class MapDrawingViewportPatch : IPatchMethod
{
    public static string PatchId => "map_drawing_viewport";
    public static string Description => "加长地图涂鸦纹理";
    public static bool IsCritical => true;
    public static ModPatchTarget[] GetTargets() => [new(typeof(NMapDrawings), "GetDrawingStateForPlayer")];
    public static void Postfix(NMapDrawings __instance) => MapVisuals.ResizeDrawingViewports(__instance);
}

public sealed class MapLayoutPatch : IPatchMethod
{
    private const string PointLayout = "LayOutPoints";

    public static string PatchId => "map_layout";
    public static string Description => "加长地图布局与滚动范围";
    public static bool IsCritical => true;
    public static ModPatchTarget[] GetTargets() =>
    [
        new(typeof(NMapScreen), PointLayout),
        new(typeof(NMapScreen), nameof(NMapScreen.SetMap)),
        new(typeof(NMapScreen), "UpdateScrollPosition"),
        new(typeof(NMapScreen), "GetRowScrollPos")
    ];

    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        var method = __originalMethod.Name;
        List<float> heights = method switch
        {
            PointLayout => [2325f],
            nameof(NMapScreen.SetMap) => [-1980f, -2280f],
            "UpdateScrollPosition" => [1800f, 1800f],
            "GetRowScrollPos" => [1800f],
            _ => throw new InvalidOperationException($"未知地图布局方法：{method}")
        };
        var expand = AccessTools.Method(typeof(MapVisuals), nameof(MapVisuals.ExpandHeight));
        var result = instructions.ToList();
        for (var i = 0; i < result.Count; i++)
        {
            var instruction = result[i];
            if (instruction.opcode != OpCodes.Ldc_R4 || instruction.operand is not float value || !heights.Remove(value))
                continue;

            // 双首领间距只压缩原有地图，新增高度与纸张、滚动范围保持一致。
            if (method is PointLayout or nameof(NMapScreen.SetMap))
            {
                if (i + 2 >= result.Count || !result[i + 1].IsLdloc() || result[i + 2].opcode != OpCodes.Mul)
                    throw new InvalidOperationException($"地图间距计算发生变化：{method}");
                i += 2;
            }
            result.Insert(++i, new CodeInstruction(OpCodes.Call, expand));
        }
        if (heights.Count != 0)
            throw new InvalidOperationException($"地图布局接口发生变化：{method}");
        return result;
    }
}

public sealed class SkullIconPatch : IPatchMethod
{
    public static string PatchId => "skull_icon";
    public static string Description => "骷髅地图节点图标";
    public static bool IsCritical => true;
    public static ModPatchTarget[] GetTargets() => [new(typeof(NNormalMapPoint), "UpdateIcon")];
    public static void Postfix(NNormalMapPoint __instance) => MapVisuals.SetSkullIcon(__instance);
}

public sealed class RestSiteAnimationPatch : IPatchMethod
{
    public static string PatchId => "rest_site_animation";
    public static string Description => "追加幕火堆角色动画";
    public static bool IsCritical => true;
    public static ModPatchTarget[] GetTargets() => [new(typeof(NRestSiteCharacter), nameof(NRestSiteCharacter._Ready))];

    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var getter = AccessTools.PropertyGetter(typeof(IRunState), nameof(IRunState.CurrentActIndex));
        var matches = 0;
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (!instruction.Calls(getter))
                continue;
            yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(MapVisuals), nameof(MapVisuals.VisualActIndex)));
            matches++;
        }
        if (matches != 1)
            throw new InvalidOperationException("火堆角色动画接口发生变化。");
    }
}
