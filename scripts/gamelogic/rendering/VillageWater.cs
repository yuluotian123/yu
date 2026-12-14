using Godot;
using static GameLogic.ForestGladeComponent3D;

namespace GameLogic;

/// <summary>A single low-resolution reflection of the two arms of the lake.</summary>
internal sealed class VillageWater
{
    private readonly MeshInstance3D _lagoon;
    private readonly ShaderMaterial _water, _land;
    private readonly SubViewport _reflection;
    private readonly Camera3D _mirror;
    private readonly float _level;
    private static readonly StringName[] Lighting =
    {
        "time", "sun_dir", "sky_light", "night", "cloud", "direct_loss", "shadow_mix",
        "moon", "twilight", "air_density", "wind", "weather_rain", "weather_time",
        "weather_ripple_scale", "weather_ripple_strength", "weather_ripple_speed", "weather_snow"
    };

    public VillageWater(Node3D art, ShaderMaterial paint)
    {
        _land = paint;
        _lagoon = art.GetNode<MeshInstance3D>("Lagoon");
        _level = _lagoon.ToGlobal(_lagoon.GetAabb().GetCenter()).Y;
        // The reflected world reuses the actual shore meshes and their weather material.
        // It contains no water, foreground overlays, shadows, UI or camera post-process.
        _reflection = new SubViewport
        {
            Name = "Reflection",
            World3D = new World3D(),
            TransparentBg = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled
        };
        _lagoon.AddChild(_reflection);
        _mirror = new Camera3D { Current = true };
        _reflection.AddChild(_mirror);
        foreach (var name in new[] { "Ridgeline", "FirWoods", "Banks", "Cascade", "Reeds", "VillageRim", "Oak10", "Smith", "FarmerEast" })
        {
            var source = art.GetNode<MeshInstance3D>(name);
            var proxy = new MeshInstance3D
            {
                Name = name,
                Mesh = source.Mesh,
                Transform = source.GlobalTransform,
                MaterialOverride = paint,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _reflection.AddChild(proxy);
        }
        // Only the lake samples the viewport. Sharing this binding with its own
        // reflected scenery would create a render-target feedback loop.
        _water = (ShaderMaterial)paint.Duplicate();
        _water.SetShaderParameter("lake_reflection", _reflection.GetTexture());
        _lagoon.MaterialOverride = _water;
    }

    private static Vector3 Flip(Vector3 v) => new(v.X, -v.Y, v.Z);

    private bool InView(Camera3D camera)
    {
        // Test the L-shaped shoreline as two flat boxes, leaving room for ripples.
        Vector3 east = Origin + new Vector3(20, 0, -13) * Unit;
        Vector3 north = Origin + new Vector3(5.5f, 0, -32) * Unit;
        east.Y = north.Y = _level;
        bool side = true, end = true;
        var planes = camera.GetFrustum();
        using var owner = (Godot.Collections.Array)planes;
        foreach (var plane in planes)
        {
            Vector3 n = plane.Normal.Abs() * Unit;
            side &= plane.DistanceTo(east) <= n.Dot(new Vector3(8.5f, .1f, 20));
            end &= plane.DistanceTo(north) <= n.Dot(new Vector3(7, .1f, 6));
        }
        return side || end;
    }

    public void Update(Camera3D camera)
    {
        if (!GodotObject.IsInstanceValid(_reflection) || !_reflection.IsInsideTree()) return;
        if (!GodotObject.IsInstanceValid(camera) || !camera.IsInsideTree() || !InView(camera))
        {
            _reflection.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
            return;
        }

        Vector2 size = camera.GetViewport().GetVisibleRect().Size;
        if (size.X < 1 || size.Y < 1) return;
        int height = Mathf.Clamp(Mathf.RoundToInt(size.Y * .45f), 180, 360);
        var resolution = new Vector2I(Mathf.RoundToInt(height * size.Aspect()), height);
        if (_reflection.Size != resolution) _reflection.Size = resolution;
        var pose = camera.GetCameraTransform();
        // Invert screen Y as well, keeping a right-handed camera basis.
        Basis basis = new(Flip(pose.Basis.X), -Flip(pose.Basis.Y), Flip(pose.Basis.Z));
        _mirror.GlobalTransform = new Transform3D(basis, Flip(pose.Origin) + Vector3.Up * (2 * _level));
        _mirror.KeepAspect = camera.KeepAspect;
        _mirror.Fov = camera.Fov;
        foreach (var name in Lighting) _water.SetShaderParameter(name, _land.GetShaderParameter(name));
        _reflection.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
    }

    public void Restore()
    {
        if (GodotObject.IsInstanceValid(_lagoon) && _lagoon.MaterialOverride == _water)
            _lagoon.MaterialOverride = _land;
        _water.SetShaderParameter("lake_reflection", default);
        if (!GodotObject.IsInstanceValid(_reflection)) return;
        _reflection.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        _reflection.QueueFree();
    }
}
