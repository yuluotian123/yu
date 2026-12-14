extends SceneTree

const TRUTH := "res://.godot/animation-overhaul-v2/unified-v8/unified_v8_summary.json"
# Cel count, total milliseconds, last pose shared with the next attack.
const EXPECTED := {
	"attack_high_1":[49,1908,28], "attack_high_2":[36,1397,14], "attack_high_3":[48,1903,-1],
	"attack_mid_1":[32,1675,10], "attack_mid_2":[19,1114,9], "attack_mid_3":[35,1993,-1],
	"attack_low_1":[27,1374,11], "attack_low_2":[24,1296,8], "attack_low_3":[29,1786,-1]
}

func _initialize() -> void:
	quit(0 if _validate() else 1)

func _validate() -> bool:
	var meta := "res://assets/resources/sprites/amber_fox_style_v2/greatsword_stance_attack/"
	var textures := "res://assets/textures/sprites/amber_fox_style_v2/greatsword_stance_attack/"
	var manifest: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(meta + "manifest.json"))
	var frames := load(meta + "sprite_frames.tres") as SpriteFrames
	var idle := load(meta.replace("stance_attack", "stance_idle") + "sprite_frames.tres") as SpriteFrames
	var names := PackedStringArray(EXPECTED.keys())
	names.sort()
	assert(frames != null and frames.get_animation_names() == names and manifest.clips.size() == 9)
	var truth: Dictionary = {}
	if FileAccess.file_exists(TRUTH):
		truth = JSON.parse_string(FileAccess.get_file_as_string(TRUTH)).attacks
		assert(truth.size() == EXPECTED.size() and truth.has_all(EXPECTED.keys()))
	var guards := {}
	for stance: String in ["high", "mid", "low"]:
		var name := StringName("idle_" + stance)
		assert(idle.get_frame_count(name) == 38 and idle.get_animation_speed(name) == 24.0)
		assert(idle.get_animation_loop_mode(name) == SpriteFrames.LOOP_LINEAR)
		for i in range(38):
			assert(idle.get_frame_duration(name, i) == 1.0 and idle.get_frame_texture(name, i).get_size() == Vector2(320,384))
		var guard := idle.get_frame_texture(name, 0).get_image()
		var padded := Image.create_empty(512, 384, false, Image.FORMAT_RGBA8)
		padded.blit_rect(guard, Rect2i(Vector2i.ZERO, guard.get_size()), Vector2i(96, 0))
		guards[stance] = padded.get_data()

	var entries := load(meta + "breath_entries.tres") as SpriteFrames
	var extras: Dictionary = manifest.breath_entries
	assert(entries != null and extras.records.size() == 3)
	assert(FileAccess.get_sha256("res://" + String(extras.source)) == extras.source_sha256)
	assert(FileAccess.get_sha256("res://" + String(extras.atlas)) == extras.atlas_sha256)
	var raw_entry := Image.load_from_file("res://" + String(extras.atlas))
	for rec: Dictionary in extras.records:
		var part := raw_entry.get_region(Rect2i(int(rec.atlas_region[0]), 0, 512, 384))
		assert(_rgba_hash(part.get_data()) == rec.rgba_sha256)
		part.premultiply_alpha()
		var slot := int(rec.frame) - 1
		assert(entries.get_frame_texture(rec.clip, slot).get_image().get_data() == part.get_data())
		assert(is_equal_approx(entries.get_frame_duration(rec.clip, slot), frames.get_frame_duration(rec.clip, slot + 1)))

	var checked := 0
	var guard_seams := 0
	var branch_seams := 0
	var durations := {}
	var strikes := {}
	for clip: Dictionary in manifest.clips:
		var animation := String(clip.name)
		assert(EXPECTED.has(animation) and not durations.has(animation))
		assert(animation == "attack_" + clip.key and clip.key == "%s_%d" % [clip.stance,clip.step])
		var wanted: int = EXPECTED[animation][0]
		var seam: int = EXPECTED[animation][2]
		var folder := textures + String(clip.key) + "/"
		var source: Dictionary = truth.get(animation, {})
		assert(frames.get_animation_speed(animation) == 24.0 and clip.speed == 24 and clip.runtime_fps == 24 and clip.fps == 24)
		assert(frames.get_animation_loop_mode(animation) == SpriteFrames.LOOP_NONE and not clip.loop)
		assert(frames.get_frame_count(animation) == wanted and clip.frames == wanted and clip.runtime_frames == wanted)
		assert(clip.records.size() == wanted and clip.exposures_ms.size() == wanted and clip.duration_weights_at_24fps.size() == wanted)
		for path: String in ["attack-atlas.png", "attack.apng", "sources/attack.apng", "sources/attack.aseprite"]:
			assert(FileAccess.get_sha256(folder + path) == clip.sha256[path], folder + path)
		var atlas := (frames.get_frame_texture(animation, 0) as AtlasTexture).atlas
		assert(atlas.get_size() == Vector2(8 * 512, ceili(wanted / 8.0) * 384))
		var raw := Image.new()
		assert(raw.load_png_from_buffer(FileAccess.get_file_as_bytes(folder + "attack-atlas.png")) == OK)
		assert(raw.get_format() == Image.FORMAT_RGBA8 and _rgba_hash(raw.get_data()) == clip.rgba_sha256)
		# Audit the original RGBA separately from Godot's premultiplied texture.
		var imported := atlas.get_image()
		var premultiplied := raw.duplicate() as Image
		premultiplied.premultiply_alpha()
		assert(imported.get_data() == premultiplied.get_data(), animation + " imported atlas")
		var config := ConfigFile.new()
		assert(config.load(folder + "attack-atlas.png.import") == OK)
		var settings := {"compress/mode":0, "mipmaps/generate":false, "process/fix_alpha_border":true, "process/premult_alpha":true, "detect_3d/compress_to":0}
		for opt: String in settings:
			assert(config.get_value("params", opt) == settings[opt])
		var start_ms := 0
		var seconds := 0.0
		for n in range(wanted):
			var record: Dictionary = clip.records[n]
			var path := folder + "frames/attack_%03d.png" % n
			var expected := Image.load_from_file(path)
			var texture := frames.get_frame_texture(animation, n) as AtlasTexture
			assert(texture.atlas == atlas and texture.region == Rect2(n % 8 * 512, floori(n / 8.0) * 384, 512, 384))
			expected.convert(Image.FORMAT_RGBA8)
			var region := Rect2i(texture.region)
			var pixels := raw.get_region(region).get_data()
			assert(pixels == expected.get_data() and _rgba_hash(pixels) == record.rgba_sha256, "%s F%d RGBA mismatch" % [animation,n])
			expected.premultiply_alpha()
			assert(texture.get_image().get_data() == expected.get_data(), "%s F%d imported RGBA mismatch" % [animation,n])
			assert(FileAccess.get_sha256(path) == record.sha256)
			assert(record.frame == n and record.runtime_first_frame == n and record.runtime_frames == 1)
			assert(record.start_ms == start_ms and clip.starts_ms[n] == start_ms)
			var weight := float(record.duration_ms) * 0.024
			assert(clip.exposures_ms[n] == record.duration_ms and absf(clip.duration_weights_at_24fps[n] - weight) < 0.000001)
			assert(absf(frames.get_frame_duration(animation,n) - weight) < 0.000001)
			if not truth.is_empty():
				assert(source.exposures_ms[n] == record.duration_ms and source.duration_weights_at_24fps[n] == clip.duration_weights_at_24fps[n])
				var audit: Dictionary = source.frame_audit[n]
				assert(audit.frame == n and audit.start_ms == start_ms and audit.exposure_ms == record.duration_ms)
				assert(audit.rgba_sha256 == record.rgba_sha256 and audit.sha256 == record.sha256)
				assert(audit.bbox == record.bbox and record.bounds == audit.bbox and audit.opaque_px2 == record.opaque_px2)
				var original := TRUTH.get_base_dir() + "/attacks/%s/frames/f%02d.png" % [animation,n]
				assert(FileAccess.get_sha256(original) == record.sha256)
			if (clip.step == 1 and n == 0) or n == wanted - 1:
				assert(pixels == guards[clip.stance], animation + " guard seam")
				guard_seams += 1
			if n == seam:
				assert(clip.next_attack == "attack_%s_%d" % [clip.stance, int(clip.step) + 1])
				assert(pixels == frames.get_frame_texture(clip.next_attack, 0).get_image().get_data(), animation + " combo seam")
				branch_seams += 1
			start_ms += int(record.duration_ms)
			seconds += frames.get_frame_duration(animation,n) / 24.0
			checked += 1
		assert(start_ms == EXPECTED[animation][1] and clip.duration_ms == start_ms)
		assert(absf(seconds * 1000 - start_ms) < 0.001 and absf(seconds - clip.duration) < 0.000001)
		assert(clip.records[int(clip.impact_frame)].start_ms == clip.hit_start_ms)
		if seam >= 0:
			assert(clip.records[int(clip.combo_branch_frame)].start_ms == roundi(clip.combo_branch_s * 1000))
		durations[animation] = start_ms
		strikes[clip.key] = {"impact_frame":clip.impact_frame, "hit_start_ms":clip.hit_start_ms}
	assert(checked == 299 and guard_seams == 12 and branch_seams == 6)
	var report := {"ok":true, "checked_frames":checked, "runtime_frames":checked, "frame_size":[512,384],
		"unified_source_clips":truth.size(), "entry_variants":extras.records.size(), "guard_seams":guard_seams, "branch_seams":branch_seams,
		"source_rgba_exact":true, "import_premultiplied_rgba_exact":true, "guard_and_branch_seams_exact":true,
		"one_shot":true, "runtime_exposures_exact":true,
		"durations_ms":durations, "strikes":strikes}
	var report_dir := "res://.godot/art-validation/greatsword_stance_attack/"
	DirAccess.make_dir_recursive_absolute(report_dir)
	var file := FileAccess.open(report_dir + "godot-validation.json",FileAccess.WRITE)
	assert(file != null)
	file.store_string(JSON.stringify(report,"  ")+"\n")
	print("ATTACK_IMPORT_CHECK: "+JSON.stringify(report))
	return true

func _rgba_hash(bytes: PackedByteArray) -> String:
	var hash := HashingContext.new()
	hash.start(HashingContext.HASH_SHA256)
	hash.update(bytes)
	return hash.finish().hex_encode()
