using Godot;
using LongerMapSpire;

public static class MapVisualPreview
{
    public static async Task Render(Node owner)
    {
        var directory = ProjectSettings.GlobalizePath("res://../output/preview");
        Directory.CreateDirectory(directory);
        foreach (var region in new[] { "overgrowth", "underdocks", "hive", "glory" })
        foreach (var rows in new[] { 1, 12, 100 })
        {
            var height = 1080 + rows * 150;
            var folds = Math.Max(1, 2 * Mathf.RoundToInt((height / 1080f - 1) / 2) + 1);
            foreach (var (name, seam) in new[] { ("top", 1080f), ("fold", 1080f + height / (float)folds), ("bottom", 1080f + height) })
            {
                var viewport = NewViewport(owner, new Vector2I(960, 540));
                var root = new Control { Scale = Vector2.One * 0.5f };
                viewport.AddChild(root);
                var background = new VBoxContainer { Position = new Vector2(0, 540 - seam), Size = new Vector2(1920, 3240 + rows * 150) };
                background.AddThemeConstantOverride("separation", 0);
                root.AddChild(background);
                AddPaper(background, region, "top", 1080);
                var middle = AddPaper(background, region, "middle", height);
                AddPaper(background, region, "bottom", 1080);
                MapVisuals.RefreshMiddle(middle);
                await SaveViewport(owner, viewport, Path.Combine(directory, $"{region}-{rows}-{name}.png"));
            }
        }
        await RenderIcons(owner, Path.Combine(directory, "icons.png"));
    }

    private static SubViewport NewViewport(Node owner, Vector2I size)
    {
        var viewport = new SubViewport { Size = size, Disable3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        owner.AddChild(viewport);
        var backdrop = new ColorRect { Color = new Color("182B31"), Size = size };
        viewport.AddChild(backdrop);
        return viewport;
    }

    private static TextureRect AddPaper(VBoxContainer parent, string region, string section, int height)
    {
        var paper = new TextureRect
        {
            Texture = ResourceLoader.Load<Texture2D>($"res://images/packed/map/map_bgs/{region}/map_{section}_{region}.png"),
            CustomMinimumSize = new Vector2(0, height), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
        };
        parent.AddChild(paper);
        return paper;
    }

    private static async Task RenderIcons(Node owner, string path)
    {
        var viewport = NewViewport(owner, new Vector2I(480, 160));
        viewport.GetChild<ColorRect>(0).Color = new Color("A78A67");
        var textures = new[]
        {
            ResourceLoader.Load<Texture2D>("res://images/atlases/ui_atlas.sprites/map/icons/map_monster.tres"),
            ResourceLoader.Load<Texture2D>("res://images/atlases/ui_atlas.sprites/map/icons/map_elite.tres"),
            ResourceLoader.Load<Texture2D>("res://images/atlases/ui_atlas.sprites/map/icons/map_rest.tres"),
            LoadSkull()
        };
        for (int index = 0; index < textures.Length; index++)
        {
            var icon = new TextureRect { Texture = textures[index], Position = new Vector2(12 + index * 120, 32), Size = new Vector2(96, 96),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
            viewport.AddChild(icon);
        }
        await SaveViewport(owner, viewport, path);
    }

    private static Texture2D LoadSkull()
    {
        using var stream = typeof(Entry).Assembly.GetManifestResourceStream("LongerMapSpire.Assets.skull.svg")!;
        using var reader = new StreamReader(stream);
        using var image = new Image();
        image.LoadSvgFromString(reader.ReadToEnd());
        return ImageTexture.CreateFromImage(image);
    }

    private static async Task SaveViewport(Node owner, SubViewport viewport, string path)
    {
        await owner.ToSignal(owner.GetTree(), SceneTree.SignalName.ProcessFrame);
        await owner.ToSignal(owner.GetTree(), SceneTree.SignalName.ProcessFrame);
        await owner.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var image = viewport.GetTexture().GetImage();
        image.SavePng(path);
        viewport.QueueFree();
    }
}
