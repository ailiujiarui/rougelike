# Triangle Brawl / △大乱斗

Godot 4.6.2 .NET 实时俯视角射击 Roguelike。移动、瞄准、持续射击、闪避和专注构成主要战斗；数学定理卡只在房间之间作为升级出现，不是战斗中的主要玩法。

当前 S3 可玩版包含固定六层短塔：普通战斗、多敌人战、路线分支与定理事件、钝角巨像精英、公理休整和非欧裂变体 Boss。欧氏守恒、非欧过载、分形递归三种定理流派可以跨房升级。详见 [S3 六层公理之塔设计](./docs/S3_SIX_FLOOR_TOWER_DESIGN.md)。

S4/S4.1 已加入几何弹幕特效与战斗可读性层：空间拖尾、真实结算浮字合并、欧氏守恒流、非欧曲线压力转移、分形尺度刻度、闪避残像、结构护盾、三角碎片崩坏、巨像顺序预警和 Boss 连线回卷。塔地图提供低/中/高特效强度与“减弱屏幕震动”，设置保存到 `user://settings.cfg`。详见 [S4 几何弹幕特效设计](./docs/S4_GEOMETRIC_VFX_DESIGN.md) 与 [S4.1 战斗可读性设计](./docs/S4_1_COMBAT_READABILITY_DESIGN.md)。

S5 已加入定理技能与跨流派组合构筑：房间间奖励使用确定性三选一，主动定理装备到 `Q/E`，包括角平分线、黎曼曲面和相似迭代；三级流派与双曲平行、中位线、递归曲率组合规则均已接入实时射击。卡牌仍只负责房间间构筑，不进入战斗手牌。详见 [S5 定理技能与组合构筑设计](./docs/S5_THEOREM_SKILLS_AND_SYNERGIES_DESIGN.md)。

S6 首批已将固定六层流程扩展为种子化九层短塔，加入动态分支、证明币、商店、遗物宝箱和首批遗物运行时。地图、奖励、商店库存和遭遇均由种子确定；战斗仍保持实时射击，卡牌与遗物只在房间之间处理。详见 [S6 可重复爬塔、遗物与经济设计](./docs/S6_REPLAYABLE_TOWER_RELIC_ECONOMY_DESIGN.md)。

S7 首批补全了主动定理与遗物的机制反馈：角平分线转移、黎曼曲率入口、相似迭代递归三角、裂隙与莫比乌斯双线带、遗物触发印记和平行线交汇器转嫁均已接入有界特效层。详见 [S7 主动定理与遗物特效设计](./docs/S7_ACTIVE_RELIC_VFX_DESIGN.md)。

## 环境

- Godot：`D:\ximu\godot\Godot_v4.6.2-stable_mono_win64.exe`
- 引擎：`4.6.2.stable.mono.official.71f334935`
- C#：`.NET 8`

## 构建与测试

```powershell
dotnet build .\TriangleBrawl.sln --no-restore
dotnet test .\TriangleBrawl.sln --no-restore
& 'D:\ximu\godot\Godot_v4.6.2-stable_mono_win64.exe' --headless --path .\game --scene res://scenes/shooter_sandbox_smoke_test.tscn
& 'D:\ximu\godot\Godot_v4.6.2-stable_mono_win64.exe' --headless --path .\game --scene res://scenes/battle_session_smoke_test.tscn
```

## 运行

```powershell
& 'D:\ximu\godot\Godot_v4.6.2-stable_mono_win64.exe' --path .\game
```

- `WASD`：移动
- 鼠标：瞄准
- 鼠标左键：射击
- `Space`：闪避
- `F`：专注调整
- `R`：换弹
- `Q` / `E`：释放已装备的主动定理

## 目录

- `core/TriangleBrawl.Core`：角度结构、命中与崩坏规则。
- `game`：Godot 工程，主场景为 `shooter_sandbox.tscn`。
- `tests/TriangleBrawl.Core.Tests`：NUnit 核心规则回归。
- `docs`：玩法与阶段设计文档。

旧的回合制卡牌原型保留在 `battle.tscn`，仅作为 M2 回归基线，不是当前射击玩法的目标架构。
