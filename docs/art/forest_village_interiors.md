# 森林聚落室内与正门

[林隙](../rendering/forest-glade.md)的六栋房屋均可从正门进入。走向室内的“出门”标记即可回到本户门外。落点与触发区分开，避免重复进出。

杂货与待客户沿用原 `world_workshop.tscn`、关卡 ID、地点 ID、传送门身份和仓储对象身份，升级为带起居区的室内仓储。两处储物点和水瓶仍可使用。水瓶的外观改为陶壶。林隙的六处门口使用 0.82 × 1.65 × 0.46 米的 `Area3D` 检测角色，触发区本身没有实体碰撞。各户的装饰家具包含简化碰撞。未给床、炉台等新增生活交互。

## 室内设计

| 室内 | 陈设 | 独立网格三角面合计 |
| --- | --- | ---: |
| 村长家 | 地图桌、书架、墙钟 | 52,986 |
| 杂货铺 | 货架、黄铜秤、提环陶壶与锁扣箱 | 59,840 |
| 铁匠铺 | 石地、铁砧与工具架 | 49,018 |
| 猎采户 | 晾晒架、挂草与采集篮 | 73,826 |
| 东田农舍 | 向日葵、食物篮与备餐桌 | 71,854 |
| 西田农舍 | 织机、线轴与织物 | 56,378 |

每个室内单独加载。表中统计生成的网格，杂货铺两只箱子复用同一份网格。门口与家具碰撞、导航和交互对象由关卡保存。世界登记使用 7 个关卡和 12 条双向往返的单程路线。

## 构图与绘制

[HearthInteriorComponent3D](../../scripts/gamelogic/rendering/HearthInteriorComponent3D.cs) 在 CameraRig 上接续 SceneCameraComponent3D 的跟随。相机偏移 (0, 2.149, 4.78)，距离约 5.24 米，俯角 21°，垂直视场角 39.8°。每户的 PanLimits 限制镜头靠墙范围。进入门口附近时显示出门标记。

- [室内材质](../../assets/shaders/town/hearth/inside.gdshader) 用木纹、织物图案、手绘图集与空间遮蔽贴图给梁柱、家具和地面着色。桌椅和床沿自然遮住脚步。挡住主角上半身时，在重叠区域显示随动画变化的[暖色轮廓](../../assets/shaders/town/covered_actor.gdshaderinc)。
- [角色材质](../../assets/shaders/town/village_character.gdshader) 和室内材质共用窗格投影、灯位、火光波动及世界时钟。主角在地板与地毯上的投影随当前帧变化。室内不加载室外降水表面。
- [窗光后处理](../../assets/shaders/town/hearth/glass.gdshader) 读取深度，绘制光束、浮尘、景深和辉光。角色与陈设按同一张网格取色，像素目标高度与室外同为 390。右上角 GM 或 F8 可切换时间。
- 六户模型场景在 `assets/scenes/environment/forest_village/interiors/hearth/`。五户关卡在 `assets/scenes/levels/forest_village_interiors/`。杂货铺继续用 `assets/scenes/levels/world_workshop.tscn`。其中 Storage、StorageCopy、Bottle 的网格直接挂在交互物体上，移动时随宿主移动。

## 重建与验证

在项目根目录执行。$Godot 指向项目的 Godot 4.8 .NET 可执行文件。运行游戏只需工程内保存的资源。

```powershell
dotnet build yu.csproj
node scripts/tools/art/forest_village_interiors/hearth.mjs
& $Godot --headless --path . --script res://scripts/tools/art/forest_village_interiors/bake_hearth.gd
& $Godot --path . --script res://scripts/tools/art/forest_village_interiors/render_interiors.gd
& $Godot --path . --script res://scripts/tools/art/forest_village_interiors/validate_interiors.gd
```

前两条美术生成命令先将几何、灯位和遮蔽数据写入 `.godot/hearth/`，然后保存网格、材质、贴图和模型场景。只调整着色器时无需重烘几何。旧 Blender 和 GLB 仍是重建关卡碰撞与布局的输入。需要重建关卡宿主时先运行 Blender 的 `build_interiors.py` 生成布局清单，再用 `build_scenes.gd` 挂接当前模型。只更新寻路时使用 `rebuild_navigation.gd`。

后两条命令需要图形设备。总览、各户进门、白天、午夜截图和 `validation.json` 保存在 `.godot/forest-village-interiors/`。验证脚本用真实世界会话从村庄逐户往返，检查落点、导航、构图、光照切换、人物材质还原与杂货铺三处交互。
