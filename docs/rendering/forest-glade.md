# 林隙 · 森林小镇

正式关卡是 [forest_town_level.tscn](../../assets/scenes/levels/forest_town_level.tscn)。在项目的 Godot 4.8 .NET 自定义构建中用 Forward+ 运行。模型、贴图、导航和光照数据都在工程内，运行时无需浏览器、Node.js 或外部服务。

## 操作和场景

- 相机默认对准村口。按住中键拖动可转动镜头，转动时保持跟随距离。滚轮不再控制镜头。WASD 仍沿游戏世界轴移动。
- 右上角 **GM · F8** 常驻。点击或按 F8 可切换时间、月相、天气、湿润度、积水和积雪。手动选天气立即生效，重新开启自动天气后恢复按世界时钟采样。
- [Village/Art](../../assets/scenes/environment/forest_glade/village.tscn) 保存道路、六栋房屋、井、树、花草和萤火。布局沿用 Three.js 原型，包含村长家、杂货户、工具修补户、猎采户和东西两户农舍。房屋入口仍归关卡的 WorkshopPortal 和 HouseEntrances 管理。木桩的底座、柱身与横臂由独立的 TrainingDummy 实例控制。
- 艺术坐标原点对应世界坐标 (1.56, 0, 22.62)，比例为 11/13。相机垂直视场角 37°，初始俯角约 14.27°。村口、东农舍、井边的构图分别使用下表参数。

| 位置 | 人物 X、Z | 偏航弧度 | 距离 | 俯角弧度 |
| --- | --- | --- | --- | --- |
| 村口 | 0, 0 | 0 | 9.1 | 0.249 |
| 东农舍 | 1.44, -2.99 | -0.55 | 7.43 | 0.266 |
| 井边 | -0.16, -8.24 | 0.27 | 7.48 | 0.245 |

## 光照、天气和后处理

[ForestGladeComponent3D](../../scripts/gamelogic/rendering/ForestGladeComponent3D.cs) 读取同一 EnvironmentRig 上的昼夜和天气组件。正午日向量对齐原型的 (0.64, 1, 0.32)。正午附近使用 3072² 深度图，随时角偏移平滑过渡到方向光实时投影。天空、月相、降水、风与云量影响光色、光束、远雾和萤火。角色投影使用当前动画帧的透明度。

[天气配置](../../assets/resources/weather/forest_glade.tres) 使用种子 2025，让新世界第 0 天正午以晴天开始。自动天气每四个游戏小时取样一次。本关新世界默认 4800 秒一天，存档时钟优先。雨雪强度和地面覆盖分开计算，切到晴天后积水与积雪随时间消退。天气面板的表面调节可直接预览厚度。村庄共享一份运行时材质，使用项目的 wet_surface.gdshaderinc 计算涟漪和积雪。降水跟随会话玩家。

村庄由 [village.gdshader](../../assets/shaders/town/forest_glade/village.gdshader) 绘制。只有指定 GladeSun 和 GladeNoise 的 Relink 组合器启用这套后处理。

1. [glade_finish.glsl](../../assets/shaders/rendering/relink_post/glade_finish.glsl) 通过反向深度还原位置，计算景深、辉光、林间光束和暗角。
2. [glade_grid.glsl](../../assets/shaders/rendering/relink_post/glade_grid.glsl) 以世界原点投影锚定像素格。目标高度 390，720p 对应 2 像素一格，1080p 对应 3 像素一格。主角、村民和场景按相同的格宽与起点合并像素。界面在 3D 处理完成后绘制。

[角色材质](../../assets/shaders/town/village_character.gdshader)读取当前动画帧，保持固定 Y 轴朝向。村庄里的角色与地面共用树影、日照方向、天空光、云量和灯位。轮廓内侧的明暗根据附近透明像素和光照方向计算。室外用当前帧的透明度沿阳光方向投影，室内按拱窗方向投影。居民脚底叠加接触阴影。

[VillageCharacterLighting](../../scripts/gamelogic/rendering/VillageCharacterLighting.cs) 从现有角色组跟踪主角、村民和信使。每个可见角色独立绑定帧图和材质，退出时还原原材质。跨场景时还原主角尺寸和视口抗锯齿。[六户室内](../art/forest_village_interiors.md)使用相同的目标像素高度，并按各户窗光、壁炉和灯位着色。

## 前景遮挡

[VillageForeground](../../scripts/gamelogic/rendering/VillageForeground.cs) 从镜头向主角头部、肩部和躯干取七条线段。对独立大树、六栋房屋和井，先筛选包围盒，再检查缓存的三角网格。按命中比例渐隐，胸口权重加倍。完全淡出约需 0.18 秒，离开遮挡后保持约 0.086 秒，再用约 0.28 秒恢复，减少擦过边缘时的闪动。

[前景材质](../../assets/shaders/town/forest_glade/foreground.gdshader) 读取不透明场景的颜色和深度，保留树根、墙脚的层次，避免多层枝叶叠加后重新挡住视线。合并成片的林木只在视线附近局部淡出。路灯、栏杆和室内家具保留实体，仅在挡住主角上半身的部分叠加[当前动画帧的暖色轮廓](../../assets/shaders/town/covered_actor.gdshaderinc)。这些处理保留碰撞和投影。

## 重新生成

网格生成器固定随机序列。修改几何或布局后，在项目根目录执行以下步骤。将 `$Godot` 指向项目使用的 .NET 控制台可执行文件。新工程应先完成一次编辑器导入与 C# 编译。

```powershell
node scripts/tools/art/forest_glade/generate.mjs
& $Godot --headless --path . --script res://scripts/tools/art/forest_glade/bake.gd
dotnet build yu.csproj
& $Godot --headless --path . --script res://scripts/tools/art/forest_glade/CompileGlade.cs
```

中间二进制流与布局清单位于 `.godot/glade/`。烘焙会覆盖 forest_glade 下的生成网格、深度贴图、接触阴影、噪声、村庄场景和导航。调整房屋位置时同步关卡中的门口、交互点和落点，再编译小镇目录和更新世界路线。正午深度和接触阴影是固定数据，单独在编辑器里移动投射体后须重新烘焙。

验收时检查玩家走到木桩、走进东农舍再返回，确认六处门口可寻路，室内外抗锯齿状态正确切换。再用 GM 切换四种天气、黎明、正午、黄昏和午夜，检查暂停预览及恢复自动调度。
