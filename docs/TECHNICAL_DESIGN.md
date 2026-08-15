# 《△大乱斗》MVP 技术设计

> **历史文档：已被 [TECHNICAL_DESIGN_V2_SHOOTER.md](./TECHNICAL_DESIGN_V2_SHOOTER.md) 取代。**  
> 本文仅记录旧版回合制卡牌原型架构，不再代表当前实现目标。

> 文档版本：V0.2  
> 更新日期：2026-08-11  
> 依赖设计：[GAME_DESIGN.md](./GAME_DESIGN.md) V1.1  
> 文档状态：已确认（2026-08-11）

## 1. 目标与范围

本文档定义《△大乱斗》MVP 的技术边界、模块关系、核心数据结构和验证方法。第一实现里程碑只包含可自动测试的战斗规则核心，不包含地图、商店、美术动画或完整战斗 UI。

技术目标：

- 规则计算不依赖 Godot 场景树、帧率、动画或输入。
- 预演和正式结算使用同一条计算路径。
- 相同内容版本、随机种子和指令序列必定得到相同结果。
- 所有规则变化形成可检查的事件日志。
- 先用测试证明守恒、过载、护盾和崩坏闭环，再制作表现层。

非目标：

- 首阶段不实现网络同步、Mod、热更新或 ECS。
- 不提前抽象四边形与多敌人规则。
- 不制作通用可视化脚本语言；MVP 使用有限、可组合的效果类型。

---

## 2. 技术选型

| 项目 | 选择 | 原因 |
| --- | --- | --- |
| 引擎 | Godot 4.6.2 stable .NET | 本机已有官方 Mono/.NET 编辑器，版本可立即锁定 |
| C# 目标 | .NET 8 (`net8.0`) | 与本机 Godot 4.6.2 生成项目一致 |
| 渲染 | Godot 2D Canvas + Compatibility renderer | 适合 2D 图形、CanvasItem Shader，并扩大 PC 硬件兼容范围 |
| UI | Control + Theme + RichTextLabel | 原生响应式布局、焦点导航和主题资源适合卡牌界面 |
| 输入 | Godot Input Map | 用统一 Action 映射键鼠与手柄，移动端后续复用 |
| 测试 | NUnit + GdUnit4 | NUnit 测试纯规则，GdUnit4 负责场景与 UI 集成测试 |
| 内容 | Godot Resource 定义 + 纯 C# 运行时 DTO | 编辑体验清晰，规则核心保持无 Godot 依赖 |
| 存档 | 版本化 JSON | MVP 易检查、易迁移，写盘采用临时文件后原子替换 |

规则核心禁止引用 `Godot`。Godot 项目负责把自定义 Resource 转成规则核心可消费的只读 DTO。

### 2.1 当前开发环境核对

2026-08-11 检查结果：

- Godot .NET 编辑器：`D:\ximu\godot\Godot_v4.6.2-stable_mono_win64.exe`。
- 引擎版本：`4.6.2.stable.mono.official.71f334935`。
- 同目录存在匹配的 `GodotSharp` 组件。
- 现有 Godot C# 示例工程使用 `Godot.NET.Sdk/4.6.2` 与 `net8.0`。
- 系统已安装 `.NET SDK 10.0.302`；工程仍按 Godot 要求面向 `net8.0`。
- 当前仓库尚未初始化 Godot 工程，也不是 Git 仓库。

M0 直接使用上述官方 Godot 4.6.2 .NET 编辑器创建工程，不需要安装其他引擎。非 .NET 版 `Godot_v4.6.2-stable_win64.exe` 不用于本项目，避免 C# 构建能力缺失。

---

## 3. 工程结构

```text
rougelike/
├─ game/                           # Godot 工程根目录
│  ├─ project.godot
│  ├─ TriangleBrawl.Game.csproj
│  ├─ src/
│  │  ├─ Application/             # 回合编排、AI、爬塔用例
│  │  ├─ Content/                 # Resource 定义与 DTO 适配
│  │  ├─ Presentation/            # Control、场景、动画、音频
│  │  └─ Infrastructure/          # 存档、日志、Godot 适配器
│  ├─ scenes/
│  ├─ resources/
│  ├─ assets/
│  └─ addons/                     # GdUnit4，版本锁定
├─ core/
│  └─ TriangleBrawl.Core/
│     ├─ Model/
│     ├─ Commands/
│     ├─ Effects/
│     ├─ Resolution/
│     ├─ Events/
│     ├─ Random/
│     └─ TriangleBrawl.Core.csproj
├─ tests/
│  ├─ TriangleBrawl.Core.Tests/
│  └─ GodotIntegration/
├─ TriangleBrawl.sln
└─ docs/
```

项目依赖：

- `TriangleBrawl.Core`：独立 `net8.0` 类库，无 Godot 引用。
- `TriangleBrawl.Game`：使用 `Godot.NET.Sdk/4.6.2`，引用 Core；Application、Content、Presentation 以命名空间和目录分层。
- `TriangleBrawl.Core.Tests`：NUnit 测试项目，只引用 Core。
- `GodotIntegration`：由 GdUnit4 在 Godot 无窗口模式运行，覆盖场景和 UI。

Godot 工程放在 `game/` 子目录，使引擎的 C# 默认文件收集不会把独立测试源码编入游戏程序集。依赖只能从外层指向内层，Core 不通过 Signal、Autoload、事件或服务定位器反向读取 UI。

---

## 4. 运行时架构

```mermaid
flowchart LR
    Input["玩家输入 / AI"] --> Command["BattleCommand"]
    Command --> Validator["CommandValidator"]
    Validator --> Resolver["BattleResolver"]
    Content["只读内容 DTO"] --> Resolver
    RNG["确定性随机源"] --> Resolver
    Resolver --> State["BattleState"]
    Resolver --> Events["DomainEvent 列表"]
    Events --> Presenter["战斗表现层"]
    State --> ViewModel["只读 ViewModel"]
    ViewModel --> Presenter
```

一次交互只提交一个 `BattleCommand`。`BattleResolver` 在内存副本上完成校验和原子结算，成功后返回新状态与事件；失败时原状态不变。

表现层不订阅零散字段变化，而是消费：

1. 结算前快照。
2. 有序领域事件。
3. 结算后快照。

这样动画可以加速、跳过或重播，却不会改变规则结果。

---

## 5. 核心领域模型

### 5.1 基础值对象

| 类型 | 关键字段 | 约束 |
| --- | --- | --- |
| `AngleId` | A、B、C | 固定枚举，不使用字符串参与逻辑 |
| `TriangleAngles` | A、B、C | 整数；构造战斗初态时均为 1..179 |
| `CombatantId` | 稳定整数 ID | 单敌人 MVP 仍不写死 Player/Enemy 字符串 |
| `AngleDelta` | 目标、变化量、来源类型 | 0 不生成事件；正负数语义明确 |
| `PressureMask` | 三位位集 | 表示 A/B/C 是否承压 |
| `RuleLimits` | 稳定容量、单角崩坏阈值 | MVP 默认 180、180 |

`TriangleAngles` 提供总角度、最小/最大角集合和替换值方法，但不自行处理护盾或状态。

### 5.2 战斗单位状态

`CombatantState` 包含：

- `CombatantId Id`
- `TriangleAngles Angles`
- `RuleLimits Limits`
- `int StructuralShield`
- `PressureMask Pressure`
- `CollapseState Collapse`
- 状态实例只读列表
- 能力实例只读列表
- 每回合与每场触发计数器

状态变化只允许由 Resolver 产生的新快照完成。禁止 UI 或内容资产直接修改运行时字段。

### 5.3 战斗状态

`BattleState` 包含：

- 玩家与单个敌人的 `CombatantState`
- `TurnPhase`
- 回合数与当前行动方
- PE、专注剩余额度
- 抽牌、手牌、弃牌、消耗区与能力区
- 当前敌人意图
- 待处理的泄压请求
- 确定性随机源状态
- 战斗结果与递增事件序号

`TurnPhase`：

```text
BattleStart
PlayerTurnStart
PlayerAction
PlayerDischarge
EnemyAction
EnemyDischarge
BattleWon
BattleLost
```

状态机拒绝与当前阶段不匹配的命令，例如在 `EnemyAction` 打牌或在没有过载请求时提交泄压。

---

## 6. 指令与效果

### 6.1 玩家/系统指令

第一阶段需要支持：

- `StartBattleCommand`
- `PlayCardCommand(cardInstanceId, targetSelection)`
- `UseFocusCommand(fromAngle, toAngle, amount)`
- `EndPlayerTurnCommand`
- `SubmitDischargeCommand(allocation)`
- `ExecuteEnemyIntentCommand`

`targetSelection` 是结构化对象，能够表达主目标角、次目标角和方向。不能让 Resolver 解析卡牌描述文本。

### 6.2 效果规格

MVP 的 `EffectSpec` 使用封闭枚举与参数，不使用任意脚本：

- `ApplyConservedDelta`
- `ApplyOverloadDelta`
- `GrantShield`
- `SwapAngles`
- `SetAngles`
- `TransferAngle`
- `DrawCards`
- `AddStatus`
- `AddAbility`
- `Discharge`

每张卡牌 DTO 按顺序包含一个或多个效果规格。复杂卡牌由已有节点组合；只有无法清晰组合且经过评审的规则才增加新效果种类。

### 6.3 原子效果

一张牌可以包含多个原子效果。例如“拓扑重组+”包含：

1. 交换两个角。
2. 获得 3 结构护盾。

每个原子效果完成替代、减免、同时写入、触发和崩坏检查后，才执行下一个效果。若战斗已经结束，剩余效果取消并记录原因。

同一个守恒效果里的多个 `AngleDelta` 必须批量写入，不能因 A 先增加到 180°而在 B/C 尚未减少前提前判定。

---

## 7. 统一结算管线

`BattleResolver.Resolve(state, command, mode)` 返回 `ResolutionResult`：

- `IsValid`
- `ValidationErrors`
- `ResultState`
- `DomainEvents`
- `DecisionRequest`（需要玩家继续选择时）

结算顺序：

1. 校验阶段和基础目标。
2. 锁定卡牌费用、目标与基础数值。
3. 应用来源方数值修正。
4. 应用替代效果，镜像最多替代一次并携带链深度。
5. 应用目标方减免与结构护盾。
6. 批量提交原子角度变化。
7. 对实际收到外部过载的角设置承压。
8. 触发 `AfterAngleChanged` 能力与状态。
9. 检查双方崩坏；同一原子效果双崩时主动方失败。
10. 记录领域事件并继续下一原子效果。

所有乘法修正应用于绝对变化量，向下取整后恢复符号。加法修正在乘法之后执行。数值最低可以修正到 0，不允许从正向反转为负向。

---

## 8. 预演

预演调用与正式出牌相同的 Resolver，只改变运行模式：

- 在 `Preview` 模式克隆状态和随机源。
- 不消费正式随机源、不写日志文件、不播放表现事件。
- 返回角度、S、O、护盾、承压和崩坏预测。
- 含随机分支时返回所有离散结果；组合过多时返回范围与候选目标。

第一阶段卡牌均为确定效果，因此预演结果必须和随后未受其他输入干扰的正式结算完全一致。

---

## 9. 过载与泄压实现

### 9.1 生成请求

在阵营所属回合结束时：

1. 计算 `overload = max(0, sum - effectiveCapacity)`。
2. 若 overload 为 0，清除承压并继续状态机。
3. 计算每个未承压角的 `available = angle - 1`。
4. 若 available 总和小于 overload，先询问可触发的保命被动；仍不足则崩坏。
5. 玩家生成 `DischargeRequest` 并暂停状态机；敌人由 AI 立即选择。

### 9.2 校验分配

`DischargeAllocation` 必须满足：

- 三个值均为非负整数。
- 承压角分配值为 0。
- 总分配值等于请求中的 overload。
- 每角结算后至少为 1°。

提交成功后一次性扣除全部分配、检查崩坏、清除承压，再继续后续阶段。失败只返回校验错误，不改变状态。

### 9.3 均衡者被动

当合法容量不足且被动本场未使用时，生成 `ReleasePressureDecision`：玩家选择一个承压角移除标记，然后重新计算合法容量。AI 无此被动。

---

## 10. 卡牌与牌堆

### 10.1 定义与实例分离

- `CardDefinition`：稳定内容 ID、费用、类型、关键词、效果和升级版本。
- `CardInstance`：本局唯一 ID、定义 ID、是否升级和临时费用修正。

存档保存实例与定义 ID，不序列化 Godot Resource 路径或对象引用。加载时若定义缺失，停止恢复并给出可诊断错误，不能静默删牌。

### 10.2 洗牌

使用 Fisher-Yates 和项目自有 `IDeterministicRandom`。禁止规则代码调用 `GD.Rand*`、`RandomNumberGenerator`、`System.Random.Shared` 或系统时间。

初始固有牌先从卡组取出，再洗其余牌；多张固有牌按卡组实例 ID 稳定排序后加入手牌。

---

## 11. 敌人意图与 AI

`EnemyDefinition` 配置初始角度和 `IntentPattern`。首阶段只实现固定循环与带权选择两类策略。

意图生成时即锁定：

- 意图定义 ID。
- 目标角；并列目标用确定性随机源选择。
- 基础效果值和可公开条件。

执行前仍通过 Resolver 重新验证。若目标因玩家行动不再是最大/最小角，意图继续攻击已经锁定的角，确保公开预告可信。

AI 泄压候选：

1. 枚举全部从单个合法角泄出。
2. 枚举尽可能平均泄出。
3. 丢弃非法候选。
4. 按危险度、下一意图协同和形态偏好评分。
5. 最高分并列时使用确定性随机源。

---

## 12. 领域事件与战斗日志

首阶段事件类型：

- `CommandAccepted`
- `CardPlayed`
- `EnergyChanged`
- `ShieldChanged`
- `AnglesChanged`
- `PressureChanged`
- `StatusChanged`
- `DischargeRequested`
- `DischargeApplied`
- `CombatantCollapsed`
- `PhaseChanged`
- `IntentDeclared`
- `BattleEnded`

每个事件包含事件序号、回合、来源、目标、原因 ID 和变化前后关键值。日志使用结构化对象；本地文本只是调试投影，不能成为存档或回放的唯一数据源。

---

## 13. Godot 表现层边界

表现层在第二里程碑接入：

- `BattlePresenter : Node` 将只读状态映射为 ViewModel，并把领域事件排入表现队列。
- `TriangleView : Control` 根据三个逻辑角计算显示顶点，在 `_Draw()` 中绘制轮廓、填充与角弧，并由 Tween 负责插值。
- `HandView : Control` 只发送卡牌实例 ID 与目标选择。
- `IntentView : Control` 完整显示已经锁定的意图。
- `DischargePanel : Control` 通过三个 `SpinBox` 约束整数分配总量。
- `BattleScene.tscn` 负责组合视图；规则服务以普通 C# 对象存在，不做 Node。

视图对象不能直接扣 PE、改角度或推进回合。动画完成回调只控制下一条表现事件播放，不控制规则结算是否发生。

三角形渲染需要独立测试 1°、2°、178°、179° 和接近共线状态。视觉可压缩边长，但角度数值和辅助角弧必须保持真实。

Godot Signal 只用于表现层输入和动画通知。领域事件不直接映射成全局 Signal，避免场景树连接顺序影响规则确定性。全局设置或场景切换可使用少量明确的 Autoload；战斗状态本身不放入 Autoload。

---

## 14. 内容校验

Godot 导入或开发构建前运行内容检查：

- ID 唯一且只含小写 ASCII、数字、下划线。
- 费用非负，效果参数在允许范围。
- 守恒效果所有 delta 合计为 0。
- 固定初始角均在 1..179，且初始总和符合角色容量。
- 卡牌目标需求与效果引用一致。
- 定义引用的状态、能力、意图和本地化键存在。

校验失败阻止开发构建，避免错误内容在运行时才暴露。

---

## 15. 存档与版本

MVP 存档分为：

- `ProfileSave`：设置、解锁、真理碎片。
- `RunSave`：内容版本、随机种子、路线、牌组、遗物、金币和当前节点。
- 战斗内临时快照：只用于崩溃恢复，不提供玩家自由读档回退。

所有存档包含 `schemaVersion` 和 `contentVersion`。迁移器按版本逐级升级，不允许跨版本猜测字段。写盘先写同目录临时文件，完成校验后替换正式文件，并保留一个最近备份。

第一里程碑不实现磁盘存档，但领域对象不能持有 Godot Node、Resource、RID 或场景路径引用，以免后续无法序列化。

---

## 16. 测试方案

### 16.1 Core 单元测试（NUnit）

最低覆盖：

1. 守恒批量变化前后总角度相同。
2. 守恒变化可触发大角与零角崩坏。
3. 结构护盾只抵消外部正向变化，并按实际值设置承压。
4. 完全抵消的过载不设置承压。
5. 泄压不能使用承压角，且结果总和回到容量。
6. 合法泄压容量不足时触发崩坏或均衡者被动。
7. 原子效果双崩时主动方失败。
8. 镜像最多替代一次，不递归反射。
9. 专注保持守恒，拒绝 0°/180°结果与超额转移。
10. 补抽至 5、手牌上限、洗牌、保留与消耗规则。
11. 同种子同指令序列得到相同快照和事件。
12. Preview 不修改原状态与随机源，结果和正式结算一致。

### 16.2 状态机测试

- 合法流程能从 BattleStart 到 BattleWon/BattleLost。
- 每个阶段拒绝越权命令。
- 玩家泄压请求会暂停推进，合法提交后恢复。
- 敌人意图在生成后锁定，玩家改变角度不改变目标。
- 战斗结束后拒绝所有会改变规则状态的命令。

### 16.3 Godot 场景集成测试（GdUnit4）

第二里程碑加入：

- 出牌、目标选择、预演和事件动画按顺序工作。
- 泄压面板不能提交非法分配。
- 1°/179° 三角形可渲染且标签不溢出。
- 键鼠和手柄都能完成一场战斗。

---

## 17. 实施里程碑

### M0：工程基线

- 使用指定的 Godot 4.6.2 .NET 编辑器创建 Compatibility 2D 工程并锁定版本。
- 建立 solution、Core/Game/Test 项目、命名空间、目录和无窗口测试命令。
- 配置 `.gitignore` 排除 `.godot/`、`.mono/`、构建输出和本地编辑器状态。
- 验收：Godot 工程可无窗口导入并构建，NUnit 测试可执行。

### M1：规则核心

- 实现角度、护盾、承压、守恒/过载、崩坏和泄压。
- 实现统一 Resolver、预演和领域事件。
- 实现上述核心单元测试。
- 验收：测试全绿；Core 无 `Godot` 引用；同种子结果一致。

### M2：可玩战斗

- 实现 PE、专注、牌堆、初始 10 张牌和两种敌人。
- 接入基础战斗 UI、动态三角形、意图和泄压交互。
- 验收：可从战斗开始玩到明确胜负；所有出牌有结果预演。

### M3：垂直切片

- 扩至 12 张卡、3 种普通敌人、Boss 与 8 件遗物。
- 加入短地图、奖励、商店、休息点、事件和最小存档。
- 验收：可完成 15 至 25 分钟单局并采集设计文档所需遥测。

每个里程碑结束均执行设计对照、代码审查、自我修复和完整测试；未通过验收不进入下一阶段，也不自动推送或部署。

---

## 18. 第一批实现文件

批准 M0/M1 后，首批代码严格限制在：

```text
game/project.godot
game/TriangleBrawl.Game.csproj
core/TriangleBrawl.Core/Model/
core/TriangleBrawl.Core/Commands/
core/TriangleBrawl.Core/Effects/
core/TriangleBrawl.Core/Resolution/
core/TriangleBrawl.Core/Events/
core/TriangleBrawl.Core/Random/
tests/TriangleBrawl.Core.Tests/
TriangleBrawl.sln
```

首批不创建战斗美术、地图、商店或正式内容资产。先以测试构造器生成战斗状态，避免 UI 与内容制作掩盖规则问题。

---

## 19. 已确认事项

以下事项已于 2026-08-11 确认：

1. 接受锁定本机 Godot 4.6.2 stable .NET、`net8.0`、Compatibility renderer、Control UI 与 Input Map。
2. 接受规则核心不引用 Godot，并使用快照 + 指令 + 领域事件架构。
3. 接受第一批实现只完成 M0/M1，不直接制作完整 UI 或爬塔内容。
4. 接受使用 `D:\ximu\godot\Godot_v4.6.2-stable_mono_win64.exe` 创建和验证工程，不使用同目录的非 .NET 编辑器。

---

## 20. 实施状态

截至 2026-08-11：

- M0 已完成：Godot 4.6.2 .NET 工程、solution、Core/Game/Test 项目、Compatibility renderer 和最小启动场景已经建立。
- M1 已完成：不可变战斗快照、原子角度效果、守恒/过载、结构护盾、承压、泄压、均衡者解除承压、崩坏、镜像单次替代、领域事件、预演与确定性随机已经实现。
- Core 保持无 `Godot` 引用；Godot 工程通过无窗口导入、构建和最小场景启动。
- NUnit 回归测试已覆盖核心正常流程、非法状态、数值溢出和关键边界。
- M2 已完成：BattleSession 已接入牌堆、PE、专注、5 张补牌、两种敌人意图、卡牌预演、玩家泄压 UI 和敌方自动泄压。
- Godot 战斗场景已完成动态三角形绘制、角度按钮、卡牌手牌、预演栏、敌人选择、胜负信息和最小可访问键鼠交互。
- M2 通过 Godot 无窗口会话烟测；GdUnit4 仍属于后续 UI 集成测试工具，正式地图、商店、遗物和存档属于 M3。
