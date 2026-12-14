# 主角人物档案

2026-12-14 更新。主角的人设、动作和新需求统一在本页维护。

## 人设

![上、中、下段设定](media/protagonist/greatsword-stances.png)

| 项目 | 当前设定 |
| --- | --- |
| 定位 | 暂称“狐耳剑士”；玩家操控的兽耳少女，当前外观为狐耳 |
| 性格 | 元气可爱，训练有素；平时轻快，出手时专注，收势后恢复放松 |
| 武器能力 | 人设上熟练使用各种武器；目前游戏可玩武器仍只有大剑 |
| 外观 | 琥珀色眼睛、金色短发与单侧马尾、棕色耳尖；单条金黄尾巴，末端奶油色 |
| 服装 | 暖黄短披肩、奶油色长袖旅行装、棕色腰带和腿部服装、黄边靴；腰包统一在画面右侧 |
| 表情 | 三段待机都能看见两只琥珀色眼睛，侧过脸时远眼略窄，嘴角轻轻上扬 |
| 大剑 | 灰蓝剑面、浅色刃缘与中脊、金色直护手、棕色剑柄；三段采用同一武器母版 |
| 画风 | 连贯的大像素色块、少量明确明暗；不加连续黑描边，不用整图减色修视频 |
| 头顶 | 头发连成整块并遮住耳根下缘，耳旁不加碎发或深色竖块 |
| 剧情 | 年龄、身世和人物关系尚未确定 |

游戏里的主角使用 Sprite 序列帧，默认持大剑进入中段待机。

## 动作

主角默认中段。**跳跃只展示完整动作。** 下表的九个攻击 APNG 各自从起手播放到收势。实机按输入时的待机帧起手，续招时从分支点接入下一击。

| 动作 | 预览 | 动作相关信息 |
| --- | --- | --- |
| 三段待机 | [上段](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/high/idle.apng) · [中段](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/mid/idle.apng) · [下段](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/low/idle.apng) | 每种架势均为 38 帧，以 24 fps 循环，每轮约 1.583 秒。 |
| 上段重劈 | [一击](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_attack/high_1/attack.apng) · [二击](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_attack/high_2/attack.apng) · [三击](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_attack/high_3/attack.apng) | 每击含收势分别为 1.908、1.397、1.903 秒。 |
| 中段重斩 | [一击](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_attack/mid_1/attack.apng) · [二击](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_attack/mid_2/attack.apng) · [三击](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_attack/mid_3/attack.apng) | 每击含收势分别为 1.675、1.114、1.993 秒。 |
| 下段贯刺 | [一击](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_attack/low_1/attack.apng) · [二击](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_attack/low_2/attack.apng) · [三击](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_attack/low_3/attack.apng) | 每击含收势分别为 1.374、1.296、1.786 秒。 |
| 架势过渡 | [上→中](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_transition/high-mid/transition.apng) · [中→上](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_transition/high-mid/return.apng) · [中→下](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_transition/mid-low/transition.apng) · [下→中](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_transition/mid-low/return.apng) · [上→下](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_transition/high-low/transition.apng) · [下→上](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_transition/high-low/return.apng) | 上中互换约 296 毫秒，切入下段 480 毫秒，从下段切出 400 毫秒。第 5–11 帧可弹反（从 0 起算）。 |
| 三段移动 | ![上、中、下段持剑移动](media/protagonist/greatsword-stance-low-speed-v13.gif) | 保留已确认的全部人物和剑像素，下段步频提高约 27%。上、中段循环各 36 帧 / 1 秒，起步各 12 帧 / 0.333 秒，下段 34 帧 / 1.1 秒。 |
| 三段完整跳跃 | ![上、中、下段行走衔接完整跳跃](media/protagonist/greatsword-stance-jumps-runtime-v2.gif) | 从各自行走姿势迈步蹬地，腾空收腿，保持持剑架势<br>80 毫秒预备，200 毫秒落地缓冲，移动中直接接回行走循环 |
| 受击 | ![主角受击](media/protagonist/greatsword-hurt.gif) | 8 帧 · 20 fps · 0.4 秒<br>已有素材，当前玩家图未接入 |
| 倒地 | ![主角倒地](media/protagonist/greatsword-death.gif) | 16 帧 · 24 fps · 0.667 秒<br>已有素材，当前玩家图未接入 |

### 动作相关信息

**unified-v8 实机对照**　[三段待机](media/protagonist/stance-v8-idles.mp4) · [头部对照](media/protagonist/stance-v8-heads.png) · [动作细节，四分之一速](media/protagonist/stance-v8-detail.mp4) · [森林三连击与六向切段，原速 60 fps](media/protagonist/stance-v8-forest.mp4)

沿用中、下段待机的眼形、脸颊和发色，调整上段待机的耳根、鬓发、眼睑和下巴。上段的呼吸、抬手和脚位保持原有节奏。转到侧面时远眼逐渐被刘海挡住，俯身后仍能看清近眼与下颌。进出上段的四组切段同步更新。

中段第三击补足转身时的剑身暗面和护手。下段贯刺后补齐两手、袖口与剑柄的衔接。收剑时，空出的手在剑身接近竖直时开始离柄，经过腰侧再摊开。三次攻击各自的收势都保留原来的回架时点。

慢放左列为 v7，右列为 v8。上排朝右，下排朝左。最后一段按回到待机的时刻对齐，分别展示一击停手和两击停手。原速录像依次播放上、中、下段三连击，15 秒处开始六向切段。两个朝向均为森林场景独立录制。朝左攻击时，测试场景将木桩移到角色另一侧，避开前景灌木。

#### 待机与移动

| 架势 | 当前待机 APNG | 姿势说明 |
| --- | --- | --- |
| 上段 | ![上段双手高举](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/high/idle.apng) | 双手握剑举过头顶，剑尖朝后上方。 |
| 中段 | ![中段单手扛剑](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/mid/idle.apng) | 单手把剑扛在肩上，另一只手向后展开，保持平衡。 |
| 下段 | ![下段低架](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/low/idle.apng) | 腰胯压低，前膝打开，剑尖拖在角色身后。 |

三段待机均为 320×384，脚底锚点为 (160,347)。胸肩和握剑手随呼吸起落，尾巴随后摆回。每段可从 38 张待机画中的任意一张起手。上、下段在待机第 10 至 28 帧起手时另选尾巴过渡画，帧号从 0 开始。

持剑移动 v13 共 130 帧。上段的手臂、双手和剑随肩部整体起伏。上、中段起步后直接接循环，下段沿用原来的 34 帧，将循环从 1.4 秒缩短到 1.1 秒。[移动参考与制作记录](../art/greatsword-movement-references.md)

![Godot 实际渲染的三段持剑移动](media/protagonist/greatsword-stance-low-speed-runtime-v13.gif)

三段跳跃从各自行走的前后脚姿势起步，腾空时收腿。上、中段各 30 帧，下段 28 帧，完整美术时序均为 0.780 秒。落地时持续移动会直接接回行走循环，停止移动则回到对应待机。[跳跃时序与验证](../art/protagonist-jump.md)

#### 三连击与换势

**上段三连招**　三击分别有 49、36、48 帧。从各击起手计算，第一击在 440 毫秒触地（F12），第二击在 313 毫秒命中（F09），终结砸地在 421 毫秒触地（F11）。角色在对应触点完成 0.20、0.10、0.08 米前移。第一击可在 560–1130 毫秒内再次按下左键，第二击的续招窗口为 343–556 毫秒。错过窗口时沿当前动作收剑回架。[逐帧曝光与分支](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_attack/manifest.json)

**中段重斩**　三击分别有 32、19、35 帧，在起手后 390、405、618 毫秒命中（F07、F07、F11）。前两击的续招窗口分别为 390–735、405–710 毫秒。角色依次前移 0.14、0.12、0.18 米。

**下段贯刺**　三击分别有 27、24、29 帧，在起手后 457、367、613 毫秒命中（F10、F07、F11）。前两击的续招窗口分别为 457–687、367–607 毫秒。角色依次前移 0.18、0.18、0.24 米。狐尾随前冲上扬，三击的额外摆幅依次为 45°、52.3°、58.5°，随后接入续招或收势。

普通左键起招。每个续招窗口需要一次独立点击，持续按住只出第一击。完整三连击会把练习木桩的耐久从 5 依次降至 4、3、1。[练习木桩与弹反](../gameplay/combat-stances.md)

按住 Shift 配合滚轮上、左键、滚轮下，分别选择上、中、下段。两次换势开始至少相隔 0.50 秒。攻击后摇时可以预输入，完整回架后再换势。六个方向共 120 帧，首尾对齐各自待机。每个方向有两组呼吸衔接，每组两帧。

三段待机、九击和六向换势统一采用上段待机的调色板。应用角色缩放前，每像素对应 0.0035776 米。

**武器攻击特效**　上段三击使用独立网格绘制暖白金刀光。刀光与人物按同一技能时间轴采样，随朝向镜像，最后一击在触地点亮起星芒。中段的斜环分前后两层，后半环从人物身后掠过。下段使用左右对称的 768×384 特效画布，突刺时出现锥形气浪、音爆环和十字星芒。换势继续使用周身粒子。

![森林实际镜头中的换势外置粒子](media/protagonist/greatsword-stance-particles-forest-v2.gif)

外置 CPUParticles3D 通过深度匹配保留粒子亮芯。遮挡、调色与泛光仍然生效。预览采用 Forward+ 森林镜头，按固定 60 fps 录制。[像素后处理](../rendering/relink-post.md)

**脚下接触阴影**　`CharacterContactShadowComponent3D` 用向下射线将 Decal 贴合地面，排除自身碰撞体。站立时尺寸约为 1.1×0.72 米，强度 0.65。离地后阴影扩大并淡出，达到 1.8 米或下方无地面时隐藏。角色转向时阴影保持原朝向。

![当前森林镜头的角色接触阴影](media/protagonist/contact-shadow.png)

<details>
<summary>当前制作资源</summary>

| 架势 | 可编辑动画 | 无损预览 |
| --- | --- | --- |
| 上段 | [Aseprite](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/high/sources/idle.aseprite) | [APNG](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/high/idle.apng) |
| 中段 | [Aseprite](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/mid/sources/idle.aseprite) | [APNG](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/mid/idle.apng) |
| 下段 | [Aseprite](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/low/sources/idle.aseprite) | [APNG](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/low/idle.apng) |

- [主角原画](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/sources/maincharacter-optimized-v2.png) · [大剑配置](../../assets/resources/weapons/greatsword_animation.tres) · [基础备用动作](../../assets/resources/sprites/amber_fox_style_v2/greatsword_v4/sprite_frames.tres)
- [待机清单](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_idle/manifest.json) · [片段表](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_idle/clips.json) · [待机资源](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_idle/sprite_frames.tres) · [导入检查](../../scripts/tools/art/validate_protagonist_idle.gd)
- [六向换势与呼吸衔接](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_transition/manifest.json) · [换势检查](../../scripts/tools/art/validate_stance_transitions.gd)
- [九击曝光、分支与源稿路径](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_attack/manifest.json) · [攻击检查](../../scripts/tools/art/validate_stance_attacks.gd)
- [移动帧映射](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_movement/manifest.json) · [制作配置](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_movement/production.json) · [视觉复核](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_movement/visual-review.json) · [移动检查](../../scripts/tools/art/validate_stance_movement.gd)
- [跳跃帧映射](../../assets/resources/sprites/amber_fox_style_v2/greatsword_jump/manifest.json) · [制作配置](../../assets/resources/sprites/amber_fox_style_v2/greatsword_jump/production.json) · [视觉复核](../../assets/resources/sprites/amber_fox_style_v2/greatsword_jump/visual-review.json) · [跳跃检查](../../scripts/tools/art/validate_stance_jumps.gd)

基础备用动作为 256×256，脚底锚点为 (128,219)。现用攻击与跳跃均为 512×384，脚底锚点为 (256,347)，与待机、移动及过渡按脚底对齐。

</details>

### 新需求与状态

- **暂缓，保留原始需求**　“按 idle 的人设重新生成跑步动画，这次跑步时步幅别那么大，偏慢跑”，随后“算了，你先别生成”。四向朝向保留斜向移动的方案也暂缓。
- **尚未接入**　受击与倒地动作。年龄、身世和人物关系尚未确定。
- **仍需跟踪**　移动 v11 的退出访问异常尚未确认修复。保存崩溃的已完成修复与另一原生文档扫描异常见[排查记录](../tools/godot-save-crash-2026-11-08.md)。

允许离线将骨骼动画转为序列帧。后续修改动作时同步本页预览和参数，保留未处理的原始需求。

### 改动记录

| 日期 | 改动 |
| --- | --- |
| 2026-12-14 | unified-v8 调整 38 帧上段待机、24 帧切段和 195 帧攻击。统一上段头部造型，补画转脸、剑身、手腕和下段松手。森林中验证两个朝向的六向切段和 12 组攻击，保留命中、续招和回架时点。 |
| 2026-12-14 | 清理旧版单段攻击、待机参考和历史预览。保留源稿、逐帧清单、当前实机对照与校验入口。 |
| 2026-12-12 至 13 | 接入三段三连击，统一待机、换势和回架姿势，补齐左右朝向的起手衔接与刀光。 |
| 2026-11-15 | 跳跃 v2 改从行走姿势起步，移动中落地直接接回行走循环。 |
| 2026-11-09 | 移动 v13 保留上段握剑修正，下段步行循环缩短到 1.1 秒。 |
