# 主角人物档案

2026-12-20 更新。主角的人设、动作和新需求统一在本页维护。

## 人设

![背剑、拖剑、扛肩与下段四个基准](media/protagonist/greatsword-draw-base.png)

| 项目 | 当前设定 |
| --- | --- |
| 定位 | 暂称“狐耳剑士”；玩家操控的兽耳少女，当前外观为狐耳 |
| 性格 | 元气可爱，训练有素；平时轻快，出手时专注，收势后恢复放松 |
| 武器能力 | 人设上熟练使用各种武器；目前游戏可玩武器仍只有大剑 |
| 外观 | 琥珀色眼睛、金色短发与单侧马尾、棕色耳尖；单条金黄尾巴，末端奶油色 |
| 服装 | 暖黄短披肩、奶油色长袖旅行装、棕色腰带和腿部服装、黄边靴；腰包统一在画面右侧 |
| 表情 | 待机时看见两只琥珀色眼睛，侧过脸时远眼略窄，嘴角轻轻上扬 |
| 大剑 | 灰蓝剑面、浅色刃缘与中脊、金色直护手、棕色剑柄。人物站高约 188 像素。设定稿以剑长 220 像素、宽约 28 像素为参考，实际帧有透视和姿势差异。 |
| 画风 | **无描边，大色块像素风格。** 静态设定、待机、移动、攻击和过渡帧都遵循这一条。 |
| 头顶 | 头发连成整块并遮住耳根下缘，耳旁不加碎发或深色竖块 |
| 剧情 | 年龄、身世和人物关系尚未确定 |

### 画风基准

以原[中段](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/mid/frames/idle_000.png)和[下段](../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/low/frames/idle_000.png)待机为准。低手拖剑沿用 B 的站姿、手位和袖型。

![同一张低手拖剑 B 在深色和浅色背景下的像素边缘](media/protagonist/greatsword-draw-drag.png)

- 头发、耳尖、脸颊、手指、袖口、披肩、靴子、尾巴和剑都让色块直接结束在轮廓上。黑线、深棕线、同色细线和浅色外圈都不加。
- 用相连的大色块表现体积，只留少量明暗面。五官、衣物交叠和金属切面保留必要的局部细节，剑刃的亮面属于金属本身。避免碎点、渐变光晕和逐帧闪烁。
- 按游戏内站高约 188 像素，在深浅两种背景检查静帧和运动。发现描边或肢体拼接感时重选或重新生成整帧，保留原画的轻浅边缘。

## 背剑与连段

[重劈实机](media/protagonist/greatsword-draw-finisher-game.mp4) · [练习木桩](media/protagonist/greatsword-draw-target-game.mp4) · [村庄双向实机](media/protagonist/greatsword-draw-forest.mp4) · [飞身重劈](media/protagonist/greatsword-draw-review.html#attack_jump?frame=0&from=1&to=50&play=0&v=0171ff68ba) · [剑先触地](media/protagonist/greatsword-draw-review.html#attack_jump?frame=21&from=22&to=22&play=0&v=0171ff68ba) · [慢放回拖](media/protagonist/greatsword-draw-review.html#attack_jump?frame=27&from=28&to=50&play=0&speed=0.25&v=0171ff68ba)

按 R 从背后取剑。剑柄越过头顶后向侧面放低，剑尖落在左后方，回到低手拖剑 B。取剑 39 帧，拖剑背回 25 帧，各 996 毫秒。从肩头背回 15 帧、505 毫秒，从下段背回 19 帧、778 毫秒。三种收剑分别起手，最后都回到同一张背剑待机。

[取剑与背回循环](media/protagonist/greatsword-draw-turns.webp) · [取剑](media/protagonist/greatsword-draw-review.html#draw?frame=0&from=1&to=39&play=0&v=0171ff68ba) · [拖剑背回](media/protagonist/greatsword-draw-review.html#stow?frame=0&from=1&to=25&play=0&v=0171ff68ba) · [扛肩背回](media/protagonist/greatsword-draw-review.html#stow_shoulder) · [下段背回](media/protagonist/greatsword-draw-review.html#stow_special) · [吸气时取剑](media/protagonist/greatsword-draw-review.html#peak_draw) · [吸气时背回](media/protagonist/greatsword-draw-review.html#peak_stow)

[连招流程图](media/protagonist/greatsword-draw-review.html#flow) · [普通三连](media/protagonist/greatsword-draw-chain.mp4) · [架挡插剑转下段](media/protagonist/greatsword-draw-special.mp4) · [两路连看](media/protagonist/greatsword-draw-combo.mp4) · [逐帧回放](media/protagonist/greatsword-draw-review.html)

### 中段起手和两种收势

从拖剑上挑后，剑落在肩上，角色进入稳定的扛肩中段。松开按键可以一直等，肩、手、马尾和尾巴随呼吸起落。再按左键直接提膝下砸，按 R 从肩上背回。连按左键仍能顺势接第二击。

[二段下砸和回手](media/protagonist/greatsword-draw-review.html#stop2?frame=27&from=28&to=67&play=0&v=0171ff68ba) · [从中段下砸再回中段](media/protagonist/greatsword-draw-review.html#mid_single?frame=38&from=39&to=78&play=0&v=0171ff68ba) · [试按左键和 R](media/protagonist/greatsword-draw-review.html#stop1) · [等待一轮呼吸再接下砸](media/protagonist/greatsword-draw-shoulder.webp) · [上挑后手动续击](media/protagonist/greatsword-draw-review.html#delay) · [插剑选段](media/protagonist/greatsword-draw-review.html#branch?frame=127&from=128&to=182&play=0&v=0171ff68ba) · [派生后收刀](media/protagonist/greatsword-draw-review.html#store)

在“上挑 · 手动续击”中，576 毫秒后可点击画面预输入第二击。没有续按就一直停在中段。站定后仍可点击画面下砸，按 R 背回，按 Home 重新上挑。普通下砸后停手，两种起手都会回到中段，下次点左键仍从普通下砸起手。下砸期间续按左键才接飞身下砸，落地后回到拖剑。

[村庄双向实机](media/protagonist/greatsword-draw-forest.mp4)先向右再向左。向右段从 3.08 秒取剑，4.90 秒拖剑背回，9.20 秒中段背回，16.10 秒下段背回。17.22 秒开始演示三连，20.90 秒接飞身重劈，23.00 秒回拖，23.38 秒收剑。25.13 秒后换向。

[上挑续击后回中段](media/protagonist/greatsword-draw-review.html#stop2) · [中段点一下](media/protagonist/greatsword-draw-review.html#mid_single) · [中段连点两下](media/protagonist/greatsword-draw-review.html#mid_double) · [中段派生下段](media/protagonist/greatsword-draw-review.html#mid_low)

点回放页顶部的「连招流程」可打开[流程图](media/protagonist/greatsword-draw-flow.png)。点图中的「飞身下砸」从起势看，点「回拖剑」从触地看。中间的右键分支左半看上挑续击，右半看中段起手。关闭图表会保留当前选区。

### 四套待机与移动

[同步对照](media/protagonist/greatsword-draw-locomotion.mp4) · [旧版四架势跳跃实测](media/protagonist/greatsword-draw-locomotion-game.mp4) · [背剑待机](media/protagonist/greatsword-draw-review.html#idle_rest) · [背剑走路](media/protagonist/greatsword-draw-review.html#run_rest) · [中段跑](media/protagonist/greatsword-draw-review.html#run_shoulder) · [中段跳](media/protagonist/greatsword-draw-review.html#jump_shoulder)

四列预览从左到右为背剑、拖剑、中段、下段。背剑时双臂随步伐轻摆。运动速度沿用 2 米/秒，两步一轮，每轮 12 张、376 毫秒，避开原片的起步和急停。拖剑低握，中段手靠脸侧、剑横在肩上，下段向前提剑。原地跳和跑动跳都保持各自的手位与剑位。完整跳跃的 24 次曝光按屈膝、起跳、腾空、下落和着地分为 3、4、6、4、7 帧，共 778 毫秒。游戏按物理步切换，60 Hz 完整一跳用 48 步，空中高度由角色控制器决定。

### 逐帧提意见

循环预览可看[低手拖剑](media/protagonist/greatsword-draw-ready.webp)、[取剑与背回](media/protagonist/greatsword-draw-turns.webp)、[普通三连](media/protagonist/greatsword-draw-chain.webp)和[下段派生](media/protagonist/greatsword-draw-special.webp)。

在本地打开逐帧回放，按空格暂停，左右键逐帧查看，B 切换深浅背景，M 镜像，Q 切到四分之一速。在下拉菜单查看四种架势的跑跳和起手。按 I 查看并复制对应的 ImageGen 原图格号或 ComfyUI 任务与帧号，均从 0 开始。

按 F 标当前帧，按 [ 和 ] 设起止点，也可直接输入帧号或按住 Shift 拖进度条。选段含首尾，帧号从 1 开始。点「循环选段」复看片段，填写意见，点「复制意见」后粘贴到对话。内容附带整段与动作内帧号、时间、方向、原画标识和可定位的链接。页面不会自动发送意见。

| 输入或时机 | 动作与去向 |
| --- | --- |
| 进入游戏 | 斜背裸剑。背剑时左键不攻击。 |
| R | 从背后取剑，向左后方放低剑尖。拖剑、中段或下段时按 R 都可背回。 |
| 拖剑时按左键 | 压低重心，转身拖动剑尖，展臂上挑，过顶换手扛肩。未续击则保持中段。 |
| 上挑中续按左键，或中段时按左键 | 双手举高，提膝蓄力，跨步下砸。起手后 765 毫秒触地，记录此时的右键状态。整击用时 1050 毫秒，停手后再用 700 毫秒起身回到中段。 |
| 普通下砸中续按左键 | 接飞身重劈。由伏身压剑接双手提剑，沉肩蓄力后向前低扑，剑先触地，脚随后落下。屈膝卸力后抽剑回拖。全程朝向目标，不翻身。 |
| 普通下砸触地时按住右键 | 两种起手都能派生，右键优先。架挡时顺势下戳，插地后松手越剑，回身握柄拔起，进入下段。触地采样后即可松开右键。 |
| 下段提剑 | 保持下段，可跑跳。左键无动作，按 R 收刀回背剑。 |

![共通起手、惯性续击、架挡插地、越剑回握的十六张关键姿势](media/protagonist/greatsword-draw-keyframes.png)

[腾空与越剑落点](media/protagonist/greatsword-draw-poses.png) · [脸与服装对照](media/protagonist/greatsword-draw-review.png) · [五官近看](media/protagonist/greatsword-draw-faces.png) · [拖剑袖型 B](media/protagonist/greatsword-draw-sleeve.png)

### 画面与时序

- 中段用于上挑后的扛肩，下段用于派生结束。两套待机参照原来的脸、服装、持剑姿势和呼吸节奏重新生成，各 38 张。拖剑的袖子上窄下宽，前臂比下段稍窄。原始美术留在原目录。
- 共 564 张独立画。17 张取自 ImageGen 完整图格，547 张取自 36 段 ComfyUI 视频。本轮背剑走路、取剑与三路背回使用本地 MiniMax H3。重劈沿用 Seedance 2.6 原片，回手用本地 H3 补齐。六段共 160 次曝光，其中 10 次沿用项目的衔接姿势。每张新增画都从一个视频帧取样，人物和大剑一起保留。
- 每秒 16 帧为计时基准，按毫秒指定单张时长。四套待机各 2.375 秒。动作画布 640×640 像素，脚底锚点 (320, 475)。打包时左右透明边距相等，朝左播放与朝右共用中心。背剑走路每周期 12 张、376 毫秒，其他三种持剑移动仍各 12 张、466 毫秒。
- 取剑、拖剑背回、下段背回和拖剑上挑从当前待机画起手。待机帧号 10–28 使用[吸气衔接帧](../../assets/resources/sprites/amber_fox_style_v2/greatsword_draw/entry_frames.tres)，替换随后的 2–3 张，时长不变。
- 中段背回和中段下砸从当前呼吸画接入。背回使用单独生成的 15 张整帧，用时 505 毫秒。中段移动与跳跃全程扛肩，保留中段出招和存档状态。普通下砸停手后，从 D22 经 15 张过渡画回到中段待机的首帧 m0。架挡插地共 55 帧、1558 毫秒，架挡和下戳同在第 208 毫秒开始，第 509 毫秒命中。
- [普通三连的第三击](media/protagonist/greatsword-draw-review.html#normal?frame=127&from=128&to=177&play=0&v=0171ff68ba)从第 128 帧开始，至第 177 帧回到拖剑 B。单段共 50 帧、2100 毫秒。第 15 帧双脚离地，第 22 帧剑尖触地并触发唯一一次伤害判定，第 24 帧落脚。
- [慢放回拖](media/protagonist/greatsword-draw-review.html#attack_jump?frame=27&from=28&to=50&play=0&speed=0.25&v=0171ff68ba)从第 28 帧看起。第 32–49 帧取自本地 H3 的回手过渡，辅助手松开，手腕沿身侧落下，剑尖贴地向左后方拖。第 50 帧与原有拖剑 B 待机首帧相同。
- 村庄外景中，回拖时剑尖靠近镜头，在画面上低于靴底。[角色材质](../../assets/shaders/town/village_character.gdshader)沿视线把这部分的深度放在石板上方，避免地面截掉剑尖。[启用条件](../../scripts/gamelogic/rendering/VillageCharacterLighting.cs)覆盖主角飞身回拖和从拖剑背回时越过脚底线的剑尖。这项深度处理不改变角色坐标或碰撞。空地上飞身段沿朝向前移 0.62 米。
- [大剑配置](../../assets/resources/weapons/greatsword.tres)、[动画配置](../../assets/resources/weapons/greatsword_draw_animation.tres)和[技能时间轴](../../assets/resources/weapons/greatsword_draw_timeline.tres)供实机读取。[操作与判定](../gameplay/combat-stances.md)记录格挡、插地、位移和测试步骤。

### 飞身重劈与回拖

第二击末帧 D22 直接接入第三击。264 毫秒开始提剑，460 毫秒越过头顶，沉肩蓄力，820 毫秒开始前移，857 毫秒低扑离地。双脚在 997 毫秒达到最高点。挥劈弧线沿用原片整帧，显示 61 毫秒。

1170 毫秒剑先触地，1245 毫秒双脚落下。命中停顿另计，停在剑刃清晰的触地帧。1446 毫秒开始抽剑，1655 毫秒剑尖掠过脚前，2076 毫秒回到拖剑 B。空挥和命中均前移 0.62 米。练习木桩首两刀挥空，第三击命中一次，生命值从 5 降到 3。

### 原片与核对

[逐帧清单](../../assets/resources/sprites/amber_fox_style_v2/greatsword_draw/manifest.json)记录图集位置、取样参数、来源和成品的 SHA-256。拖剑 B 的[原图](../../assets/textures/sprites/amber_fox_style_v2/greatsword_draw/sources/imagegen/ready.png)和[生成请求](../../assets/textures/sprites/amber_fox_style_v2/greatsword_draw/sources/imagegen/ready.json)可直接对照。[动作参考坐标](../../assets/resources/sprites/amber_fox_style_v2/greatsword_draw/pose_guide.json)中的关节和握点仅供估计。首尾帧原片按实际图像边界、时长与位移登记，未沿用旧动作的骨架坐标。插地剑身的横向中心另从成品测量。[检查记录](../../assets/resources/sprites/amber_fox_style_v2/greatsword_draw/checks.json)包含图集还原、左右镜像、角色位移与插地偏差。

[Godot 主动画](../../assets/resources/sprites/amber_fox_style_v2/greatsword_draw/sprite_frames.tres)共 39 段、560 张独立画、613 次曝光。另有 5 组衔接共 12 次曝光，复用 8 张，增加 4 张独立画。原扛肩回拖、下段上挑及其吸气变体只保留为历史画面，实机没有这些入口。[Aseprite 源文件](../../assets/textures/sprites/amber_fox_style_v2/greatsword_draw/sources/)按动作保存单层整帧、分段标签和逐帧时长。[当前来源归档与校验](../../assets/textures/sprites/amber_fox_style_v2/greatsword_draw/sources/generation/README.md)说明如何核对原图、首尾帧视频与图集。旧的 `sources/comfy/` 留作历史对照。

复核时按 Q 看四分之一速，检查取剑过头、握点和回拖时剑尖的透视缩短。取剑仍偏轻快，背剑走路支撑脚有约 3 像素的轻微滑动。后续修订优先重选整帧。

<details>
<summary>历史版本 · 三段切换与重斩试演，已退出当前操作</summary>

以下参数和录像保留用于比对旧资源。旧试演含预制火星和弧光。

## 旧版动作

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

#### 大剑重斩与切段试演

[森林场景原速录像](media/protagonist/greatsword-flow-forest.mp4) · [尺寸与三种姿势对照](media/protagonist/greatsword-flow-scale.png) · [分层源稿](../../assets/textures/sprites/amber_fox_style_v2/greatsword_heavy_flow/sources/) · [SpriteFrames](../../assets/resources/sprites/amber_fox_style_v2/greatsword_heavy_flow/sprite_frames.tres) · [逐帧时长、接触点与位移](../../assets/resources/sprites/amber_fox_style_v2/greatsword_heavy_flow/manifest.json)

本组为独立动画资源。森林录像临时替换主角的显示帧，现有默认待机、操作与命中判定保持原样。大剑全长 220 像素，刃宽约 28 像素，站立人物约 188 像素。剑朝向镜头时会透视缩短，插入地面的部分会被遮住。

| 动作 | 预览 | 播放与衔接 |
| --- | --- | --- |
| 常态拖剑 `drag_idle` | [透明动图](../../assets/textures/sprites/amber_fox_style_v2/greatsword_heavy_flow/drag_idle.apng) | 12 帧循环，1.506 秒。手低垂，剑尖在身后触地。重斩的首尾均接此循环第 0 帧。 |
| 连续重斩 `heavy_chain` | [原速](media/protagonist/greatsword-flow-chain.mp4) · [动图](media/protagonist/greatsword-flow-chain.webp) | 61 帧，4.043 秒。第 5–8 帧贴地扫出，第 9–12 帧上挑。回摆扛肩后举剑下劈，第 36 帧触地。再提剑腾空，第 50 帧剑先触地，第 51 帧落脚，缓起回拖剑。 |
| 中段切下段 `plant_shift` | [原速](media/protagonist/greatsword-flow-shift.mp4) · [动图](media/protagonist/greatsword-flow-shift.webp) | 83 帧，3.988 秒。前 22 帧与重斩第 17–38 帧共用。下劈后松开左手，第 30 帧立剑插地，第 32 帧前闪，第 39 帧右手回接，第 45 帧进入下段。 |
| 中段和下段 | [中段扛肩](../../assets/textures/sprites/amber_fox_style_v2/greatsword_heavy_flow/mid_hold.apng) · [下段提剑](../../assets/textures/sprites/amber_fox_style_v2/greatsword_heavy_flow/low_hold.apng) | `mid_hold` 和 `low_hold` 各 38 帧，1.583 秒。角色层直接使用对应待机原帧。下段手臂前伸，剑尖离地。 |

帧号从 0 起算。画布 640 × 448，脚底锚点 (320, 379)，沿用中段待机的像素尺寸。切段的向前位移已画入序列，结束和下段循环均向右偏移 112 像素。若将位移交给角色节点，按清单的 `baked_forward_px` 逐帧抵消画面偏移，避免重复移动。

新姿势使用 ImageGen 生成逐帧原画，再逐帧校准脚底和握点。Aseprite 源稿将火星与弧光、大剑背层、角色原画、前景遮挡分层。两个待机循环的角色层与原作 76 帧可见像素逐一核对过，剑的放大单独合成。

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
<summary>旧版制作资源</summary>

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

</details>

### 新需求与状态

- **暂缓，保留原始需求**　“按 idle 的人设重新生成跑步动画，这次跑步时步幅别那么大，偏慢跑”，随后“算了，你先别生成”。四向朝向保留斜向移动的方案也暂缓。
- **尚未接入**　受击与倒地动作。年龄、身世和人物关系尚未确定。
- **仍需跟踪**　移动 v11 的退出访问异常尚未确认修复。保存崩溃的已完成修复与另一原生文档扫描异常见[排查记录](../tools/godot-save-crash-2026-11-08.md)。

骨骼可用于姿势引导。这套动作的成品帧只采用生图工具或 ComfyUI 的整帧输出。后续修改动作时同步本页预览和参数，保留未处理的原始需求。

### 改动记录

| 日期 | 改动 |
| --- | --- |
| 2026-12-20 | 正式接入取剑、拖剑背回、中段背回、下段背回、背剑走路和飞身重劈接回拖。补齐回手到待机的过渡，修复村庄地面对背回剑尖的遮挡，核对双向实机、练习木桩和 36 组往返位移。审片版号 0171ff68ba。 |
| 2026-12-17 | 飞身下砸和低位回拖由 2.40 秒缩至 2.10 秒，剑尖在第 1170 毫秒触地，双脚晚 75 毫秒落下。保留原有 82 帧和 0.62 米前移。审片版号 4d7903fe72。 |
| 2026-12-17 | 重做普通三连第 158–173 帧。剑在身前带动肩腰向前扑，双脚拖在身后。两路起手接飞身都前移 0.62 米，保留命中时刻和低位回拖。审片版号 07e5c1465a。 |
| 2026-12-17 | 飞身段改为低身绕剑、由双臂带起，落脚时顺势收肘回拖。共 82 帧、2400 毫秒，保留命中时刻和位移。审片版号 764e52996f。 |
| 2026-12-17 | 提膝下砸用时 1050 毫秒，回中段用时 700 毫秒，保留 423 毫秒续击窗口。重选飞身末段的低位回拖整帧，修正第 204–207 帧握点折返。审片版号 8ca09a3457。 |
| 2026-12-17 | 顺过取剑和拖剑背回的越耳动作。剑柄从耳后经额前落到胸前，两个方向各增加 5 帧，总时长和事件时间保持不变。审片版号 9c5744cbff。 |
| 2026-12-17 | 重做飞身下砸，屈膝卸力后沿地面回拖。普通下砸停手均回中段。取剑与拖剑背回共用脸侧交接和身前落剑画面，各 39 帧，审片版号 41744efda5。 |
| 2026-12-16 | 四套架势跑跳与待机一致，背剑双手垂下。插剑压至 1558 毫秒，下段只可收刀。回放可标帧和复制意见。 |
| 2026-12-16 | 上挑后稳定保持扛肩中段，可随时接下砸或背回。 |
| 2026-12-16 | 补齐取剑的抬手、过肩、换手和落剑，普通待机与吸气入口都接入 31 张整帧。保留 996 毫秒的时长、拖剑 B、背回和后续连段。 |
| 2026-12-16 | 画风定为无描边、大色块像素。沿用低手拖剑 B，使用 ImageGen 和 ComfyUI 整帧，新增逐帧来源。第三击由剑势带起，派生可短挡和插地命中。修正左向起手惯性与图集镜像偏移。 |
| 2026-12-15 | 默认斜背，R 取剑，新增连段与第二击触地的右键派生。旧中、下段保留为扛肩和提剑的画面基准。 |
| 2026-12-14 | 增加独立的大剑重斩、插地前闪切下段与拖剑循环。以中、下段待机原帧为基准，附 220 像素大剑对照、分层原稿和森林试演录像。 |
| 2026-12-14 | unified-v8 调整 38 帧上段待机、24 帧切段和 195 帧攻击。统一上段头部造型，补画转脸、剑身、手腕和下段松手。森林中验证两个朝向的六向切段和 12 组攻击，保留命中、续招和回架时点。 |
| 2026-12-14 | 清理旧版单段攻击、待机参考和历史预览。保留源稿、逐帧清单、当前实机对照与校验入口。 |
| 2026-12-12 至 13 | 接入三段三连击，统一待机、换势和回架姿势，补齐左右朝向的起手衔接与刀光。 |
| 2026-11-15 | 跳跃 v2 改从行走姿势起步，移动中落地直接接回行走循环。 |
| 2026-11-09 | 移动 v13 保留上段握剑修正，下段步行循环缩短到 1.1 秒。 |
