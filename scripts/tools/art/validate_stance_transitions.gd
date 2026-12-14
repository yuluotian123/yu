extends SceneTree

func _initialize() -> void:
	quit(0 if _validate() else 1)

func _validate() -> bool:
	var meta := "res://assets/resources/sprites/amber_fox_style_v2/greatsword_stance_transition/"
	var textures := "res://assets/textures/sprites/amber_fox_style_v2/greatsword_stance_transition/"
	var manifest: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(meta + "manifest.json"))
	var expected_frames := int(manifest.whole_figure_frames_verified)
	assert(expected_frames == 120)
	var frames := load(meta + "sprite_frames.tres") as SpriteFrames
	assert(frames != null and frames.get_animation_names().size() == 6)
	var entries := load(meta + "breath_entries.tres") as SpriteFrames
	assert(entries != null and entries.get_animation_names().size() == 12)
	var entry_sheet := read_png(textures + "breath-entries.png")
	var checked_entries := 0
	var checked := 0
	var endpoints := 0
	var fps_by_clip := {}
	var weapon: Resource = load("res://assets/resources/weapons/greatsword.tres")
	assert(weapon.get("StanceParryFrames") == Vector2i(int(manifest.parry_frames[0]), int(manifest.parry_frames[1])))
	for clip: Dictionary in manifest.clips:
		var animation := StringName(clip.name)
		assert(not fps_by_clip.has(animation) and animation == "stance_%s_to_%s" % [clip["from"], clip.to])
		var count := int(clip.frames)
		var fps := float(clip.fps)
		fps_by_clip[animation] = fps
		var folder := textures + String(clip.pair) + "/"
		var atlas := load(folder + "transition-atlas.png") as Texture2D
		assert(count == clip.records.size() and frames.get_frame_count(animation) == count)
		assert(is_equal_approx(frames.get_animation_speed(animation), fps))
		assert(frames.get_animation_loop_mode(animation) == SpriteFrames.LOOP_NONE)
		for phase in range(2):
			var alternate := StringName("%s_breath_%d" % [animation, phase + 1])
			assert(entries.get_frame_count(alternate) == 2)
			assert(is_equal_approx(entries.get_animation_speed(alternate), fps))
			assert(entries.get_animation_loop_mode(alternate) == SpriteFrames.LOOP_NONE)
			for n in range(2):
				var data: Array = clip.entry_regions[phase][n]
				var bounds := Rect2i(int(data[0]),int(data[1]),int(data[2]),int(data[3]))
				var entry := entries.get_frame_texture(alternate, n) as AtlasTexture
				assert(entry.filter_clip and is_equal_approx(entries.get_frame_duration(alternate, n), 1.0))
				assert(entry.get_size() == Vector2(320, 384) and Rect2i(entry.region) == bounds)
				assert(entry.margin == Rect2(int(data[4]), int(data[5]), 320 - bounds.size.x, 384 - bounds.size.y))
				if not pixels_match(entry.get_image(), entry_sheet.get_region(bounds)):
					push_error("切段呼吸衔接与原图不一致 %s %d" % [alternate, n])
					return false
				checked_entries += 1
		for n in range(count):
			var path := folder + "frames/" + String(clip.prefix) + "_%03d.png" % n
			var record: Dictionary = clip.records[n]
			assert(FileAccess.get_sha256(path) == record.sha256)
			var expected := read_png(path)
			var texture := frames.get_frame_texture(animation, n) as AtlasTexture
			var region: Array = record.atlas_region
			assert(texture.filter_clip and texture.atlas == atlas and texture.region == Rect2(region[0], region[1], region[2], region[3]))
			var actual := texture.get_image()
			assert(actual.get_size() == Vector2i(320, 384))
			assert(is_equal_approx(frames.get_frame_duration(animation, n), 1.0))
			if not pixels_match(actual, expected):
				push_error("切段帧与源 PNG 不一致 %s %d" % [animation, n])
				return false
			if n == 0 or n == count - 1:
				var stance := String(clip["from"] if n == 0 else clip.to)
				var idle := read_png("res://assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/" + stance + "/frames/idle_000.png")
				if not pixels_match(actual, idle) or expected.get_data() != idle.get_data():
					push_error("切段端点与待机不一致 %s %d" % [animation, n])
					return false
				endpoints += 1
			checked += 1
	assert(checked == expected_frames and checked_entries == 24 and endpoints == 12)
	var report := {"ok": true, "directed_edges": fps_by_clip.size(), "checked_frames": checked, "fps": fps_by_clip,
		"breathing_entries": checked_entries, "visible_rgb_and_alpha_exact": true,
		"idle_endpoints_exact": true, "idle_endpoints": endpoints, "frame_size": [320, 384]}
	var report_dir := "res://.godot/art-validation/greatsword_stance_transition/"
	DirAccess.make_dir_recursive_absolute(report_dir)
	var output := FileAccess.open(report_dir + "godot-validation.json", FileAccess.WRITE)
	assert(output != null)
	output.store_string(JSON.stringify(report, "  ") + "\n")
	print("TRANSITION_IMPORT_CHECK: " + JSON.stringify(report))
	return true

func read_png(path: String) -> Image:
	var decoded := Image.new()
	var err := decoded.load_png_from_buffer(FileAccess.get_file_as_bytes(path))
	return decoded if err == OK else null

func pixels_match(actual: Image, expected: Image) -> bool:
	if actual == null or expected == null or actual.get_size() != expected.get_size():
		return false
	actual.convert(Image.FORMAT_RGBA8)
	expected.convert(Image.FORMAT_RGBA8)
	var a := actual.get_data()
	var b := expected.get_data()
	for i in range(0, b.size(), 4):
		if a[i + 3] != b[i + 3]:
			return false
		if b[i + 3] > 0:
			if a[i] != b[i] or a[i + 1] != b[i + 1] or a[i + 2] != b[i + 2]:
				return false
	return true
