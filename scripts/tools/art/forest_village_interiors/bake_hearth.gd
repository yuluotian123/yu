extends SceneTree
## Run hearth.mjs first, then use --headless --script with this file.
const TMP := "res://.godot/hearth/"
const GEO := "res://assets/models/environment/forest_village/interiors/hearth/"
const TEX := "res://assets/textures/environment/forest_village/interiors/"
const ART := "res://assets/scenes/environment/forest_village/interiors/hearth/"
const MATERIALS := "res://assets/materials/environment/forest_village/interiors/hearth/"
const NOISE := "res://assets/textures/environment/forest_glade/noise.res"
const ATLAS := "res://assets/textures/environment/forest_village/houses/painterly_house_atlas_v3"
const SHADERS := "res://assets/shaders/town/hearth/"

func _initialize() -> void:
	run.call_deferred()

func write_res(item: Resource, path: String) -> void:
	var status := ResourceSaver.save(item, path, ResourceSaver.FLAG_COMPRESS if path.ends_with(".res") else 0)
	assert(status == OK, path)
	item.take_over_path(path)

func vec(v: Array) -> Vector3:
	return Vector3(v[0], v[1], v[2])

func new_mesh(room: String, part: Dictionary, mat: ShaderMaterial) -> MeshInstance3D:
	var id: String = room+"."+part.label
	var n := int(part.count)
	var stream := FileAccess.get_file_as_bytes(TMP+id+".bin")
	assert(stream.size()==n*52, id)
	var data := []
	data.resize(Mesh.ARRAY_MAX)
	var vertices := stream.slice(0,n*12).to_vector3_array()
	data[Mesh.ARRAY_VERTEX] = vertices
	data[Mesh.ARRAY_NORMAL] = stream.slice(n*12,n*24).to_vector3_array()
	data[Mesh.ARRAY_COLOR] = stream.slice(n*24,n*40).to_color_array()
	data[Mesh.ARRAY_TEX_UV] = stream.slice(n*40,n*48).to_vector2_array()
	data[Mesh.ARRAY_CUSTOM0] = stream.slice(n*48).to_float32_array()
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, data, [], {}, Mesh.ARRAY_CUSTOM_R_FLOAT << Mesh.ARRAY_FORMAT_CUSTOM0_SHIFT)
	mesh.surface_set_material(0,mat)
	write_res(mesh,GEO+id+".res")
	var visual := MeshInstance3D.new()
	visual.name = part.label
	visual.mesh = mesh
	visual.position = vec(part.pivot)
	return visual

func run() -> void:
	for path in [GEO,TEX,ART,MATERIALS]:
		DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(path))
	var manifest: Array = JSON.parse_string(FileAccess.get_file_as_string(TMP+"rooms.json"))
	assert(manifest.size()==6)
	for room: Dictionary in manifest:
		var id: String = room.name
		var bytes := FileAccess.get_file_as_bytes(TMP+id+".occlusion.bin")
		var volume := ImageTexture.create_from_image(Image.create_from_data(896,768,false,Image.FORMAT_RG8,bytes))
		write_res(volume,TEX+id+".res")
		var mat := ShaderMaterial.new()
		mat.shader = load(SHADERS+"inside.gdshader")
		mat.set_shader_parameter("day",1.0)
		mat.set_shader_parameter("dusk",0.0)
		mat.set_shader_parameter("hero",Vector3(0,.5,0))
		mat.set_shader_parameter("patterns",load(NOISE))
		mat.set_shader_parameter("surface",load(ATLAS+".res"))
		mat.set_shader_parameter("relief",load(ATLAS+"_normal.res"))
		mat.set_shader_parameter("use_normal_texture",true)
		mat.set_shader_parameter("cavity",volume)
		mat.set_shader_parameter("bounds",Vector2(room.w*.5,room.d*.5))
		mat.set_shader_parameter("accents",PackedVector3Array([vec(room.accent),vec(room.contrast),vec(room.gilt)]))
		var lamps := PackedVector4Array()
		for point in room.lights:
			lamps.push_back(Vector4(point[0],point[1],point[2],point[3]))
		assert(lamps.size()<=8)
		lamps.resize(8)
		mat.set_shader_parameter("lamps",lamps)
		write_res(mat,MATERIALS+id+".tres")
		var model := new_mesh(id,room.meshes[0],mat)
		model.name = "Model"
		for part: Dictionary in room.meshes.slice(1):
			var item := new_mesh(id,part,mat)
			if part.interactive:
				item.free()
				continue
			model.add_child(item)
			item.owner = model
		var finish := ShaderMaterial.new()
		finish.shader = load(SHADERS+"glass.gdshader")
		finish.render_priority = 98
		finish.set_shader_parameter("day",1.0)
		finish.set_shader_parameter("dusk",0.0)
		finish.set_shader_parameter("hero",Vector3(0,.5,0))
		finish.set_shader_parameter("back_wall",-room.d*.5)
		finish.set_shader_parameter("noise_map",load(NOISE))
		var film := MeshInstance3D.new()
		film.name = "WindowLight"
		film.mesh = QuadMesh.new()
		film.mesh.size = Vector2(2,2)
		film.material_override = finish
		film.extra_cull_margin = 32.
		film.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		model.add_child(film)
		film.owner = model
		var scene := PackedScene.new()
		assert(scene.pack(model)==OK)
		write_res(scene,ART+id+".tscn")
		print("HEARTH_BAKED ",id," ",room.meshes.size()," meshes")
		model.free()
	quit()
