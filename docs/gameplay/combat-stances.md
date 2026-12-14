# 大剑三段战斗与练习木桩

2026-12-14 更新。进入森林村庄后，沿出生点右侧走约 1.54 米，可以看到带圆靶和横臂的练习木桩。靠近并面向木桩，按普通左键即可用当前架势攻击。桩顶会显示命中架势、剩余耐久和本次练习计数。

![主角在森林入口以中段横砍命中木桩，剩余耐久 4/5](../characters/media/protagonist/forest-training-dummy.png)

## 操作

| 输入 | 动作 |
| --- | --- |
| 普通左键 | 起招，在续招窗口内再次按下可接下一击 |
| Shift + 滚轮上 | 选择上段 |
| Shift + 左键 | 选择中段 |
| Shift + 滚轮下 | 选择下段 |

默认中段。木桩在近身时会显示“木桩蓄势”，随后横臂扫过。在横臂到达时切到任意另一架势，成功时显示“弹反成功”，错过显示“漏防”。桩顶累计命中、弹反和漏防次数。木桩有 5 点耐久，三击依次扣 1、1、2 点，归零后约 1.1 秒复位。练习横扫每次扣主角 1 点生命，最低保留 1 点。

## 普攻与回架

每种架势都有三击。每一击从起手开始计时，碰撞只在该击触点查询一次。三种架势的前移都会受到墙体阻挡。

| 架势 | 三击触点（毫秒） | 第一击续招窗口（毫秒） | 第二击续招窗口（毫秒） | 三击前移（米） |
| --- | --- | --- | --- | --- |
| 上段 | 440、313、421 | 560–1130 | 343–556 | 0.20、0.10、0.08 |
| 中段重斩 | 390、405、618 | 390–735 | 405–710 | 0.14、0.12、0.18 |
| 下段贯刺 | 457、367、613 | 457–687 | 367–607 | 0.18、0.18、0.24 |

持续按住只会打出第一击。窗口开启前的点击不会续招。错过窗口时，当前动作沿原进度收势。攻击期间可预输入换势，完整收势结束且落地后才开始过渡。[逐帧曝光与分支](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_attack/manifest.json)

## 切段与弹反

上、中段互换各 16 帧，以 54 fps 播放，约 296 毫秒。切入下段各 24 帧，从下段切出各 20 帧，均以 50 fps 播放，分别为 480 和 400 毫秒。每个方向都在第 5–11 帧允许弹反，从 0 起算。每次切段最多成功一次。待机时切段从当前呼吸帧起步。

在森林实机中用中段命中后，按 Shift 加滚轮上切到上段，横臂经过时桩顶显示“弹反成功”。[森林弹反实机截图](../characters/media/protagonist/forest-training-parry.png)

两次切段开始之间至少间隔 0.50 秒。当前过渡结束后提交目标架势，连续预输入只保留最后一个目标。地面换势期间短暂锁定移动与普攻，空中输入等落地。换势开始时播放既有周身金色粒子。读档直接恢复最后完成的架势，旧存档缺少该字段时回到默认中段。

[森林实机录像](../characters/media/protagonist/stance-v8-forest.mp4)的前 15 秒展示三种架势的连击，随后依次展示六向换势。

## 资源与接入

- 大剑定义配置三段普攻、六个过渡、切换间隔与弹反帧范围。武器组件读取正在播放的过渡名及帧号，以实际画面判定弹反。[大剑配置](../../assets/resources/weapons/greatsword.tres) · [武器组件](../../scripts/gamelogic/weapons/WeaponEquipmentComponent3D.cs)
- 每段攻击使用自己的技能 Timeline。触点标记以技能时钟执行，沿角色朝向查询受击区域，同一目标在一次标记内结算一次。主角和木桩均有受击区，能接收同一种近战触点。[近战触点](../../scripts/gamelogic/abilities/actions/AbilityMeleeContactAction.cs) · [受击与生命组件](../../scripts/gamelogic/weapons/CombatTargetComponent3D.cs)
- 木桩有实体底座、独立受击区及近身感应区。正式森林关卡和独立白盒均放置同一场景，横臂预备时长可在组件上调节。[木桩场景](../../assets/scenes/levels/training_dummy.tscn) · [森林关卡](../../assets/scenes/levels/forest_town_level.tscn) · [木桩组件](../../scripts/gamelogic/weapons/TrainingDummyComponent3D.cs)
- 攻击画布 512×384、脚底锚点 (256,347)。待机与切段画布 320×384、脚底锚点 (160,347)。六条过渡衔接双手高举、单手扛剑与低架，每条都有可编辑的 Aseprite 文件与首尾对齐的透明序列帧。[攻击帧资源](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_attack/sprite_frames.tres) · [六向帧清单](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_transition/manifest.json) · [主角动作](../characters/protagonist.md)

## 验证

构建 C# 后运行武器集成场景，覆盖输入、完整后摇、切段间隔、碰墙、朝向、空中排队、存取与实例隔离。同场景加 `-- --training-check` 可验证三招命中、背向落空、六向弹反窗口边界、一次一判，以及木桩实际横扫的成功和漏防。运行 `-- --attack-capture` 可录制三招，再加 `--left-facing` 录制左向。[武器集成场景](../../scripts/tools/gameplay/validate_weapon_stances.tscn)

以 Vulkan Forward+ 和 `--fixed-fps 60` 运行集成场景，在 `--` 后加 `--forest-high-combo-capture`、`--forest-mid-combo-capture` 或 `--forest-low-combo-capture`，可分别录下三次独立点击和木桩反馈。每次录制会把 PNG 和 `runtime.csv` 写入 `.godot/animation-overhaul-v2/` 下对应版本的录制目录。`--forest-idles-capture` 用于三段待机。

素材核验逐像素对照 299 张攻击帧及 120 张切段帧，检查导入帧率、单次播放和首尾姿势。左右实机录制另行检查动画时钟及上段触地后的物理位置。[攻击检查](../../scripts/tools/art/validate_stance_attacks.gd) · [切段检查](../../scripts/tools/art/validate_stance_transitions.gd)
