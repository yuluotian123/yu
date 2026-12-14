extends SceneTree
## Run from the project root with --fixed-fps 60 --script res://scripts/tools/art/forest_glade/validate_boundary.gd.
## The level's native CharacterBody3D must stop inside the same polygon that was used for navigation.
const LEVEL := "res://assets/scenes/levels/forest_town_level.tscn"
const APPROACHES := [
	[Vector2(-.65, 2.36), "back"], [Vector2(4.1, -23.6), "forward"],
	[Vector2(9, -11.51), "right"], [Vector2(-10.67, -6.22), "left"],
	[Vector2(7.12, -.51), "right", "back"], [Vector2(-5.6, 1.1), "left", "back"],
	[Vector2(8.6, -21.92), "right", "forward"], [Vector2(-11.91, -19.61), "left", "forward"]
]

var player: Node3D
var body: CharacterBody3D
var outline: PackedVector2Array
var failures := 0

func _initialize() -> void:
	run.call_deferred()

func check(ok: bool, description: String) -> void:
	if not ok:
		push_error(description)
		failures += 1

func ground(p: Vector3) -> Vector2:
	return Vector2(p.x, p.z)

func gap(p: Vector2) -> float:
	var d := INF
	for i in outline.size():
		d = minf(d, p.distance_to(Geometry2D.get_closest_point_to_segment(p, outline[i-1], outline[i])))
	return d

func try_jump(art: Node3D, route: Array) -> void:
	var start := art.to_global(Vector3(route[0].x, .6, route[0].y))
	player.global_position = start
	body.global_position = start
	body.velocity = Vector3.ZERO
	player.reset_physics_interpolation()
	body.reset_physics_interpolation()
	for i in 12:
		await physics_frame
	var actions := route.slice(1)
	for action in actions:
		Input.action_press("player_move_" + action)
	var peak := 0.0
	var inside := true
	var closest := INF
	var air_gap := INF
	for i in 103:
		if i == 32:
			Input.action_press("player_jump")
		if i == 64:
			Input.action_release("player_jump")
		await physics_frame
		var p := ground(body.global_position)
		inside = inside and Geometry2D.is_point_in_polygon(p, outline)
		closest = minf(closest, gap(p))
		if body.global_position.y - start.y > .18:
			air_gap = minf(air_gap, gap(p))
		peak = maxf(peak, body.global_position.y - start.y)
	for action in actions:
		Input.action_release("player_move_" + action)
	var label := "+".join(actions)
	print("BOUNDARY ", label, " nearest=", snappedf(closest, .001), " rise=", snappedf(peak, .001), " midair=", snappedf(air_gap, .001), " end=", ground(body.global_position))
	check(inside and body.is_on_floor(), label + " escaped or failed to land")
	check(peak > .44 and closest < .47 and air_gap < .55, label + " did not reach the boundary in a real jump")

func run() -> void:
	change_scene_to_file(LEVEL)
	for i in 600:
		await process_frame
		if root.has_node("WorldSessionRoot/Actors/Player"):
			break
	player = root.get_node_or_null("WorldSessionRoot/Actors/Player")
	if not player:
		push_error("Forest player did not spawn")
		quit(1)
		return
	body = player.get_node("PhysicsBody")
	for i in 38:
		await physics_frame
	var floor_shape: CollisionPolygon3D = current_scene.get_node("Village/Solids/Paving")
	for p in floor_shape.polygon:
		outline.append(ground(floor_shape.to_global(Vector3(p.x, p.y, 0))))
	# Every authored edge needs a closed collider, even behind the houses.
	for i in outline.size():
		var blocker: CollisionShape3D = floor_shape.get_parent().get_node("Rim%02d" % i)
		var bounds: Vector3 = (blocker.shape as BoxShape3D).size * .5
		for corner in [outline[i], outline[(i+1)%outline.size()]]:
			for height in [.1, 1.6]:
				var local := blocker.to_local(Vector3(corner.x, height, corner.y)).abs()
				check(not blocker.disabled and local.x < bounds.x and local.y < bounds.y and local.z < bounds.z,
					"Open perimeter near " + blocker.name)
	var region: NavigationRegion3D = current_scene.get_node("World/NavigationRegion3D")
	var nav := region.get_navigation_map()
	var vertices := region.navigation_mesh.vertices
	check(vertices.size() > 0, "Empty navigation mesh")
	for v in vertices:
		check(Geometry2D.is_point_in_polygon(ground(region.to_global(v)), outline), "Exterior walkable island at " + str(v))
	var houses := get_nodes_in_group("forest_house_entrance")
	check(houses.size() == 6, "Expected six entrances")
	for house in houses:
		var dest: Vector3 = house.get_node("UsePosition").global_position
		var path := NavigationServer3D.map_get_path(nav, player.global_position, dest, true)
		check(not path.is_empty() and ground(path[-1]).distance_to(ground(dest)) < .42, "Cannot reach " + house.name)
	for route in APPROACHES:
		await try_jump(current_scene.get_node("Village/Art"), route)
	print("BOUNDARY_CHECKS approaches=", APPROACHES.size(), " nav_vertices=", vertices.size(), " homes=", houses.size(), " failures=", failures)
	quit(1 if failures else 0)
