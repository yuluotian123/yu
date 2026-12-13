extends SceneTree

func _initialize() -> void:
	quit(0 if _validate() else 1)

func _validate() -> bool:
	var meta := "res://assets/resources/sprites/amber_fox_style_v2/greatsword_stance_idle/"
	var frames := load(meta + "sprite_frames.tres") as SpriteFrames
	assert(frames != null)
	assert(frames.get_animation_names() == PackedStringArray(["idle_high","idle_low","idle_mid"]))
	var clips: Array = JSON.parse_string(FileAccess.get_file_as_string(meta + "clips.json"))
	var manifest: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(meta + "manifest.json"))
	assert(clips.size() == 3 and manifest.clips.size() == 3)
	var seen := {}
	var checked := 0
	for index in range(clips.size()):
		var clip: Dictionary = clips[index]
		var name := StringName(clip.animation)
		assert(not seen.has(name) and frames.has_animation(name))
		seen[name] = true
		var entry: Dictionary = manifest.clips[index]
		assert(entry.animation == clip.animation and entry.frames == clip.frames and entry.texture_directory == clip.texture_directory)
		var count := 38
		assert(frames.get_frame_count(name) == count and int(clip.frames) == count)
		assert(frames.get_animation_speed(name) == 24.0 and clip.fps == 24.0)
		assert(frames.get_animation_loop_mode(name) == SpriteFrames.LOOP_LINEAR and clip.loop)
		var config := ConfigFile.new()
		assert(config.load("res://" + String(clip.texture_directory) + "/idle-atlas.png.import") == OK)
		var settings := {"compress/mode":0, "mipmaps/generate":false, "process/fix_alpha_border":true, "detect_3d/compress_to":0}
		for opt: String in settings:
			assert(config.get_value("params", opt) == settings[opt])
		for n in range(count):
			assert(frames.get_frame_duration(name, n) == 1.0)
			var texture := frames.get_frame_texture(name, n) as AtlasTexture
			assert(texture.atlas.get_size() == Vector2(2560,1920))
			assert(texture.region == Rect2(n % 8 * 320, floori(n / 8.0) * 384, 320, 384))
			var actual := texture.get_image()
			var expected := Image.load_from_file("res://" + String(clip.texture_directory) + "/frames/idle_%03d.png" % n)
			assert(actual.get_size() == Vector2i(320,384))
			actual.convert(Image.FORMAT_RGBA8)
			expected.convert(Image.FORMAT_RGBA8)
			assert(actual.get_data() == expected.get_data(), "%s F%d RGBA mismatch" % [name,n])
			checked += 1
	var runtime := load("res://assets/resources/sprites/amber_fox_style_v2/greatsword_v4/sprite_frames.tres") as SpriteFrames
	assert(runtime != null and runtime.has_animation(&"attack") and runtime.has_animation(&"run"))
	assert(not runtime.has_animation(&"idle"))
	var report := {"ok":true,"checked_frames":checked,"animations":frames.get_animation_names(),"frame_size":[320,384],"rgba_exact":true,"runtime_resource_loadable":true,"runtime_replaced":true}
	var report_dir := "res://.godot/art-validation/greatsword_stance_idle/"
	DirAccess.make_dir_recursive_absolute(report_dir)
	var out := FileAccess.open(report_dir + "godot-validation.json",FileAccess.WRITE)
	assert(out != null)
	out.store_string(JSON.stringify(report,"  ") + "\n")
	print(JSON.stringify(report))
	return true
