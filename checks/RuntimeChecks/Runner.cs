using System.IO.Compression;
using System.Runtime.Loader;
using System.Xml.Linq;
using Godot;

public partial class Runner : Node
{
    public override async void _Ready()
    {
        var properties = XDocument.Load(ProjectSettings.GlobalizePath("res://../../local.props")).Root!.Element("PropertyGroup")!;
        var gameDir = properties.Element("Sts2Dir")!.Value;
        var runtimeDir = properties.Element("RitsuLibDir")!.Value;
        var loadContext = AssemblyLoadContext.GetLoadContext(typeof(Runner).Assembly)!;
        loadContext.Resolving += (context, name) =>
        {
            var path = System.IO.Path.Combine(gameDir, "data_sts2_windows_x86_64", name.Name + ".dll");
            return System.IO.File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
        };
        try
        {
            if (!ProjectSettings.LoadResourcePack(gameDir + "/SlayTheSpire2.pck"))
                throw new InvalidOperationException("游戏资源包加载失败。");
            if (OS.GetCmdlineUserArgs().Contains("--visual-preview"))
            {
                await MapVisualPreview.Render(this);
                GD.Print("VISUAL_PREVIEW_SAVED");
            }
            else
            {
                if (properties.Element("CheckRitsuLibSourceDir") is { } source)
                    MountFrameworkScripts(source.Value);
                var loader = loadContext.LoadFromAssemblyPath(System.IO.Path.Combine(runtimeDir, "STS2-RitsuLib.dll"));
                await IntegrationChecks.Run(gameDir, loader);
                GD.Print("CHECKS_PASSED");
            }
            GetTree().Quit();
        }
        catch (Exception exception)
        {
            GD.PrintErr(exception);
            GetTree().Quit(1);
        }
    }

    // Godot 编辑器在实例化这两个框架类时需要读取对应的脚本资源。
    private static void MountFrameworkScripts(string source)
    {
        var path = ProjectSettings.GlobalizePath("res://../output/ritsulib-scripts.zip");
        using (var zip = new ZipArchive(System.IO.File.Create(path), ZipArchiveMode.Create))
        {
            foreach (var script in new[] { "src/Diagnostics/Logging/RitsuDebugGodotLogListener.cs", "src/Ui/RitsuLibEmbeddedPngResourceLoader.cs" })
                zip.CreateEntryFromFile(System.IO.Path.Combine(source, script), script);
        }
        if (!ProjectSettings.LoadResourcePack(path))
            throw new InvalidDataException("框架脚本资源加载失败。");
    }
}
