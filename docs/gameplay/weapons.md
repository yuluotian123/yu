# 武器与行囊系统

主角当前仅使用大剑，初始物品和装备均只有大剑，第二个装备槽为空。左键触发大剑普攻，玩家不再绑定武器切换操作。人物设定和动作预览统一见[主角人物档案](../characters/protagonist.md)。

默认中段。按住 Shift 配合滚轮上、左键或滚轮下，分别选择上、中、下段。两次切段开始至少相隔 0.50 秒。[架势操作与练习木桩](combat-stances.md)记录了续招窗口和弹反判定。

| 架势 | 能力 ID | 技能图 |
| --- | --- | --- |
| 上段 | `greatsword_attack_high` | [上段重劈](../../assets/resources/weapons/greatsword_attack_high_timeline.tres) |
| 中段 | `greatsword_attack` | [中段重斩](../../assets/resources/weapons/greatsword_attack_timeline.tres) |
| 下段 | `greatsword_attack_low` | [下段贯刺](../../assets/resources/weapons/greatsword_attack_low_timeline.tres) |

普通左键起招。按住只会出第一击，两个续招窗口各需一次独立点击。三击分别造成 1、1、2 点伤害。错过窗口时角色完成当前一击的收势。各段的触点、曝光和分支见[九击动画清单](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_attack/manifest.json)。

## 资源与组件

- [大剑定义](../../assets/resources/weapons/greatsword.tres)引用攻击能力和动画配置。`WeaponDefinition` 为共享只读配置；`WeaponAnimationProfile` 保存 SpriteFrames、画布、脚底锚点和像素比例。
- `StanceMoveAnimations` 将各段映射为 `run_high/mid/low`；配置非空时必须覆盖全部架势且引用循环动画，留空则继续使用基础 `run`。`ActionFrames` 保存独立动作集，与基础、待机和过渡资源按装备实例合成。切换时同时更新 `idle` 和 `run` 的别名，再刷新一次播放。
- `WeaponEquipmentComponent3D : Component3D` 在动画组件初始化后、持久化注册前初始化。实例独立维护两个固定槽位、当前槽位、架势、换势动作和待切换请求；通用装备 API 保留，当前玩家只配置大剑。
- CharacterGraph 用一个注册节点引用武器配置，展开三套普攻；移动、跳跃和架势切换保留原来的输入与组件调用节点，架势切换不注册为能力。每个攻击技能图的 `AbilityInputNodeData` 监听 `player_attack`，排除 `player_stance_mid`，并用 `AbilityCurrentWeaponAttackCondition` 选择当前武器、当前已完成架势的技能。玩家不绑定武器切换和冲刺。
- `StancePrimaryAttacks` 为各段配置独立 AbilityResource，初始化及装备时一次授予；`CurrentPrimaryAttack` 按当前已完成的架势选择技能。未配置该映射的武器回退到 `PrimaryAttack`，映射非空时须覆盖全部架势。中段保留旧 ID `greatsword_attack` 兼容存档。
- 当前玩家通过一个 `CharacterRegisterAbilityNodeData` 的 `SourcePath` 引用大剑定义，统一注册其普攻；装备初始化的授予操作幂等，继续支持非玩家入口。`AttackFrames` 提供三套共九击。切换架势不重建能力实例或刷新冷却，攻击期间预输入的换势等待收招。
- 当前动画和显示规格以[主角人物档案](../characters/protagonist.md)及[大剑动画配置](../../assets/resources/weapons/greatsword_animation.tres)为准。

### 表现

三段移动共用移动物理，步幅和循环时长见[持剑移动参考](../art/greatsword-movement-references.md)。刀光与人物按同一技能时间轴采样。完整实机效果见[森林三连击与六向切段](../characters/media/protagonist/stance-v8-forest.mp4)。

换势仍由武器组件实际开始过渡时播放 [StanceEffectGraph](../../assets/resources/weapons/greatsword_stance_effect.tres)，其中 `AbilityParticleSceneAction` Timeline 片段控制周身粒子。这张图没有输入节点和 Ability 注册，不参与普攻的运行状态或冷却。

## 物品所有权与行囊

`InventoryComponent3D` 维护所有权、容量和格子位置，默认 12 格，以武器 ID 去重。`TryAddWeapon`、`Contains`、`Find` 提供物品接口；`GetCellIndex`、`GetWeaponAtCell`、`MoveWeaponToCell` 管理位置。背包窗口、右下角按钮与 B 键入口已移除，组件本身不创建界面或修改输入锁。

`EquipWeapon` / `UnequipSlot` / `RequestNextWeapon` 负责通用装备操作。装备和卸下不改变所有权，最后一把武器不能卸下。仅有一个已装备槽位时，`RequestNextWeapon` 返回 `false`。

`StandaloneModuleDriver` 在 F6 直接运行关卡时推进模块；正常入口已有 RootModule 时不重复更新。

## 存档恢复

角色分区格式第 5 版保存 `inventory.weapon_ids`、可选的 `inventory.positions`、`equipment.equipped_weapon_id` 、`equipment.slots` 和可选的 `equipment.stance`。装备使用 `loadout_version = 1`，`null` 表示空槽。先恢复所有权及格子位置，再恢复装备和外观，最后恢复能力冷却；不保存待切换请求或进行中的动作。

读取旧存档时，只恢复当前场景 `StartingWeapons` 和装备目录中可用的武器。旧档中的太刀会被忽略；若过滤后没有武器或有效装备，回退到当前初始大剑。不存在的格子位置按顺序分配，重复或越界位置放到空格。格式第 1–4 版继续兼容；旧 `attack` 冷却迁移为 `greatsword_attack`，已有坐标迁移保持不变，不修改传入的原始存档对象。

## 验证

运行[武器与架势验证场景](../../scripts/tools/gameplay/validate_weapon_stances.tscn)，覆盖单击、续招、移动锁释放、换势排队、存取和角色实例隔离。附加 `-- --training-check` 检查触点、伤害与弹反。完整存档格式见[存档系统](saves.md)。
