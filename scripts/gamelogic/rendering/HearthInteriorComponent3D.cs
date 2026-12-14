using Framework;
using Godot;

namespace GameLogic;

/// <summary>Keep the foreground threshold inside the frame and light each room from the world clock.</summary>
[Tool, GlobalClass]
public partial class HearthInteriorComponent3D : Component3D
{
    public override int Priority => ComponentPriority.VFX - 2;
    [Export] public Vector2 PanLimits { get; set; } = new(1.27f, .67f);
    private SceneCameraComponent3D _frame;
    private WorldClock _clock;
    private ShaderMaterial _paint, _finish;
    private VillageCharacterLighting _lighting;
    private Label3D _exit;
    private Vector3 _center;
    private Viewport _viewport;
    private Viewport.ScreenSpaceAAEnum _previousAA;

    public override void OnInit()
    {
        _frame = Owner.GetComponent<SceneCameraComponent3D>();
        _clock = ModuleSystem.GetModule<ITimeOfDayModule>().Clock;
        _center = Owner.GetNode<Marker3D>("../CameraFramingTarget").GlobalPosition;
        _exit = Owner.GetNode<Label3D>("../ExitSign");
        var room = Owner.GetNode<MeshInstance3D>("../Interior/Model");
        var film = room.GetNode<MeshInstance3D>("WindowLight");
        _paint = (ShaderMaterial)room.GetActiveMaterial(0).Duplicate();
        _lighting = new VillageCharacterLighting(_paint, true);
        _finish = (ShaderMaterial)film.MaterialOverride.Duplicate();
        // The room finish already resolves the grid. A second edge filter
        // would blend fine facial features back into adjacent texels.
        _viewport = Owner.GetViewport();
        _previousAA = _viewport.ScreenSpaceAA;
        _viewport.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Disabled;
        // The interactive meshes stay on their world hosts, including when a prop is hidden or moved.
        foreach (string prop in new[] { "Storage", "StorageCopy", "Bottle" })
            if (Owner.GetNodeOrNull<MeshInstance3D>($"../{prop}/Body/Mesh") is { } mesh)
                mesh.MaterialOverride = _paint;
        room.MaterialOverride = _paint;
        foreach (Node part in room.GetChildren())
            if (part is MeshInstance3D item) item.MaterialOverride = item == film ? _finish : _paint;
    }

    public override void OnUpdate(double delta)
    {
        var camera = _frame.SceneCamera;
        if (camera == null || !_frame.HasShot) return;
        var center = _center + _frame.CameraOffset;
        var shift = camera.GlobalPosition - center;
        var limits = new Vector3(PanLimits.X, .12f, PanLimits.Y);
        camera.GlobalPosition = center + shift.Clamp(-limits, limits);

        var target = _frame.FollowTarget;
        var hero = target == null ? _center : target.GetGlobalTransformInterpolated().Origin;
        float sun = Mathf.Cos(((float)_clock.State.Hour - 12f) * Mathf.Pi / 12f);
        float day = Mathf.SmoothStep(-.18f, .38f, sun);
        float dusk = 1f - Mathf.SmoothStep(.02f, .39f, Mathf.Abs(sun));
        _paint.SetShaderParameter("hero", hero);
        _finish.SetShaderParameter("hero", hero);
        var player = ModuleSystem.GetModule<IWorldModule>().Player;
        var sprite = GodotObject.IsInstanceValid(player) && player.IsInsideTree()
            ? player.GetNodeOrNull<AnimatedSprite3D>("VisualRoot/AnimatedSprite3D") : null;
        _lighting.Sync(Owner, sprite, _finish);
        _lighting.SetLighting("day", day);
        _lighting.SetLighting("dusk", dusk);
        _finish.SetShaderParameter("day", day);
        _finish.SetShaderParameter("dusk", dusk);
        _exit.Visible = hero.Z > .38f && Mathf.Abs(hero.X) < 1.3f;
    }

    public override void OnDestroy()
    {
        if (GodotObject.IsInstanceValid(_viewport)) _viewport.ScreenSpaceAA = _previousAA;
        _viewport = null;
        _lighting?.Restore();
        _lighting = null;
    }
}
