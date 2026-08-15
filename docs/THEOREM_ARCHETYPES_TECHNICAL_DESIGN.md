# 数学定理流派技术设计

> 版本：V1.0  
> 前置设计：[THEOREM_ARCHETYPES_DESIGN.md](./THEOREM_ARCHETYPES_DESIGN.md)  
> 状态：S5 主动定理、确定性卡池、三级终局能力与组合定理均已实现

## 1. 运行时模型

新增 `TheoremBuild` 作为 `RoomDirector` 持有的本局构筑状态。它保存三个流派槽位，每个槽位包含流派 ID、等级和触发计数。`StartRound()` 只重置房间状态，不重置 `TheoremBuild`。

```text
RoomDirector
  ├─ TheoremBuild
  ├─ PlayerController
  │   └─ WeaponController (读取 TheoremBuild)
  └─ RewardOverlay (展示带流派标签的升级)
```

## 2. 事件接口

武器在发射和命中时向构筑状态报告事件：

- `OnShotFired`：用于欧氏精准计数、非欧过载计数和分形第 4 发；
- `OnProjectileHit`：携带目标角、命中精度、子弹类型和是否分裂；
- `OnDash`：预留给后续拓扑流派；
- `OnRoomStarted` / `OnRoomEnded`：处理每房一次效果。

所有事件只产生 `ProjectileSpec` 或结构命中参数，不直接修改 Godot 节点，避免规则和表现互相递归。

## 3. 子弹规格

扩展现有 `ProjectilePool.Fire` 参数为不可变 `ProjectileSpec`：

- `Kind`：守恒、过载；
- `TargetDelta` / `OtherDelta` / `LockTicks`：结构效果；
- `SpeedScale`：速度倍率；
- `SplitDepth`：分裂深度，最大 1；
- `AngleOffset`：分裂子弹的偏转角；
- `SchoolTag`：用于 HUD 和命中反馈。

默认基础弹保持现有行为，未激活流派时规格与 S1.1 完全一致。

## 4. 三个流派的接入规则

### 4.1 Euclid

`WeaponController` 记录连续顶点命中数。达到 3 后设置一次 `PrecisionInjection`，下一次顶点命中将 `TargetDelta += 3000`，并将 `OtherDelta = 0`。触发后计数清零。

### 4.2 NonEuclid

发射计数按流派等级计算间隔：1 级 8 发、2 级 7 发、3 级 6 发。达到间隔时生成过载规格。2 级额外写入 `PressureTransferRatio=0.25`，由结构结算层在过载命中时转移邻角压力。

### 4.3 Fractal

第 4 发命中后由 `Projectile2D` 请求池生成两枚 `SplitDepth=1` 子弹。子弹继承主弹结构效果的 45%，速度为主弹的 0.9 倍；子弹不再触发分裂。2 级的尺度计数由 `TheoremBuild` 按不同顶点命中维护。

## 5. 奖励卡牌

`RewardOverlay` 从流派卡池抽取 3 张互不重复的卡。卡牌 ID 使用 `euclid_*`、`noneuclid_*`、`fractal_*` 前缀。选择卡牌时调用 `RoomDirector.SelectUpgrade`，由 `TheoremBuild.ApplyCard` 激活或升级流派。

原有 `acute`、`overload`、`focus` 保留兼容映射，旧测试可继续验证基础数值升级；正式界面优先展示新流派卡。

## 6. HUD 与表现

`ShooterHud` 增加流派面板：每个激活槽显示中文名、等级和简短触发计数。弹道表现：欧氏为细直线、非欧为带环过载弹、分形为命中后偏转的双线。所有信息同时通过文字或形状表达，不依赖颜色。

## 7. 测试策略

- 单元测试：等级升级、触发间隔、分裂深度上限、兼容旧卡；
- 集成测试：三个流派在同一房间内同时激活，阵营碰撞与结构崩坏仍正确；
- 窗口验收：正常战斗、奖励界面、欧氏精准触发、非欧过载弹、分形分裂各截一张图；
- 回归：现有 36 项 .NET 测试、Godot 头less smoke test 和 S1.1 窗口验收继续通过。

## 8. 实现顺序

1. `TheoremBuild` 与卡牌数据；
2. `ProjectileSpec` 和 `ProjectilePool` 兼容重载；
3. `WeaponController` 接入三种发射规则；
4. `Projectile2D` 实现一次分裂与表现；
5. 奖励池和 HUD；
6. 自动化测试、窗口截图和代码审查。

## 9. 当前实现同步

- `TheoremBuild.MaxLevel` 保持为 3，学派等级与独立模块、主动槽状态已经分离。
- 奖励按种子、楼层、精英标记和当前构筑确定生成，不再存在第 4、5 张定义不可达的问题。
- `Q/E` 主动槽、冷却显示和满槽替换/放弃流程已实现。
- 欧氏三级危险角回收、非欧三级裂隙闪避、分形三级 0.45 秒多目标射速返还已进入运行时。
- 双曲平行、中位线定理和递归曲率已接入 `ProjectileSpec`，且不能绕过分裂深度与弹丸池上限。
- 当前验证基线为零警告构建、38 项 .NET 测试、S3 六层射击烟测和旧 M2 烟测。
