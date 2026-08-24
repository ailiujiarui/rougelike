# S9 README 可移植性清理设计

## 目标

移除 README 中绑定开发者机器的绝对路径，确保仓库文档可在其他 Windows 环境直接理解和复用。

## 规则

- 不在 README 写入 `D:\`、`C:\` 等开发机路径。
- Godot 命令使用已加入 PATH 的 `godot` 命令；未加入 PATH 的用户自行替换为本机 Godot .NET 可执行文件路径。
- `user://settings.cfg` 是 Godot 运行时虚拟存储路径，不属于开发机绝对路径，保留。

## 验证

使用正则扫描 README，确认不再出现 Windows 盘符绝对路径；检查链接和 PowerShell 命令结构未被破坏。
