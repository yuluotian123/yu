# 主角三段跳跃

更新：2026-11-15，v2。用户选择“轻快自然：小幅屈膝蓄力、腾空收腿、落地缓冲”，要求三段分别制作、各自保持原架势持剑，并进一步要求以行走为基础。

三段均从现用行走的窄步态起跳，保留前后脚关系，落地继续迈步。上段保持头顶高位架剑，中段保持肩侧斜举，下段保持胸前向下斜持。双手和剑随肩部一起运动；披肩、马尾与尾巴跟随一次起落。完整预览集中在[人物档案](../characters/protagonist.md)，不单独展示跳跃分段。

## 当前资源与节奏

- 资源：[制作配置](../../assets/resources/sprites/amber_fox_style_v2/greatsword_jump/production.json)、[帧清单](../../assets/resources/sprites/amber_fox_style_v2/greatsword_jump/manifest.json)、[SpriteFrames](../../assets/resources/sprites/amber_fox_style_v2/greatsword_jump/sprite_frames.tres)。
- 上、中段各 30 帧，下段 28 帧，共 88 帧；画布 512×384，脚底锚点 (256,347)，与现用行走和攻击保持同一人物尺度。
- 预备 0.080 秒，上升 0.150 秒，顶点附近 0.1833 秒，下降 0.1667 秒，落地缓冲 0.200 秒。完整美术时序为 0.780 秒；实际空中阶段由竖直速度与触地状态切换，允许短跳和高处下落。
- 起跳速度保持 4.0，重力保持 16.5。真实玩家检查中完整跳高约 0.519 米，准备期间松键的短跳约 0.114 米，移动中可继续平移。
- 起跳前增加 80 毫秒地面屈膝；默认移动配置的蓄力时间仍为零，只有玩家启用。蓄力或空中换势请求排队，取消/控制锁清除未发出的跳跃。
- 持续移动时，`land` 结束直接进入对应 `run` 循环，跳过从站姿开始的 `run_start`；停止移动时仍按原逻辑返回待机。该跳过条件为动画前导段的可选配置，普通地面起步仍播放原起步动画。

## 制作来源

以三段现用行走循环的 `move_000.png` 为输入，用本地 MiniMax H3 int8 图生视频制作；28 步，不使用加速 LoRA。输入在 Aseprite 中扩展头顶空间后最近邻放大，避免上段高举的剑越界。三段分别生成，种子、任务编号、输入和完整工作流在制作配置中记录。每段原视频为 768×1024、24 fps、56 帧；未对人物做全图减色、静态脸覆盖或肢体拼接。

视频解码为最近邻 384×512 RGB，先选择姿势，再在 Aseprite 中抠绿、移入 512×384 交付画布、设置时长并导出。上段第一次生成只有行走，未采用；重做后选取完整的一次起跳与落地，剑尖全程保留。下段只取第一次起落，跳过原视频中多余的第二次小跳。首尾精确采用各自行走循环首帧，落地末段保持迈步方向。

空中以腰带扣跟踪整体竖直位移，减去视频中的起落，让 Godot 的碰撞体接管跳高；地面屈膝、腿脚伸收和附属物运动保留。不逐帧把脚底重新居中，也不在图中叠加第二次跳跃位移。

只在两像素轮廓带修正绿幕混色，记录于[逐像素修整表](../../assets/resources/sprites/amber_fox_style_v2/greatsword_jump/pixel-corrections.json)。角色内部 RGB 与 alpha 保持原始取样规则。保留原视频、选定的 RGB 帧、可编辑源稿、独立 RGBA 导出、透明 PNG、图集和完整 APNG。

## 重建与检查

1. 复现 v2 时直接使用各段保存的 `source-rgb/`。不同视频解码环境得到的像素可能有差异。在副本中重建，以免覆盖现用资源。
2. 在 Aseprite 中运行[跳跃构建脚本](../../scripts/tools/art/build_stance_jumps.lua)，再用[跳跃封装工具](../../scripts/tools/art/package_stance_jumps.py)核对修整、位移、独立导出、图集和完整 APNG。独立导出能验证封装一致性。原视频没有独立前景遮罩，抠图和人体姿态仍需人工复核。
3. Godot 导入后运行 `--headless --path . --script res://scripts/tools/art/validate_stance_jumps.gd` 检查全部帧与时长。[跳跃测试](../../assets/scenes/tests/protagonist_jump.tscn)验证真实输入和物理，[武器与架势测试](../../scripts/tools/gameplay/validate_weapon_stances.tscn)覆盖移动、换势和攻击。
4. 用 `--resolution 1366x768 --fixed-fps 60 --disable-vsync --audio-driver Dummy` 运行跳跃测试场景，并在场景路径后添加 `-- --capture`。用 Aseprite 执行[实机预览导出脚本](../../scripts/tools/art/export_stance_jump_runtime.lua)，合成三秒钟的完整动作 GIF。

完整实际预览使用真实玩家组件、HFSM、物理跳跃和动画别名，录制左右两个方向的连续行走、起跳、落地与继续行走；镜头跟随角色平移，地面刻度显示实际移动。渲染为无光照检查视图。88 帧已通过 Godot 导入后 alpha/可见 RGB 对照、15 段命名与时长核验，以及短跳、移动跳、三架势回架、换势排队和取消检查。另对三段分别检查“先行走，再起跳，落地后直接回循环”，确认中间未插入待机或起步片段。

v2 的检查范围、原始视频前景参照限制和导入记录见[复核记录](../../assets/resources/sprites/amber_fox_style_v2/greatsword_jump/visual-review.json)。
