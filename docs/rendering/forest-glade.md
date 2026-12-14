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

## 村界与远景

从出生点沿井东侧的石路向东走，可以在东农舍与工具修补户之间看到湖岸。按住中键转向东北，可以看到瀑布、浅滩和对岸杉林。西面以长苔的岩坡和灌木收边，南面以两盏灯和木门标出村口。六户房屋、井和练习木桩的位置保持不变。

[valley.mjs](../../scripts/tools/art/forest_glade/valley.mjs) 的 `rim` 按顺序列出 27 个轮廓点。每行的第三项决定从该点到下一点的布景，分别有林坡、湖岸、木栏和村门。村界东西跨度约 21.9 米，南北跨度约 25.9 米。远处的山脊、杉林、水面和瀑布是有纵深的场景网格，使用项目已有的树叶、石材和噪声贴图。[湖面和远景着色](../../assets/shaders/town/forest_glade/valley.gdshaderinc) 随光照、天气和时间变化，倒影随镜头与水波变化。

瀑布在上层岩台分成数股水流。网格按飞行时间采样抛物线，顶点色的三个通道分别记录横向位置、飞行进度和流量。着色器沿飞行进度平移泡沫纹理，水流越接近落点就越快。飞溅的水滴从岩台和入水处抛出。烘焙湖面时，生成器计算岩石外缘与水面的交线，将浅滩深度和距交线的距离写入顶点色。岸边碎沫随这条线分布。

[VillageWater](../../scripts/gamelogic/rendering/VillageWater.cs) 在绘制前按主镜头的最终位置更新倒影。独立视口复用岸边模型和材质，仅湖面材质持有反射纹理。视口保持主镜头宽高比，高度为主画面的 45%，限制在 180 到 360 像素。东西、南北两段水面的包围盒都离开视锥时暂停绘制。倒影只包含选定的岸景、建筑和瀑布，不绘制人物、界面和前景淡出层。

[烘焙工具](../../scripts/tools/art/forest_glade/bake.gd) 将同一轮廓用于 `Village/Solids/Paving` 的地面碰撞和 `Rim00` 至 `Rim26` 的边界碰撞，再从静态碰撞体生成导航网格。相邻边界在转角重叠，玩家沿边行走或起跳时由物理碰撞限制范围。模型外侧的湖水和林地只作为背景。改动轮廓后按下方流程重新烘焙。

## 光照、天气和后处理

[ForestGladeComponent3D](../../scripts/gamelogic/rendering/ForestGladeComponent3D.cs) 读取同一 EnvironmentRig 上的昼夜和天气组件。正午日向量对齐原型的 (0.64, 1, 0.32)。正午附近使用 3072² 深度图，随时角偏移平滑过渡到方向光实时投影。天空、月相、降水、风与云量影响光色、光束、远雾和萤火。角色投影使用当前动画帧的透明度。

[天气配置](../../assets/resources/weather/forest_glade.tres) 使用种子 2025，让新世界第 0 天正午以晴天开始。自动天气每四个游戏小时取样一次。本关新世界默认 4800 秒一天，存档时钟优先。雨雪强度和地面覆盖分开计算，切到晴天后积水与积雪随时间消退。天气面板的表面调节可直接预览厚度。村庄地表和倒影里的岸景共用运行时材质，湖面同步光照和天气参数。三者使用项目的 wet_surface.gdshaderinc 计算雨滴涟漪或积雪。降水跟随会话玩家。

村庄由 [village.gdshader](../../assets/shaders/town/forest_glade/village.gdshader) 绘制。[森林小镇关卡定义](../../assets/resources/world/levels/forest_town_level.tres) 通过 `metadata/_preload_village_shader` 持有这份着色器。这样读取世界目录时就会在主线程解析嵌套的着色器文件，避免在异步载入场景时首次解析。模型和贴图仍随场景加载。只有指定 GladeSun 和 GladeNoise 的 Relink 组合器启用这套后处理。

1. [glade_finish.glsl](../../assets/shaders/rendering/relink_post/glade_finish.glsl) 通过反向深度还原位置，计算景深、辉光、林间光束和暗角。把当前可见角色的面片投影到屏幕，逐像素比对深度。匹配时关闭景深、降低辉光，并在中间纹理的透明度通道中记录标记。
2. [glade_grid.glsl](../../assets/shaders/rendering/relink_post/glade_grid.glsl) 以世界原点投影锚定像素格。目标高度 390，720p 对应 2 像素一格，1080p 对应 3 像素一格。主角、村民和场景使用相同的格宽与起点。包含角色像素的格子将平均色的混合强度降至原来的 18%，保留五官和服装线条。界面在 3D 处理完成后绘制。

[角色材质](../../assets/shaders/town/village_character.gdshader)读取当前动画帧，保持固定 Y 轴朝向。村庄里的角色与地面共用树影、日照方向、天空光、云量和灯位。轮廓内侧的明暗根据附近透明像素和光照方向计算。室外用当前帧的透明度沿阳光方向投影，室内按拱窗方向投影。居民脚底叠加接触阴影。

[VillageCharacterLighting](../../scripts/gamelogic/rendering/VillageCharacterLighting.cs) 从现有角色组跟踪主角、村民和信使。每个可见角色独立绑定帧图和材质，退出时还原原材质。跨场景时还原主角尺寸和视口抗锯齿。[六户室内](../art/forest_village_interiors.md)使用相同的目标像素高度，并按各户窗光、壁炉和灯位着色。[室内后处理](../../assets/shaders/town/hearth/glass.gdshader) 根据角色朝向和场景深度取回原始像素，减少窗光覆盖。进屋时暂停屏幕空间抗锯齿，离开时恢复原值。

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
& $Godot --path . --fixed-fps 60 --script res://scripts/tools/art/forest_glade/validate_boundary.gd
```

中间二进制流与布局清单位于 `.godot/glade/`。烘焙会覆盖 forest_glade 下的生成网格、深度贴图、接触阴影、噪声、村庄场景和导航。调整房屋位置时同步关卡中的门口、交互点和落点，再编译小镇目录和更新世界路线。正午深度和接触阴影是固定数据，单独在编辑器里移动投射体后须重新烘焙。

[村界验证](../../scripts/tools/art/forest_glade/validate_boundary.gd) 检查转角闭合、导航顶点和六户入口，再用玩家输入向八个方向跑跳。修改轮廓时同步核对验证路线的起点和起跳时机。另用 `scripts/tools/art/forest_village_interiors/validate_interiors.gd` 检查六户往返和室内交互。再用 GM 切换四种天气、黎明、正午、黄昏和午夜，检查暂停预览及恢复自动调度。
