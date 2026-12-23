# 大剑连段与练习木桩

## 背剑与取剑

默认斜背裸剑。R 取下进入低手拖剑，左键起手。取剑和背回期间锁定移动与攻击。空中按 R 排队到落地。拖剑、中段、下段时按 R 都能背回。中段背回用时 505 毫秒。背剑、取剑、背回没有格挡判定。

[取剑](../characters/media/protagonist/greatsword-draw-review.html#draw?frame=0&from=1&to=39&play=0&v=0171ff68ba)共 39 帧，[拖剑背回](../characters/media/protagonist/greatsword-draw-review.html#stow?frame=0&from=1&to=25&play=0&v=0171ff68ba)共 25 帧，各 996 毫秒。取剑从背后提过头顶再放低，835 毫秒标记擦地。中段背回 15 帧、505 毫秒，下段背回 19 帧、778 毫秒。吸气起手沿用当前待机画。背剑走路取 12 张完整步态，376 毫秒一轮。

## 上挑后的扛肩中段

从拖剑上挑后停手，角色进入中段，解除攻击中的移动与跳跃限制。中段会一直保持，存读档也保留该架势。原地呼吸每轮 2.375 秒。中段跑跳时手在脸侧，剑保持在肩上。背剑、低手拖剑与下段提剑也各自有跑步和五段跳跃，停步或落地都保留架势。背剑待机和跑跳时双手自然下垂。

上挑中预先按下左键可直接连到下砸。错过预输入窗口也可以等到站稳，随时再按左键下砸。两种起手的普通下砸共用同一段技能时间轴。停手后回到中段，下一次点击仍出普通下砸。若在续击窗口内再按一次左键，则接飞身下砸并回到拖剑。中段待机没有自动格挡，按 R 可以直接背回。[连招流程图](../characters/media/protagonist/greatsword-draw-review.html#flow) · [在回放里试按左键或 R](../characters/media/protagonist/greatsword-draw-review.html#delay)

| 动作 | 触点 | 左键续击窗口 | 无阻挡时前移 | 未续击 |
| --- | --- | --- | --- | --- |
| 擦地上挑 | 686 毫秒 | 576–1324 毫秒预输入 | 0.14 米 | 保持中段，随时可接下砸 |
| 提膝下砸 | 765 毫秒 | 627–1050 毫秒 | 0.12 米 | 700 毫秒起身回到中段 |
| 飞身下砸 | 1170 毫秒 | 无 | 0.62 米 | 落脚卸力后回拖 |

每一击独立计时。第二击在 390 毫秒进入高举蓄力，627 毫秒开始下砸和前移，同时开放左键续击。前移到第 825 毫秒结束。[普通下砸和回手](../characters/media/protagonist/greatsword-draw-review.html#stop2?frame=27&from=28&to=67&play=0&v=0171ff68ba)共 1750 毫秒。[飞身重劈](../characters/media/protagonist/greatsword-draw-review.html#attack_jump?frame=0&from=1&to=50&play=0&v=0171ff68ba)共 50 帧，沿用普通下砸的最后一帧 D22。双手引剑至肩后蓄力，820 毫秒开始前移，857 毫秒双脚离地，身体低扑，997 毫秒到达最高点。1170 毫秒剑尖触地并触发一次伤害，1245 毫秒靴子落地。1446 毫秒开始抽剑，2100 毫秒接回拖剑待机。[从中段接飞身](../characters/media/protagonist/greatsword-draw-review.html#mid_double?frame=61&from=62&to=111&play=0&v=0171ff68ba)共用这段动作。离地高度由动作帧表现，技能只推动角色水平前移。

## 普通下砸触地时按住右键

[上挑直接续击](../characters/media/protagonist/greatsword-draw-review.html#branch)和[中段起手](../characters/media/protagonist/greatsword-draw-review.html#mid_low)都在普通下砸的第 765 毫秒采样右键。提前松开或触地后才按下都不会派生。右键优先于左键续击。若触地前已排队背剑，则收招后背回。进入派生后从零重新计时。

| 时间 | 动作和判定 |
| --- | --- |
| 208 至 362 毫秒，结束时刻除外 | 架挡和下戳同帧开始。只挡一次正面来击，背后攻击不消耗窗口。 |
| 362 至 488 毫秒 | 保持下压方向，剑尖接地。 |
| 509 毫秒 | 插地的同一张画查询一次近身接触，前伸参数为 0.48 米。每个命中目标受到 1 点伤害，同一目标的多个碰撞区只计一次。 |
| 653 至 1047 毫秒 | 松手、前移、越过剑身、反手回握。799 至 966 毫秒前移。 |
| 1195 至 1558 毫秒 | 拔起大剑，回到下段。下段保留跑跳，左键无攻击，按 R 收刀回背剑。 |

插地到拔起前的 25 张画共享一个落点。动画配置的 `GroundContactTracks` 记录每帧横向位移和接地权重，渲染时按实际位移、镜像及缩放补偿，拔起时解除。取消技能会结束本次短挡、前移与接地补偿。

## 左右位移与复测

左右共用同一套图集，左右边距对称。大剑激活时按同一物理步的方向输入确定朝向，清除移动惯性并保留竖向速度。平地、无障碍、物理频率 60 Hz 时，从静止按住 A 或 D 一秒移动约 1.905 米，松开后减速约 0.075 米。无阻挡时普通三连合计 0.88 米，从中段直接接下砸和飞身合计 0.74 米，前两击接派生合计约 0.781 米。朝左取负，朝右取正。墙体会限制实际距离。

[插剑选段](../characters/media/protagonist/greatsword-draw-review.html#branch?frame=127&from=128&to=182&play=0&v=0171ff68ba)从第 128 帧到第 182 帧，共 55 帧。下段待机不自动接招。试按 R 可从当前呼吸帧收刀，选择[派生后背回](../characters/media/protagonist/greatsword-draw-review.html#store)可直接看完整衔接。

[跳跃验证场景](../../assets/scenes/tests/protagonist_jump.tscn)在 60 Hz 检查四种架势的原地跳和跑动跳，逐段核对实际精灵、24 次曝光、落地后待机或移动的架势。另查短按、跳跃中排队取剑和控制锁。[旧版四架势跳跃实测](../characters/media/protagonist/greatsword-draw-locomotion-game.mp4)

[连段验证场景](../../assets/scenes/tests/draw_combo.tscn)检查中段连续两轮呼吸、延时接招、存读档、跳跃、直接与排队背回，以及触点、短挡、命中去重、请求优先级及取消。用同一场景追加 `-- --motion-check` 检查 36 组左右镜像动作，包含两种起手的普通下砸、飞身下砸和下段派生。村庄出生点右侧的木桩显示命中与剩余耐久。普通三击分别造成 1、1、2 点伤害。

2026-12-17 用新图集在 16、60、120 FPS 分别复测了 36 组位移和 228 个待机起手样本。原画尺寸与村庄缩放各 143 组镜像的水平包围框中心偏移均为 0 像素。村庄录像中，两种朝向从插地到拔起前的接地锚点保持不动，剑身中心的估计位置全程相差不到 1 个原画像素。[实测记录](../../assets/resources/sprites/amber_fox_style_v2/greatsword_draw/checks.json)包括逐项位移与录像中的姿势切换。

[逐帧回放](../characters/media/protagonist/greatsword-draw-review.html) · [动作时点](../../assets/resources/sprites/amber_fox_style_v2/greatsword_draw/manifest.json) · [两条连段](../characters/media/protagonist/greatsword-draw-combo.mp4) · [实机录像](../characters/media/protagonist/greatsword-draw-forest.mp4) · [技能图](../../assets/resources/weapons/greatsword_draw_timeline.tres)

<details>
<summary>旧版三段操作、弹反和录制说明，供历史资源比对</summary>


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

</details>
