# 主角人物档案

2026-12-12 更新。主角的人设、动作和新需求统一在本页维护。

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

**工程约定：跳跃只展示完整动作。** 三段待机、持剑移动、三种架势各自的三连招、六向换势和三段独立跳跃已接入游戏，默认中段。跳跃基于各自行走姿势制作，保持持剑架势，起落节奏一致，移动中落地直接接回行走循环。旧 idle 动画条目已移除。

<!-- BEGIN GENERATED ACTIONS -->

| 动作 | 预览 | 动作相关信息 |
| --- | --- | --- |
| 三段待机 | [上段](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/high/idle.apng) · [中段](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/mid/idle.apng) · [下段](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/low/idle.apng) | 每种架势均为 38 帧，以 24 fps 循环，每轮约 1.583 秒。 |
| 上段 | [一击](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_attack/high_1/attack.apng) · [二击](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_attack/high_2/attack.apng) · [三击](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_attack/high_3/attack.apng) | 每击含收势分别为 1.908、1.397、1.903 秒。 |
| 中段重斩 | [一击](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_attack/mid_1/attack.apng) · [二击](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_attack/mid_2/attack.apng) · [三击](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_attack/mid_3/attack.apng) | 每击含收势分别为 1.675、1.114、1.993 秒。 |
| 下段贯刺 | [一击](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_attack/low_1/attack.apng) · [二击](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_attack/low_2/attack.apng) · [三击](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_attack/low_3/attack.apng) | 每击含收势分别为 1.374、1.296、1.786 秒。 |
| 架势过渡 | [上→中](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_transition/high-mid/transition.apng) · [中→上](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_transition/high-mid/return.apng) · [中→下](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_transition/mid-low/transition.apng) · [下→中](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_transition/mid-low/return.apng) · [上→下](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_transition/high-low/transition.apng) · [下→上](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_transition/high-low/return.apng) | 六个方向各 16 帧，60 fps，0.27 秒。第 5–11 帧可弹反（从 0 起算）。 |
| 三段移动 | ![上、中、下段持剑移动](media/protagonist/greatsword-stance-low-speed-v13.gif) | 保留已确认的全部人物和剑像素，下段步频提高约 27%。上、中段循环各 36 帧 / 1 秒，起步各 12 帧 / 0.333 秒；下段 34 帧 / 1.1 秒。 |
| 三段完整跳跃 | ![上、中、下段行走衔接完整跳跃](media/protagonist/greatsword-stance-jumps-runtime-v2.gif) | 从各自行走姿势迈步蹬地，腾空收腿；保持持剑架势<br>80 毫秒预备，200 毫秒落地缓冲；移动中直接接回行走循环 |
| 受击 | ![主角受击](media/protagonist/greatsword-hurt.gif) | 8 帧 · 20 fps · 0.4 秒<br>已有素材，当前玩家图未接入 |
| 倒地 | ![主角倒地](media/protagonist/greatsword-death.gif) | 16 帧 · 24 fps · 0.667 秒<br>已有素材，当前玩家图未接入 |

<!-- END GENERATED ACTIONS -->

上表的九个攻击 APNG 分别展示每击从起手到收势的完整动作，不含独立刀光。旧版人体复核查看器提供原尺寸剪影、左右镜像、相邻三帧和足部标记。[历史逐帧查看器](../art/protagonist-anatomy-frames.html#attack_high/15/full) · [旧版人体检查记录](../art/protagonist-anatomy-review.md)

### 动作相关信息

| 架势 | 当前待机 APNG | 姿势说明 |
| --- | --- | --- |
| 上段 | ![上段后肩架](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/high/idle.apng) | 侧身收剑到后肩，护手位于面部左侧，剑尖朝斜上。 |
| 中段 | ![中段平架](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/mid/idle.apng) | 剑架在胸前，刃面略向上，双肘留出转身回扫的空间。 |
| 下段 | ![下段低架](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/low/idle.apng) | 腰胯压低，前膝打开，剑尖拖在角色身后。 |

- **待机画风**　三张全身稿共用一套金黄与赭色的大色块。刘海保留整片亮面，奶油色的尾尖和披肩的外沿在游戏尺寸下也能辨认。低跟短靴从侧面画出后跟、足弓和朝前的鞋尖。
- **待机节奏**　胸肩和握剑手随呼吸起落，尾巴随后摆回。三段待机均以 24 fps 循环，画布为 320×384，脚底锚点为 (160,347)。中立待机保存在美术参考目录。
- **持剑移动**：当前 v13 沿用 v12 的全部人物和剑像素，将下段循环从 1.4 秒缩短到 1.1 秒，步频提高约 27%。上段双手握在连续剑柄上，前后臂的袖口与手腕相连；采用已确认待机的剑刃和护手，随双手及肩部整体起伏。局部握剑基准由 imagegen 修正，再由 Aseprite 应用到原 ComfyUI 序列。上、中段循环各 36 帧 / 36 fps / 1 秒，起步各 12 帧 / 0.333 秒；下段 34 帧 / 30.909091 fps / 1.1 秒。

![Godot 实际渲染：加快下段脚步](media/protagonist/greatsword-stance-low-speed-runtime-v13.gif)

共 130 帧。上段 48 帧已逐帧检查双手、袖口、握柄和肩部衔接；腰胯、腿脚从 y=245 起与 v11 逐像素一致，五官局部也未变化。中、下段及中段起步 PNG 与 v11 逐文件一致。上段原视频对比保留有意修改造成的颜色差异，另有修补层和未修改区域的精确核验。该版本仍是序列帧，握剑部分作为一组稳定形状运动，没有增加独立肘关节动画。

v12 已通过构建和完整武器/架势玩法检查。v13 只调整下段播放时间，已核对全部 130 张交付帧及图集与 v12 一致，并完成 Godot 导入帧率、像素检查和实际录制。步频调整时未重复构建与完整玩法检查；本次接入三段攻击后已重新通过构建及完整检查。v11 的退出访问异常尚未确认修复。检查摘要见[视觉复核记录](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_movement/visual-review.json)。

**上段三连招**　三击分别有 49、36、48 帧。从各击起手计算，第一击在 440 毫秒触地（F12），第二击在 313 毫秒命中（F09），终结砸地在 421 毫秒触地（F11）。角色在对应触点完成 0.20、0.10、0.08 米前移。第一击可在 560–1130 毫秒内再次按下左键，第二击的续招窗口为 343–556 毫秒。错过窗口时沿当前动作收剑回架。[逐帧曝光与分支](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_attack/manifest.json)

**中段重斩 v8**　三击分别有 32、19、35 帧，在起手后 390、405、618 毫秒命中（F07、F07、F11）。前两击的续招窗口分别为 390–735、405–710 毫秒。角色依次前移 0.14、0.12、0.18 米。

**下段贯刺 v6**　三击分别有 27、24、29 帧，在起手后 457、367、613 毫秒命中（F10、F07、F11）。前两击的续招窗口分别为 457–687、367–607 毫秒。角色依次前移 0.18、0.18、0.24 米。

**历史参考 · 中段转身横扫 v39**　取同一视频 01:57 左右的第一下横扫，参考侧面和正面重播。第 8 帧向后引剑，第 14 帧剑尖朝向镜头，第 19 帧展开至腰高的横向触点，整招 1.380 秒。两招使用同一把立体剑，护手、剑脊和刃口从同一视角投影，人物由全身视频生成。帧号从零计数。[参考视频 01:57](https://www.bilibili.com/video/BV1G4L96EEfK/?t=117) · [中段 v39 实机录像](media/protagonist/greatsword-high-mid-runtime-v39.mp4) · [原画与关键帧对照](media/protagonist/greatsword-high-mid-keyframes-v39.png)

![v40 历史实录，依次展示向右及向左的上段、中段、下段普攻](media/protagonist/greatsword-stance-attacks-runtime-v40.gif)

旧版中段、下段的触点分别在起手后 0.410、0.455 秒。下段上挑的水平命中距离为 0.72 米。[三招与动作参考](../art/greatsword-attack-references.md)

待机、挥击、收势和换势均来自新绘的全身姿势。每个 Aseprite 动画帧都保留完整人物，靴子的前掌和后跟随承重改变角度。旧版 v29–v32 的姿势检查仍可回看。[历史人体检查](../art/protagonist-anatomy-review.md)

**武器攻击特效**　上段三击使用独立网格绘制暖白金刀光。刀光与人物按同一技能时间轴采样，随朝向镜像，最后一击在触地点亮起星芒。中段的斜环分前后两层，后半环从人物身后掠过。下段使用左右对称的 768×384 特效画布，突刺时出现锥形气浪、音爆环和十字星芒。换势继续使用周身粒子。

- **三段完整跳跃 v2**：基于现用行走帧分别重做，上、中段各 30 帧，下段 28 帧；保留窄步态与前后脚关系，迈步蹬地、腾空收腿、落地顺势继续走，各自保持原架势持剑。完整美术时序均为 0.780 秒，包含 80 毫秒预备和 200 毫秒落地缓冲。持续移动时落地直接进入行走循环；停止移动时仍回到对应待机。物理跳高实测约 0.519 米，准备期间松键的短跳约 0.114 米。全程保留左右、前后及斜向平移，空中阶段随实际速度和触地状态切换。预览录制了向右及向左的“行走→跳跃→行走”，GIF 时长不等于腾空时间。详见[制作与接入记录](../art/protagonist-jump.md)。
- **普攻与木桩**　普通左键起招。每种架势在两个续招窗口各需一次独立点击，持续按住只出第一击。三击依次造成 1、1、2 点伤害，森林出生点右侧木桩的耐久从 5 依次降至 4、3、1。
- **切段弹反**　按 Shift 加滚轮上、左键、滚轮下，分别选择上、中、下段。攻击后摇期间可预输入，完整回架后开始换势。每次过渡约 0.267 秒，两次启动至少相隔 0.50 秒。从 0 起算，第 5–11 帧收到木桩的反击可弹反一次。[玩法与操作](../gameplay/combat-stances.md)
- **过渡资源**　六个方向各 16 帧、60 fps。待机中输入时，起始帧沿用屏幕上的呼吸姿势，接下来两帧收回呼吸偏移。每个方向有独立绘制的中间姿势。[六向制作记录](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_transition/manifest.json)

- **其他能力**：仅装备大剑，冲刺已移除；三段持剑移动已接入，四向朝向仍暂缓。

![森林实际镜头中的换势外置粒子](media/protagonist/greatsword-stance-particles-forest-v2.gif)

**粒子与像素后处理**：外置 CPUParticles3D 通过深度匹配保留小粒子亮芯，不再被大像素采样吞掉；仍受场景遮挡、调色与泛光影响。预览为 Forward+ 森林镜头，按固定 60 fps 录制。渲染验证包含 MSAA、像素滤镜和前景墙遮挡，详见[后处理](../rendering/relink-post.md)。

**脚下接触阴影**：玩家由 `CharacterContactShadowComponent3D` 控制原生 Decal，通过排除自身碰撞体的向下射线贴合地面。站立尺寸约 1.1×0.72 米、强度 0.65；随离地高度扩大并淡出，1.8 米后或下方无地面时隐藏。人物左右翻转不翻转阴影，地面法线控制倾斜，保留原有日月投影。已在完整村庄验证站立、移动、起跳与落地，树荫下也能辨认落地点。

![当前森林镜头的角色接触阴影](media/protagonist/contact-shadow.png)

**换势**　每对架势的往返动作共用一张图集，首尾帧分别对齐两段待机。每个方向有两组呼吸衔接，每组两帧。三段待机、六向换势和九段攻击统一使用上段待机的调色板，每像素对应 0.0035776 米（应用角色缩放前）。[历史慢放 v35](media/protagonist/greatsword-stance-transitions-v35.gif)

<details>
<summary>当前制作资源</summary>

| 架势 | 可编辑动画 | 无损预览 |
| --- | --- | --- |
| 上段 | [Aseprite](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/high/sources/idle.aseprite) | [APNG](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/high/idle.apng) |
| 中段 | [Aseprite](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/mid/sources/idle.aseprite) | [APNG](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/mid/idle.apng) |
| 下段 | [Aseprite](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/low/sources/idle.aseprite) | [APNG](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/low/idle.apng) |

- [三架势待机全身原画](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/sources/fullbody-v36/guards.png) · [待机原视频、工作流与像素对照](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_idle/art-v36.json) · [v39 原画与关键帧对照](media/protagonist/greatsword-high-mid-keyframes-v39.png) · [视频配方与取帧](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_attack/sword-forms-v39.json)
- [三段待机 Godot 资源](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_idle/sprite_frames.tres) · [全身原画与曝光表](../../scripts/tools/art/fullbody_sword_forms.py) · [Aseprite 与图集构建](../../scripts/tools/art/build_sword_forms.py)
- [待机制作清单](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_idle/manifest.json) · [待机导入检查](../../scripts/tools/art/validate_protagonist_idle.gd)
- [基础备用动作](../../assets/resources/sprites/amber_fox_style_v2/greatsword_v4/sprite_frames.tres) · [大剑配置](../../assets/resources/weapons/greatsword_animation.tres)。基础备用动作为 256×256、脚底 (128,219)；现用三段攻击与新跳跃均为 512×384、脚底 (256,347)，与 idle、移动及过渡按脚底对齐。
- [三段移动资源与帧映射](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_movement/manifest.json) · [当前资源目录](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_movement/) · [制作配置](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_movement/production.json)。v13：上、中段起步均为 0–11、循环 12–47；下段沿用 17–50，只调整帧率。帧号从 0 开始，起步与对应循环直接连续。
- [移动核验脚本](../../scripts/tools/art/validate_stance_movement.gd) · [人物复核](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_movement/visual-review.json)。每段保留原始 RGB、透明 PNG、无损 APNG、Aseprite、精简全帧对照和核验摘要；工作流、提示词、种子与原视频已归档，原始检查报告输出到 `.godot/art-validation/greatsword_stance_movement/`。上段另有握剑修补层和逐帧位移配置。
- [三招帧表与源稿路径](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_attack/manifest.json) · [攻击时序与命中距离](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_attack/production.json) · [游戏导入检查](../../scripts/tools/art/validate_stance_attacks.gd)
- [三段跳跃资源与帧映射](../../assets/resources/sprites/amber_fox_style_v2/greatsword_jump/manifest.json) · [制作配置、视频及种子](../../assets/resources/sprites/amber_fox_style_v2/greatsword_jump/production.json) · [逐帧与实机复核](../../assets/resources/sprites/amber_fox_style_v2/greatsword_jump/visual-review.json)。各段保留可编辑 Aseprite、独立 RGBA 导出、透明 PNG、图集、完整 APNG 和原视频；自动报告保存在 `.godot/art-validation/greatsword_jump/`。
- 后续修改同步本页图片、GIF 和参数。[动作表同步工具](../../scripts/tools/art/export_protagonist_docs.lua)只更新上方自动生成区，保留用户添加的需求。

</details>

### 新需求与状态

- **架势参考与成品**　2026-11-18 归档了 10 组候选和两张实拍截图。v28 取上段高举、下段斜持的轮廓作对照，中段沿用先前确认的肩后起手与横切方向。由游戏画面自行确定触点和回架速度。[候选与本次取舍](../art/greatsword-attack-references.md)
- **骨骼来源**　允许离线转序列帧。当前三段普攻与六向切段直接沿用项目的角色全身姿势、待机人设和大剑，在 Aseprite 中制作。
- **战斗系统已接入**　木桩、触点伤害、完整后摇后切段、任意异段的限时弹反均已接入森林关卡。

- **跳跃改为行走基础，已接入**：“我希望跳跃是在行走的基础上做，不是战力”——按上下文理解为“不是站立”。三段以现用行走帧重新制作，从前后脚步态迈步蹬地，落地后直接接回行走循环。
- **跳跃重做，已接入**：“跳跃需要做个新的”——用户选择“轻快自然：小幅屈膝蓄力、腾空收腿、落地缓冲”和“三段分别制作：跳跃节奏一致，各自保持原架势持剑”。已制作三套完整跳跃，保留当前人物、大剑和各自架势，接入真实起落时序。
- **此前确认的攻击基准 v27**　“可以了”。保持各 64 帧、快下劈慢提架、中段向前横砍及惯性收势；前移发生在下劈中，触地停步，身体与剑连贯一致。
- **项目清理**：“清理一下项目里的过时文档，提示词，资源”——清理已被替换的预览、输入关键图、工作流与旧参数，保留现用资源、重建来源和未处理需求。
- **暂缓，保留原始需求**：“按 idle 的人设重新生成跑步动画，这次跑步时步幅别那么大，偏慢跑”，随后“算了，你先别生成”；四向朝向保留斜向移动的方案也暂缓。
- **尚未接入**：受击与倒地动作。年龄、身世和人物关系尚未确定。
- **仍需跟踪**：移动 v11 的退出访问异常尚未确认修复。保存崩溃的已完成修复与另一原生文档扫描异常见[排查记录](../tools/godot-save-crash-2026-11-08.md)。

> 可直接在这里追加主角需求，或引用上方 GIF 指出要调整的位置。已完成的旧迭代反馈归并为当前参数，不再作为并行制作要求。

### 改动记录

| 日期 | 改动 |
| --- | --- |
| 2026-12-12 | 接入 unified-v2，更新中、下段待机和六向换势。九段攻击统一配色，中段 v8 与下段 v6 按待机比例对齐人物、刀光与收势，保留原命中时刻和曝光表。 |
| 2026-12-12 | 接入中段 v7、下段 v5 三连招及独立刀光，三种架势的待机统一为 38 帧。 |
| 2026-12-06 | 接入 high-combo-v4 三击、独立刀光和终结震屏。攻击精灵按逐帧曝光秒数与命中标记同步，续招从新动作 F00 开始，收势承接当前进度。 |
| 2026-12-05 | 接入 v2 三段 24 fps 待机和 v7 上段 50 帧攻击，普攻触点、顿帧和镜头反馈对齐 F15。 |
| 2026-11-29 | 上段 v40 使用 16 张全身视频画格，按原片慢放播放 4.600 秒。第 12 张触地，下一张保持低姿 1.100 秒。[当时的动作参考](media/protagonist/greatsword-high-reference-v40.mp4) |
| 2026-11-29 | v39 按「横扫－冲撞－飞身跃入横扫」的第一次横扫重做中段，按同一角色原画修订上段。两招共用固定尺寸的剑模，Aseprite 母版分别保存人物、身前剑面及身后剑面。[原画与实机帧对照](media/protagonist/greatsword-high-mid-keyframes-v39.png) |
| 2026-11-29 | v38 按「下砸－拍打」片段全身重绘上段攻击，视频生成蓄力、抬膝、下砸和提剑回架。[当时的下砸预览](media/protagonist/greatsword-high-downstroke-v38.gif) · [视频配方与取帧表](../../assets/resources/sprites/amber_fox_style_v2/greatsword_stance_attack/high-downstroke-v38.json) |
| 2026-11-29 | v36 重绘三张大色块萌系待机原画，分别生成全身呼吸视频。三段普攻和六向换势的待机衔接帧随之更新。 |
| 2026-11-29 | v35 全身重绘三架势、三招普攻与六向换势，增加实机帧靴底慢放。 |
| 2026-11-28 | v34 重画后肩架、身前平架、低架及各自的普攻。六向换势接入新待机，低架上挑的水平命中距离设为 0.72 米。 |
| 2026-11-22 | 上段下劈 v32 用生图重画前后靴，前脚摆出、后脚蹬地交替支撑。下劈时进身，F14 前脚落地，F15 剑触地。修正前膝跳变和靴底回滑 |
| 2026-11-22 | 六向切段 v4 统一头部原画并提速至 60 fps。森林木桩可验证三段命中、完整后摇与切段弹反 |
| 2026-11-18 | 归档与三段轮廓相近的 Bilibili 候选及配图，记录骨骼动画参考的选取依据 |
| 2026-11-15 | 三段跳跃 v2 改用行走姿势重做，共 88 帧；移动中落地直接接行走循环，完成左右朝向实际录制、导入与武器/架势回归检查 |
| 2026-11-15 | 三段独立跳跃首次接入：80 毫秒预备、腾空收腿、200 毫秒落地缓冲；支持短跳、移动跳跃和换势排队；素材现已由 v2 替换 |
| 2026-11-15 | 确认攻击 v27：上段使用全身一致的站定收势，修正下砸后晃动；下劈进身、触地停步，各 64 帧；清理旧版文档、提示词与资源 |
| 2026-11-09 | 移动 v13：三分之四朝向、小幅腰肩扭转，修正上段握剑；下段循环 34 帧 / 1.1 秒 |
| 2026-11-08 | 三段待机、六向过渡、仁王式直选与外置周身粒子接入；人物及武器母版统一，待机增加呼吸和尾摆 |
| 2026-11-07 | 主角仅使用大剑，移除冲刺；跳高约 0.6 米，全程保留平移；人物档案统一到本页 |
