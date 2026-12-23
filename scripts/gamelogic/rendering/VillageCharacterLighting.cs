using System.Collections.Generic;
using Godot;

namespace GameLogic;

/// <summary>Light the current animation frames without taking ownership of playback or pose.</summary>
internal sealed class VillageCharacterLighting
{
    private sealed class Actor
    {
        public AnimatedSprite3D Sprite;
        public Material Previous;
        public ShaderMaterial Paint;
        public Texture2D Atlas;
        public bool Present;

        public void Release()
        {
            if (GodotObject.IsInstanceValid(Sprite) && Sprite.MaterialOverride == Paint)
                Sprite.MaterialOverride = Previous;
        }
    }

    private readonly List<Actor> _actors = new();
    private readonly ShaderMaterial _floor;
    private readonly ShaderMaterial _template;
    private readonly Vector2[] _contacts = new Vector2[4];
    private readonly bool _interior;

    public VillageCharacterLighting(ShaderMaterial surface, bool interior)
    {
        _floor = surface;
        _interior = interior;
        _template = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/town/village_character.gdshader") };
        _template.SetShaderParameter("interior", interior);
        _template.SetShaderParameter("patterns", surface.GetShaderParameter("patterns"));
        string[] names = interior ? new[] { "bounds", "lamps" } : new[] { "depthSun", "lanterns" };
        foreach (var name in names)
            _template.SetShaderParameter(name, surface.GetShaderParameter(name));
    }

    public void SetLighting(StringName name, Variant value)
    {
        _floor.SetShaderParameter(name, value);
        foreach (var actor in _actors) actor.Paint.SetShaderParameter(name, value);
    }

    // A resident can enter or leave a room while the player stays in it.
    public void Sync(Node3D owner, AnimatedSprite3D player, ShaderMaterial roomFinish = null)
    {
        var world = owner.GetWorld3D();
        var nodes = owner.GetTree().GetNodesInGroup(RelinkPostProcessEffect.CharacterSpriteGroup);
        using var group = (Godot.Collections.Array)nodes;
        int count = 0;
        bool hasPlayer = false;
        foreach (var node in nodes)
        {
            if (node is not AnimatedSprite3D sprite || sprite.GetWorld3D() != world || !sprite.IsVisibleInTree()
                || sprite.Billboard != BaseMaterial3D.BillboardModeEnum.FixedY) continue;
            if (!BindFrame(sprite, sprite == player)) continue;
            if (sprite == player) hasPlayer = true;
            else if (count < _contacts.Length)
            {
                Vector3 p = sprite.IsPhysicsInterpolatedAndEnabled()
                    ? sprite.GetGlobalTransformInterpolated().Origin : sprite.GlobalPosition;
                if (!_interior) p = (p - ForestGladeComponent3D.Origin) / ForestGladeComponent3D.Unit;
                _contacts[count++] = new Vector2(p.X, p.Z);
            }
        }
        if (!hasPlayer) _floor.SetShaderParameter("frameUV", Vector4.Zero);
        SetContacts(_floor, count);
        if (roomFinish != null) SetContacts(roomFinish, count);
        for (int i = _actors.Count - 1; i >= 0; i--)
        {
            var actor = _actors[i];
            if (actor.Present) { actor.Present = false; continue; }
            actor.Release();
            _actors.RemoveAt(i);
        }
    }

    private void SetContacts(ShaderMaterial material, int count)
    {
        material.SetShaderParameter("resident_count", count);
        if (count > 0) material.SetShaderParameter("residents", _contacts);
    }

    private bool BindFrame(AnimatedSprite3D sprite, bool player)
    {
        var frame = sprite.SpriteFrames?.GetFrameTexture(sprite.Animation, sprite.Frame);
        if (frame == null) return false;
        var region = new Rect2(Vector2.Zero, frame.GetSize());
        var center = region.Size * .5f;
        if (frame is AtlasTexture sheet)
        {
            // Atlas margins store the transparent area trimmed from the sprite.
            center -= sheet.Margin.Position;
            region = sheet.Region;
            frame = sheet.Atlas;
        }
        if (frame == null) return false;

        Actor actor = null;
        foreach (var item in _actors)
            if (item.Sprite == sprite) { actor = item; break; }
        if (actor == null)
        {
            actor = new Actor { Sprite = sprite, Previous = sprite.MaterialOverride, Paint = (ShaderMaterial)_template.Duplicate() };
            _actors.Add(actor);
            sprite.MaterialOverride = actor.Paint;
        }
        actor.Present = true;
        if (actor.Atlas != frame)
        {
            actor.Atlas = frame;
            actor.Paint.SetShaderParameter("fox", frame);
            if (player) _floor.SetShaderParameter("fox", frame);
        }
        var offset = region.Position / frame.GetSize();
        var span = region.Size / frame.GetSize();
        var uv = new Vector4(offset.X, offset.Y, span.X, span.Y);
        actor.Paint.SetShaderParameter("frameUV", uv);
        if (!player) return true;
        _floor.SetShaderParameter("frameUV", uv);
        // The foot pivot and frame dimensions change between poses.
        var size = region.Size * sprite.PixelSize;
        size *= new Vector2(sprite.Basis.X.Length(), sprite.Basis.Y.Length());
        var pivot = new Vector2(sprite.Position.X + sprite.Offset.X * sprite.PixelSize * sprite.Basis.X.Length(),
            sprite.Position.Y + .468f);
        // The returning blade passes in front of the boots. Its lower pixels
        // represent distance towards the viewer, unlike the planted stance.
        bool groundSweep = !_interior && (sprite.Animation == "attack_jump" || sprite.Animation == "stow")
            && (region.Size.Y - center.Y) * (size.Y / region.Size.Y) > pivot.Y;
        actor.Paint.SetShaderParameter("sweep_pivot", groundSweep ? pivot.Y : 0f);
        var axes = new Vector2(sprite.FlipH ? -1f : 1f, -1f) / size;
        var origin = center / region.Size - axes * pivot;
        if (!_interior) axes *= ForestGladeComponent3D.Unit;
        _floor.SetShaderParameter("shadow_uv", new Vector4(origin.X, origin.Y, axes.X, axes.Y));
        return true;
    }

    public void Restore()
    {
        foreach (var actor in _actors) actor.Release();
        _actors.Clear();
        _floor.SetShaderParameter("frameUV", Vector4.Zero);
        _floor.SetShaderParameter("resident_count", 0);
    }
}
