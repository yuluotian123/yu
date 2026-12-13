using System.Collections.Generic;
using Godot;

namespace GameLogic;

/// <summary>Keep the opaque pass for the village. Only potential foreground draws
/// use the second pass, which resolves a soft view of the path behind them.</summary>
internal sealed class VillageForeground
{
    private readonly ShaderMaterial _paint;
    private readonly ShaderMaterial _overlay;
    private sealed class Obstacle
    {
        public MeshInstance3D Mesh;
        public TriangleMesh Triangles;
        public float Fade, Hold;
        public bool Thicket;
    }

    private readonly List<Obstacle> _meshes = new();
    private readonly Vector3[] _samples = new Vector3[7];
    private readonly StringName[] _live;
    private static readonly StringName Amount = "foreground";

    public VillageForeground(Node3D art, ShaderMaterial paint)
    {
        _paint = paint;
        _overlay = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://assets/shaders/town/forest_glade/foreground.gdshader"),
            RenderPriority = -105
        };
        // Share lighting, wetness and the original palette, including weather profile overrides.
        var live = new List<StringName>();
        // The animation atlas is initially unset and can change with every pose.
        live.Add("fox");
        var parameters = paint.Shader.GetShaderUniformList();
        using var list = (Godot.Collections.Array)parameters;
        foreach (var entry in parameters)
        {
            using var info = entry.AsGodotDictionary();
            var name = info["name"].AsStringName();
            if (name == Amount || name == "fox") continue;
            var value = paint.GetShaderParameter(name);
            if (value.VariantType == Variant.Type.Nil) continue;
            _overlay.SetShaderParameter(name, value);
            if (value.VariantType != Variant.Type.Object && name != "lanterns") live.Add(name);
        }
        _live = live.ToArray();
        foreach (var child in art.GetChildren())
        {
            if (child is not MeshInstance3D mesh) continue;
            string id = mesh.Name;
            bool thicket = id is "Canopy" or "Woodland" or "DeepWoods";
            if (thicket || id.StartsWith("Oak") || id is "FarmerEast" or "FarmerWest" or "Gatherer"
                or "Chief" or "Host" or "Smith" or "Well")
                _meshes.Add(new Obstacle { Mesh = mesh, Thicket = thicket });
        }
    }

    // Test the visible faces themselves. The foliage AABB can span most of the road.
    private float Coverage(Obstacle item, Vector3 eye)
    {
        var mesh = item.Mesh;
        Transform3D inverse = mesh.GlobalTransform.AffineInverse();
        Aabb bounds = mesh.GetAabb();
        var start = inverse * eye;
        int hits = 0;
        for (int i = 0; i < _samples.Length; i++)
        {
            var end = inverse * _samples[i];
            if (!bounds.IntersectsSegment(start, end)) continue;
            item.Triangles ??= mesh.Mesh.GenerateTriangleMesh();
            if (item.Triangles == null) continue;
            using var hit = item.Triangles.IntersectSegment(start, end);
            if (hit.Count == 0) continue;
            hits += i == 0 ? 2 : 1;
        }
        return Mathf.SmoothStep(.5f, 5.5f, hits);
    }

    public void Update(Camera3D camera, Vector3 target, float dt)
    {
        if (camera == null) return;
        Vector3 eye = camera.GlobalPosition;
        Vector3 right = camera.GlobalBasis.X * .22f;
        Vector3 chest = target + Vector3.Up * .28f;
        _samples[0] = chest;
        _samples[1] = chest + right;
        _samples[2] = chest - right;
        _samples[3] = chest + Vector3.Up * .33f;
        _samples[4] = chest - Vector3.Up * .38f;
        _samples[5] = _samples[3] + right * .65f;
        _samples[6] = _samples[3] - right * .65f;
        foreach (var item in _meshes)
        {
            var mesh = item.Mesh;
            // These three meshes each contain hundreds of disconnected plants.
            // Their individual leaves use a narrower spatial fade in the shader.
            float next = -1;
            if (!item.Thicket)
            {
                float targetFade = Coverage(item, eye);
                if (targetFade >= item.Fade) item.Hold = .086f;
                else if (item.Hold > 0)
                {
                    item.Hold -= dt;
                    targetFade = item.Fade;
                }
                next = Mathf.MoveToward(item.Fade, targetFade, Mathf.Min(dt, .05f) / (targetFade > item.Fade ? .18f : .28f));
            }
            if (item.Fade == next) continue;
            item.Fade = next;
            mesh.SetInstanceShaderParameter(Amount, next < 0 ? -1 : Mathf.SmoothStep(0, 1, next));
            if (next == 0) mesh.MaterialOverlay = null;
            else if (mesh.MaterialOverlay == null) mesh.MaterialOverlay = _overlay;
        }
        foreach (var name in _live) _overlay.SetShaderParameter(name, _paint.GetShaderParameter(name));
    }

    public void Restore()
    {
        foreach (var item in _meshes)
        {
            var mesh = item.Mesh;
            if (!GodotObject.IsInstanceValid(mesh) || mesh.MaterialOverlay != _overlay) continue;
            mesh.SetInstanceShaderParameter(Amount, default);
            mesh.MaterialOverlay = null;
        }
        _meshes.Clear();
    }
}
