extends SceneTree
## Run generate.mjs first. All intermediate float streams are local to .godot.
const TMP := "res://.godot/glade/"
const MODEL := "res://assets/models/environment/forest_glade/"
const TEX := "res://assets/textures/environment/forest_glade/"
const MAT := "res://assets/materials/environment/forest_glade/"
const SCENE := "res://assets/scenes/environment/forest_glade/"
const NAV := "res://assets/resources/world/navigation/forest_glade.tres"
const VILLAGE_UID := "uid://d2sp0rfjgb1wb"
const ORIGIN := Vector3(1.56, 0, 22.62)
const NAV_BAKER := preload("res://scripts/tools/art/forest_village_whitebox/village_navigation.gd")
var village := Node3D.new()
var unit: float

func _initialize() -> void:
	_bake.call_deferred()

func _save(res: Resource, path: String) -> void:
	var err := ResourceSaver.save(res, path, ResourceSaver.FLAG_COMPRESS if path.ends_with(".res") else 0)
	if err != OK:
		push_error("Save failed: " + path + " (" + error_string(err) + ")")
		quit(1)
		return
	res.take_over_path(path)

func _add(parent: Node, node: Node, label: String) -> void:
	node.name = label
	parent.add_child(node)
	node.owner = village

func _map(label: String, side: int, format: Image.Format) -> void:
	var bytes := FileAccess.get_file_as_bytes(TMP + label + ".bin")
	var img := Image.create_from_data(side, side, false, format, bytes)
	_save(ImageTexture.create_from_image(img), TEX + label + ".res")

func _mesh(part: Dictionary) -> ArrayMesh:
	var n := int(part.count)
	var stream := FileAccess.get_file_as_bytes(TMP + part.name + ".bin")
	assert(stream.size() == n * 64, "Truncated " + part.name)
	var data := []
	data.resize(Mesh.ARRAY_MAX)
	data[Mesh.ARRAY_VERTEX] = stream.slice(0, n*12).to_vector3_array()
	data[Mesh.ARRAY_NORMAL] = stream.slice(n*12, n*24).to_vector3_array()
	data[Mesh.ARRAY_COLOR] = stream.slice(n*24, n*40).to_color_array()
	data[Mesh.ARRAY_TEX_UV] = stream.slice(n*40, n*48).to_vector2_array()
	data[Mesh.ARRAY_CUSTOM0] = stream.slice(n*48).to_float32_array()
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, data, [], {},
			Mesh.ARRAY_CUSTOM_RGBA_FLOAT << Mesh.ARRAY_FORMAT_CUSTOM0_SHIFT)
	_save(mesh, MODEL + part.name + ".res")
	return mesh

func _box(body: StaticBody3D, label: String, center: Vector3, size: Vector3, yaw := 0.0) -> CollisionShape3D:
	var node := CollisionShape3D.new()
	var shape := BoxShape3D.new()
	shape.size = size
	node.shape = shape
	node.position = center
	node.rotation.y = yaw
	_add(body, node, label)
	return node

# The same closed outline drives the shoreline art, the floor and the navmesh.
# Local +Y of the extruded polygon becomes +Z on the village ground plane.
func _perimeter(body: StaticBody3D, rim: Array) -> PackedVector2Array:
	var outline := PackedVector2Array()
	for p in rim:
		outline.append(Vector2(p[0], p[1]) * unit)
	var floor_shape := CollisionPolygon3D.new()
	floor_shape.position = ORIGIN + Vector3.DOWN * .215
	floor_shape.rotation.x = PI * .5
	floor_shape.depth = .5
	floor_shape.polygon = outline
	_add(body, floor_shape, "Paving")
	for i in outline.size():
		var a := outline[i]
		var b := outline[(i+1) % outline.size()]
		var edge := b - a
		var mid := (a + b) * .5 + edge.orthogonal().normalized() * .12
		# Overlap the ends so a diagonal jump cannot thread the corners.
		_box(body, "Rim%02d" % i, ORIGIN + Vector3(mid.x, 1.8, mid.y),
				Vector3(edge.length() + .42, 4.2, .34), -edge.angle())
	return outline

func _collision(walls: Array, rim: Array) -> void:
	var body := StaticBody3D.new()
	body.collision_mask = 0
	_add(village, body, "Solids")
	var outline := _perimeter(body, rim)
	var dummy: CollisionShape3D
	for i in walls.size():
		var wall: Array = walls[i]
		var center := Vector3(wall[0], 1.4, wall[1])
		var size := Vector3(2*wall[2], 3.0, 2*wall[3])
		if i >= 11 and not Geometry2D.is_point_in_polygon(Vector2(center.x, center.z) * unit, outline):
			continue
		var yaw := 0.0
		if i < 6:
			# Leave room for the automatic doorway trigger outside the facade.
			center.z -= .10
			size.z -= .20
		if i >= 8 and i <= 10:
			yaw = atan2(size.z, size.x) * (1 if i == 8 else -1)
			size.x = Vector2(size.x, size.z).length() + .13
			size.z = .18
		var shape := _box(body, "Block%03d" % i, ORIGIN + center*unit, size*unit, yaw)
		if i == 7:
			dummy = shape
	_save(NAV_BAKER.new().bake(village), NAV)
	# The live dummy owns its movable parts and its own collider.
	dummy.free()

func _motes(art: Node3D) -> void:
	var positions := PackedVector3Array()
	var uvs := PackedVector2Array()
	for i in 1300:
		var p := Vector3(fmod(i*17.3923, 28)-14, fmod(i*3.98362, 6), fmod(i*7.23123, 30)-25)
		for uv in [Vector2.ZERO, Vector2.RIGHT, Vector2.ONE, Vector2.ONE, Vector2.DOWN, Vector2.ZERO]:
			positions.append(p)
			uvs.append(uv)
	var data := []
	data.resize(Mesh.ARRAY_MAX)
	data[Mesh.ARRAY_VERTEX] = positions
	data[Mesh.ARRAY_TEX_UV] = uvs
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, data)
	_save(mesh, MODEL + "Motes.res")
	var motes := MeshInstance3D.new()
	motes.mesh = mesh
	motes.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	motes.material_override = load(MAT + "motes.tres")
	motes.extra_cull_margin = 1.5
	_add(art, motes, "Motes")

func _bake() -> void:
	var layout: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(TMP + "layout.json"))
	unit = layout.scale
	for dir in [TEX, MODEL, SCENE]:
		DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(dir))
	_map("sun", 3072, Image.FORMAT_R16)
	_map("noise", 256, Image.FORMAT_R8)
	_map("contact", 2048, Image.FORMAT_R8)
	var surface := load(MAT + "village.tres") as ShaderMaterial
	assert(surface != null)
	village.name = "Village"
	root.add_child(village)
	var art := Node3D.new()
	_add(village, art, "Art")
	art.position = ORIGIN
	art.scale = Vector3.ONE * unit
	for part in layout.meshes:
		var mesh := _mesh(part)
		if part.name in ["Base", "Post", "Arm"]:
			continue
		var item := MeshInstance3D.new()
		item.position = Vector3(part.pivot[0], part.pivot[1], part.pivot[2])
		item.mesh = mesh
		item.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_DOUBLE_SIDED
		if part.name.begins_with("Meadow") or part.name in [
				"Path", "Verge", "Wildflowers", "Ridgeline", "FirWoods", "Lagoon", "Cascade", "Reeds"]:
			item.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		item.material_override = surface
		item.extra_cull_margin = .12
		_add(art, item, part.name)
	_motes(art)
	_collision(layout.walls, layout.rim)
	var packed := PackedScene.new()
	var result := packed.pack(village)
	assert(result == OK)
	var village_path := SCENE + "village.tscn"
	_save(packed, village_path)
	# A game-mode --script bake has no editor UID callback.
	var uid_error := ResourceSaver.set_uid(village_path, ResourceUID.text_to_id(VILLAGE_UID))
	assert(uid_error == OK, "Cannot preserve the village scene UID")
	print("Glade baked: ", art.get_child_count(), " render batches")
	quit()
