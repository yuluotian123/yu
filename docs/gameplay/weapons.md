# 武器与行囊系统

主角初始斜背大剑，第二装备槽为空。R 取剑或背回，左键起招和续击，第二击触地时按住右键进入下段派生。旧 Shift 组合键已停用。详见[操作与时序](combat-stances.md)和[主角动作预览](../characters/protagonist.md)。

## 资源与组件

- [大剑定义](../../assets/resources/weapons/greatsword.tres)使用 `rest`、`ready` 和 `special`。装备组件只接受背剑与拖剑之间的切换，以及下段背回。下段由技能分支完成事件或已保存的状态恢复。旧存档的 high、mid、low 回退到背剑。
- 玩家图注册大剑的[普攻](../../assets/resources/weapons/greatsword_draw_attack.tres)，装备组件授予同一能力。攻击实例在取放剑时保持不变。其他武器可继续用 `StancePrimaryAttacks` 配置多套技能。
- [动画配置](../../assets/resources/weapons/greatsword_draw_animation.tres)按装备实例组合备用帧和大剑动作集。装备组件同步待机、移动、跳跃和首击的动画别名。当前帧的像素尺寸、脚底锚点和图集边距共同决定角色及地面阴影的位置。取放剑和上挑根据当前待机呼吸阶段选择起手帧。派生越剑期间，接地补偿使剑身留在场景内的同一位置。
- 取剑和背回没有格挡。下段派生的 `AbilityGuardWindowAction` 开启一次正面短挡，插地由同一技能图单独查询接触。火星与刀光留给技能特效。

## 物品所有权与行囊

`InventoryComponent3D` 维护所有权、容量和格子位置，默认 12 格，以武器 ID 去重。`TryAddWeapon`、`Contains`、`Find` 提供物品接口；`GetCellIndex`、`GetWeaponAtCell`、`MoveWeaponToCell` 管理位置。背包窗口、右下角按钮与 B 键入口已移除，组件本身不创建界面或修改输入锁。

`EquipWeapon` / `UnequipSlot` / `RequestNextWeapon` 负责通用装备操作。装备和卸下不改变所有权，最后一把武器不能卸下。仅有一个已装备槽位时，`RequestNextWeapon` 返回 `false`。

`StandaloneModuleDriver` 在 F6 直接运行关卡时推进模块；正常入口已有 RootModule 时不重复更新。

## 存档恢复

角色分区格式第 5 版保存 `inventory.weapon_ids`、可选的 `inventory.positions`、`equipment.equipped_weapon_id` 、`equipment.slots` 和可选的 `equipment.stance`。装备使用 `loadout_version = 1`，`null` 表示空槽。先恢复所有权及格子位置，再恢复装备和外观，最后恢复能力冷却；不保存待切换请求或进行中的动作。

读取旧存档时，只恢复当前场景 `StartingWeapons` 和装备目录中可用的武器。旧档中的太刀会被忽略；若过滤后没有武器或有效装备，回退到当前初始大剑。不存在的格子位置按顺序分配，重复或越界位置放到空格。格式第 1–4 版继续兼容；旧 `attack` 冷却迁移为 `greatsword_attack`，已有坐标迁移保持不变，不修改传入的原始存档对象。

## 验证

[连段验证](../../assets/scenes/tests/draw_combo.tscn)检查按键、触点采样、格挡消耗、多目标插地、收势、派生优先级和旧存档回退。追加 `-- --motion-check` 验证左右位移和反向起手。[跳跃验证](../../assets/scenes/tests/protagonist_jump.tscn)检查三种姿态下的移动、落地和空中排队取剑。存档格式见[存档系统](saves.md)。
