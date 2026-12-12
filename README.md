# 更长的高塔 · LongerMapSpire

适用于《杀戮尖塔 2》0.115.0 的地图模组，支持单人普通模式和恐惧模式，依赖 RitsuLib 0.6.19。

- 每幕在关底火堆之前追加 0–100 行地图。
- 按整数权重分配七类额外房间。
- 骷髅房挑战随机完整 Boss 遭遇，胜利后获得精英奖励。
- 第三幕后追加 0–13 幕，按原有三种阶段重新抽取区域。
- 从第四幕开始，逐幕叠加敌人生命值与攻击伤害。
- 在 RitsuLib 模组设置界面调整选项，本局设置随存档保存。

安装和选项说明见 [使用说明](docs/使用说明.md)。

## 构建

需要 .NET SDK 9 或 10、Godot 4.5.1 .NET、本地游戏 0.115.0，以及 RitsuLib 0.6.19 的完整运行包。

```powershell
Copy-Item local.props.template local.props
```

编辑 `local.props`，填写游戏目录、Godot 可执行文件与 RitsuLib 运行包目录。RitsuLib 0.6.19 在游戏 0.115.0 上自动选用 `compat/0.114.0/`。构建使用同一组程序集，运行包需保留 `RitsuLib.References.props`、`compat/` 和 `shared/`。

```powershell
dotnet build LongerMapSpire.csproj -c Release
```

模组文件生成到 `artifacts/LongerMapSpire/`。图标嵌入 DLL，安装时复制该文件夹中的 DLL 与 JSON。

## 开发资料

- [RitsuLib 0.6.19](https://github.com/BAKAOLC/STS2-RitsuLib/releases/tag/v0.6.19)
- [模组开发教程](https://tutorials.sts2modding.com/)
- [项目状态](docs/ai/process/项目状态.md)
