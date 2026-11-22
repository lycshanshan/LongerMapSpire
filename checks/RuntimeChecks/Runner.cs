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
        AssemblyLoadContext.GetLoadContext(typeof(Runner).Assembly)!.Resolving += (context, name) =>
        {
            string[] roots = [gameDir + "/data_sts2_windows_x86_64", runtimeDir + "/shared", runtimeDir + "/compat/0.113.0"];
            var path = roots.Select(root => root + "/" + name.Name + ".dll").FirstOrDefault(System.IO.File.Exists);
            return path == null ? null : context.LoadFromAssemblyPath(path);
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
                await IntegrationChecks.Run();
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
}
