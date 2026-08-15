# S8 解决方案兼容性修复设计

## 目标

让 Godot .NET 编辑器和 Windows Desktop 导出流程在 `game` 项目目录中找到传统格式的 `TriangleBrawl.Game.sln`。

## 现状

- 仓库根目录已有包含 core、game、tests 的传统 `TriangleBrawl.sln`。
- `game` 目录下通过新版 .NET SDK 默认命令生成了 `TriangleBrawl.Game.slnx`。
- Godot 当前导出器仍按 `TriangleBrawl.Game.sln` 解析项目，因此导出失败。

## 方案

在 `game` 目录生成传统 `.sln` 文件，并将 `TriangleBrawl.Game.csproj` 与 `core/TriangleBrawl.Core.csproj` 加入其中。保留 `.slnx` 作为 SDK 生成的辅助文件，不将其重命名冒充 `.sln`。

## 验证

1. `dotnet sln TriangleBrawl.Game.sln list` 能列出两个项目。
2. `dotnet build TriangleBrawl.Game.sln --no-restore` 零警告通过。
3. Godot 重新加载项目后执行 Windows Desktop 导出，并启动输出 EXE 烟测。
