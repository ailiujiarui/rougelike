# 《△大乱斗》射击 Roguelike 技术设计

> 文档版本：V1.0  
> 更新日期：2026-08-11  
> 文档状态：架构方向已确认；S2.2 三敌人多波次已实现并通过自动/窗口验收（2026-08-12）  
> 依赖设计：[GAME_DESIGN_V2_SHOOTER.md](./GAME_DESIGN_V2_SHOOTER.md)  
> 引擎：Godot 4.6.2 .NET / C# / .NET 8

## 1. 现状审计

当前仓库是可构建、可运行的回合制卡牌原型：

- game/project.godot 的主场景现为 scenes/shooter_sandbox.tscn；旧 battle.tscn 仍保留。
- BattleScene 构建手牌、PE、回合按钮、敌人意图和泄压交互。
- BattleSession 负责抽牌、出牌、结束回合与敌方行动。
- TriangleBrawl.Core 的 BattleState、TurnPhase 与 BattleResolver 围绕原子卡牌命令结算。
- 当前烟测验证五张起手牌、三点 PE 和回合流转。

该实现与实时射击目标不兼容。迁移不能只给旧界面增加移动按钮，而应建立独立的实时结构核心和 Godot 物理表现层。

## 2. 技术目标

1. 结构数学独立于 Godot 节点、画面帧率和输入设备，可通过 NUnit 确定性测试。
2. 移动、弹丸、碰撞和 AI 固定在物理帧执行。
3. 一个命中事件只改变一次结构状态，视觉动画不反向驱动规则。
4. 卡牌升级是运行时修饰器，不依赖手牌或回合状态。
5. 旧原型在射击沙盒通过前保持可构建，避免迁移过程中失去可运行基线。
6. 关键参数数据化，设计数值无需修改控制器代码。

## 3. 分层架构

### 3.1 Domain：实时结构规则

位于 TriangleBrawl.Core，不引用 Godot。

计划新增：

- StructureState：角度、容量、护盾、锁定计时、崩坏状态。
- StructureHit：来源、目标角、变化类型、变化量、命中精度。
- StructureResolver：应用命中、护盾、守恒抽取、崩坏检查。
- VentState：实时过载与当前泄压目标。
- StructureSimulation：以固定时间步推进锁定计时和自动泄压。
- StructureEvent：命中、护盾吸收、角度变化、泄压切换、崩坏。

可以复用：

- AngleId 与 AngleIds。
- TriangleAngles，但需确认整数写入和不可变语义适合连续模拟。
- RuleLimits 的阈值表达。
- PressureMask，可改名或扩展为每角带剩余时间的锁定值。
- CombatantId。
- DeterministicRandom。

不会进入新产品路径：

- TurnPhase。
- BattleState 与 BattleCommand。
- BattleResolver。
- 抽牌、手牌、PE、结束回合和回合泄压。

旧类型暂不删除，放在旧原型命名空间和场景路径中继续回归。

### 3.2 Application：房间与本局流程

计划新增：

- CombatSession：持有实时单位结构状态，消费物理命中并分发事件。
- UpgradeRuntime：聚合本局升级并生成最终武器/结构参数。
- RoomDirector：敌人生成、波次状态、清房与奖励入口。
- RunDirector：随机种子、楼层、节点选择、货币和本局构筑。
- SaveService：后续保存设置与局外解锁，S0/S1 不实现。

Application 层不直接移动 Node2D，也不读取键鼠。

### 3.3 Presentation / Godot

计划新增节点脚本：

- ShooterScene：射击产品入口和场景编排。
- PlayerController : CharacterBody2D。
- EnemyController : CharacterBody2D。
- StructureComponent : Node，将 Godot 对象映射到结构状态。
- WeaponController : Node2D，控制射速、弹匣、换弹和枪口。
- Projectile2D : Area2D，负责飞行与单次碰撞报告。
- ProjectilePool : Node，复用弹丸节点。
- TriangleBody2D : Node2D，绘制形变轮廓、角标和危险反馈。
- VertexHitbox : Area2D，声明 A/B/C 顶点身份。
- ShooterHud : CanvasLayer。
- RoomArena : Node2D，持有边界、出生点和导航区域。

## 4. 场景结构

射击沙盒拟采用：

ShooterSandbox (Node2D)  
├─ Arena (Node2D)  
│  ├─ Bounds (StaticBody2D)  
│  ├─ Player (CharacterBody2D)  
│  │  ├─ TriangleBody2D  
│  │  ├─ CollisionShape2D  
│  │  ├─ WeaponController  
│  │  └─ StructureComponent  
│  ├─ Target (StaticBody2D，后续替换为 EnemyController)  
│  │  ├─ TriangleBody2D  
│  │  ├─ BodyHitbox (Area2D + CollisionPolygon2D)  
│  │  ├─ VertexA/B/C (Area2D + CircleShape2D)  
│  │  └─ StructureComponent  
│  └─ ProjectilePool  
└─ ShooterHud (CanvasLayer)

顶点 Area2D 使用独立碰撞层；身体 Area2D 使用另一层。弹丸在同一物理帧内先收集候选碰撞，并在物理帧末统一选择一次：顶点优先于身体，多个顶点候选时选择距弹丸路径最近者。只有选定结果会提交给结构规则，避免信号到达顺序改变伤害。

## 5. 固定步结构模拟

### 5.1 时间模型

- Godot PhysicsTicksPerSecond 默认 60。
- 移动、弹丸和 StructureSimulation 在 PhysicsProcess 中推进。
- 结构核心接收显式 delta，不读取系统时间。
- S0 测试使用 1/60 秒固定步，验证不同帧分组得到相同结果。

角度对外展示为整数，但泄压需要保留小数余量。StructureState 内部可使用“千分之一度”的整数定点值，显示和卡面统一向下取整，避免浮点累计和平台差异。

### 5.2 命中顺序

单次命中按以下顺序：

1. 检查发射者、目标、弹丸和命中区仍有效。
2. 根据顶点或身体命中计算最终变化量；缩放时对每项变化的绝对值向下取整，再恢复正负号。
3. 应用结构护盾。
4. 原子写入三个角的变化。
5. 过载命中更新目标角锁定剩余时间。
6. 检查 0 度和 180 度即时崩坏。
7. 产生不可变 StructureEvent 列表。
8. 表现层消费事件播放动画、音效和数字。

同一个 projectile instance id 与 target instance id 的组合只可结算一次。

### 5.3 自动泄压

每个物理步：

1. 减少三个顶点的锁定剩余时间，最小为零。
2. 计算超出稳定容量的过载量。
3. 若无过载，不执行泄压。
4. 从未锁定且大于 1 度的角中选择当前最大角。
5. 移除 min(泄压速率 × delta, 过载量, 该角到 1 度的容量)。
6. 容量耗尽时可在同一物理步继续选择下一合法角。
7. 若过载仍存在且没有合法角，触发崩坏。

锁定到期、泄压目标变化和崩坏都产生事件，便于 UI 清晰表达。

## 6. 物理与性能

### 6.1 碰撞体

- 玩家和移动敌人使用 CharacterBody2D。
- 场地边界使用 StaticBody2D。
- 弹丸使用 Area2D，不为每颗弹启用刚体求解。
- 三个顶点使用 CircleShape2D；身体使用 CollisionPolygon2D。
- 碰撞层明确分开：World、PlayerBody、EnemyBody、PlayerProjectile、EnemyProjectile、Vertex。

### 6.2 弹丸池

- 初始预热 256 个普通弹丸。
- 达到池上限时允许增长，并记录峰值供性能测试。
- 回收时清空速度、阵营、效果、已命中集合、拖尾和信号状态。
- 不在持续射击路径中频繁 Instantiate / QueueFree。

### 6.3 目标性能

- 1600×900 设计分辨率，1280×720 窗口验证。
- PC MVP 目标稳定 60 FPS。
- 压力场景：玩家与敌人合计 400 个活跃弹丸、10 个敌人。
- 物理帧不产生持续托管堆分配；高频事件使用复用缓冲区。

## 7. 数据资源

使用 Godot Resource 描述可调内容：

- WeaponDefinition：射速、弹匣、换弹、速度、角度效果、散布。
- ProjectileDefinition：碰撞半径、寿命、穿透、命中特效。
- EnemyDefinition：移动、结构初值、攻击模式、掉落权重。
- UpgradeDefinition：稀有度、标签、前置条件、层数上限和修饰器。
- RoomDefinition：场地、波次、奖励与下一节点规则。

Resource 只保存数据和稳定 ID，不直接保存运行时 Node 引用。升级效果以受控的 modifier 类型组合，避免通过任意字符串反射执行。

## 8. 输入与平台

在 project.godot 定义 move_left、move_right、move_up、move_down、aim、fire、dash、focus、skill_1、skill_2。

- 键鼠瞄准使用玩家到鼠标世界坐标的方向。
- 手柄右摇杆设置死区，低于阈值时保留上一次有效朝向。
- 切换输入设备只改变提示图标，不重置射击状态。
- 关键动作允许重绑定；S1 先提供固定默认映射。

## 9. 测试策略

### 9.1 Domain 单元测试

S0 至少覆盖：

- 顶点基础弹产生 +4/-2/-2。
- 身体命中产生 +2/-1/-1。
- 结构护盾只抵消正向外部变化。
- 过载锁定命中角 1.5 秒。
- 泄压优先最大合法角。
- 并列选择顺序确定。
- 泄压不会低于 1 度。
- 没有合法容量时崩坏。
- 任一角达到 0 或 180 时即时崩坏。
- 60 个固定步与等时长分组模拟结果一致。

### 9.2 Godot 场景烟测

S1 提供无窗口 smoke scene，自动：

1. 生成玩家、静态靶和弹丸池。
2. 分别向 A、B、C 发射一发。
3. 验证每个顶点身份和命中事件。
4. 验证同颗弹丸不重复结算身体命中。
5. 验证场景可启动、固定步推进并正常退出。

### 9.3 人工验收

- WASD 移动与鼠标瞄准互不干扰。
- 按住射击、弹匣耗尽、换弹和恢复射击连贯。
- 顶点命中和身体命中的反馈有明显区别。
- 角度数字、形变与实际结构状态一致。
- 720p 与 900p 下 HUD 不遮挡目标和角色。

## 10. 迁移顺序

### S0：实时结构模拟

新增 StructureState、StructureResolver 与 StructureSimulation，保留旧 BattleResolver。完成全部 Domain 测试。

### S1：射击沙盒

新增 ShooterSandbox、玩家移动瞄准、基础武器、弹丸池、静态三角靶和三个顶点命中区；在 S1 验收门通过前不切换主场景。

### S1 验收门（未通过）

自动构建、规则测试和无窗口烟测已通过，但实际窗口检查发现几何、视觉层级和可玩闭环不合格，因此不能视为 S1 完成。当前状态：

- project.godot 当前仍指向 shooter_sandbox.tscn，但该场景仅是待替换的技术靶场。
- 旧 battle.tscn 保留在原路径，作为 legacy 回归入口。
- 后续实现以 [S1_1_PLAYABLE_ROOM_DESIGN.md](./S1_1_PLAYABLE_ROOM_DESIGN.md) 为准。

### S2：一间完整战斗（已完成）

已加入几何卫兵、不稳定三角体、锐角猎手、双敌人弹幕、闪避、专注、房间封锁与清房奖励。实现细节见 [S2_2_ENEMY_ROSTER_DESIGN.md](./S2_2_ENEMY_ROSTER_DESIGN.md)。

### S3：构筑与六层塔

加入十二张升级卡、三选一、RunDirector、分支节点、精英和 Boss，完成短局闭环。

### S4：打磨

完成音效、形变、屏幕反馈、无障碍提示、性能压测和完整设计/代码 review。

## 11. 代码 Review 门槛

每个阶段完成后，在进入下一阶段前执行：

1. 对照本技术设计检查实现偏差，偏差若合理则先更新文档。
2. 审查规则正确性、重复命中、生命周期、信号解绑和池化重置。
3. 运行 dotnet build、dotnet test、Godot headless 导入与对应烟测。
4. 人工运行当前入口，检查输入、画面可读性和崩坏原因。
5. 自我修复 review 中发现的问题并重新执行全部相关测试。

未经明确要求，不推送远程分支、不发布构建。

## 12. 第一编码批次边界

获得许可后只实施 S0 与 S1，不同时开发完整爬塔：

- 允许：实时结构核心、测试、玩家移动瞄准、射击、换弹、弹丸池、静态三角靶、顶点/身体命中、自动泄压、崩坏反馈、沙盒 HUD。
- 不包含：敌人 AI、掉落卡牌、商店、地图、Boss、局外成长。

这样可以先回答最关键的问题：实时射击命中三角顶点并改变角度，是否清晰、顺手且有趣。
