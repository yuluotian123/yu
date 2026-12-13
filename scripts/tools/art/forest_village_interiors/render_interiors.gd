extends SceneTree
## Render the authored rooms with their saved lights, without starting six sessions.
const OUT := "res://.godot/forest-village-interiors/"
func _initialize() -> void:
	run.call_deferred()
func run() -> void:
	root.size = Vector2i(1200,800)
	root.content_scale_size = root.size
	Engine.max_fps = 60
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT))
	var rooms := DirAccess.get_files_at("res://assets/scenes/environment/forest_village/interiors/hearth/")
	var names: Array[String] = []
	for file in rooms:
		if file.ends_with(".tscn"):
			names.append(file.get_basename())
	names.sort()
	assert(names.size()==6)
	var sheet := Image.create_empty(1200,534,false,Image.FORMAT_RGB8)
	for index: int in names.size():
		var id := names[index]
		var path: String = "res://assets/scenes/levels/world_workshop.tscn" if id == "02_host" else "res://assets/scenes/levels/forest_village_interiors/"+id+".tscn"
		var authored: Node3D = load(path).instantiate()
		var stage := Node3D.new()
		for name_: String in ["Interior","EnvironmentRig"]:
			var child := authored.get_node(name_)
			child.owner = null
			authored.remove_child(child)
			stage.add_child(child)
		if id == "02_host":
			for name_: String in ["Storage","StorageCopy","Bottle"]:
				var item: Node3D = authored.get_node(name_)
				var body: Node3D = item.get_node("Body").duplicate()
				body.transform = item.transform*body.transform
				stage.add_child(body)
		var camera: Camera3D = authored.get_node("CameraRig/Camera3D").duplicate()
		stage.add_child(camera)
		authored.free()
		root.add_child(stage)
		camera.current = true
		var label := Label.new()
		label.text = id
		label.position = Vector2(24,18)
		label.add_theme_font_size_override("font_size",24)
		root.add_child(label)
		for i: int in 12: await process_frame
		await RenderingServer.frame_post_draw
		var image := root.get_texture().get_image()
		assert(image.save_png(OUT+id+"_overview.png") == OK)
		image.resize(400,267,Image.INTERPOLATE_LANCZOS)
		sheet.blit_rect(image,Rect2i(0,0,400,267),Vector2i((index%3)*400,floori(index/3.0)*267))
		label.free()
		stage.free()
	assert(sheet.save_png(OUT+"rooms_overview.png") == OK)
	print("FOREST_INTERIORS_RENDERED six saved rooms")
	quit()
