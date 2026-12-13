using System;
using Godot;

namespace GameLogic;

// Presentation node owned by the EC ability component through its effect player.
public partial class WeaponSlashEffect3D : Node3D
{
    // Adding the clip duration to its start can land one float below the authored end.
    private const float CompletionEpsilon = 1e-4f;

    private AnimatedSprite3D _sprite;
    private CharacterMovementComponent3D _movement;
    private ShaderMaterial _material;
    private ShaderMaterial _backMaterial;
    private ulong _syncFrame;
    private bool _timelineDriven;
    public WeaponSlashProfile Profile { get; private set; }
    public MeshInstance3D Ribbon { get; private set; }
    public MeshInstance3D BackRibbon { get; private set; }
    public float TimeSeconds { get; private set; }
    public int Facing { get; private set; }
    internal object OwnerKey { get; private set; }
    internal event Action Finished;

    internal void Play(GameObject3D actor, WeaponSlashProfile profile, object ownerKey)
    {
        Profile = profile;
        OwnerKey = ownerKey;
        _sprite = actor.GetComponent<CharacterAnimationComponent3D>().Sprite;
        _movement = actor.GetComponent<CharacterMovementComponent3D>();
        var weapon = actor.GetComponent<WeaponEquipmentComponent3D>().CurrentWeapon.AnimationProfile;
        float pixel = weapon.PixelSizeFor(profile.Animation);
        Vector2 size = profile.CanvasSizePx;
        Vector2 spriteSize = weapon.FrameSizeFor(profile.Animation);
        Vector2 anchor = weapon.FootAnchorFor(profile.Animation);
        // The sprite transform includes VisualRoot and the equipped VisualScale. Place both
        // canvases around the same foot, even if the effect is authored with different padding.
        Vector2 center = (size - spriteSize) * .5f + anchor - (Vector2)profile.PivotPx;
        if (!_sprite.Centered) center += spriteSize * .5f;
        var quad = new QuadMesh { Size = size * pixel, CenterOffset = new Vector3(
            (center.X + _sprite.Offset.X) * pixel, (-center.Y + _sprite.Offset.Y) * pixel, 0) };
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/vfx/weapon_slash.gdshader") };
        bool layered = profile.Style == WeaponSlashProfile.SlashStyle.ObliqueRing && profile.DepthLayeringEnabled;
        _material.SetShaderParameter("style", (int)profile.Style);
        _material.SetShaderParameter("depth_pass", layered ? 1 : 0);
        _material.SetShaderParameter("z_bias", .015f);
        _material.SetShaderParameter("plane_scale_y", profile.PlaneScaleY);
        _material.SetShaderParameter("plane_tilt_deg", profile.PlaneTiltDegrees);
        _material.SetShaderParameter("sonic_ring_radius_px", profile.SonicRingRadiusPx);
        _material.SetShaderParameter("sonic_ring_count", profile.SonicRingCount);
        _material.SetShaderParameter("canvas_size", size);
        _material.SetShaderParameter("pivot_px", (Vector2)profile.PivotPx);
        _material.SetShaderParameter("start_s", profile.StartTimeSeconds);
        _material.SetShaderParameter("end_s", profile.EndTimeSeconds);
        _material.SetShaderParameter("fade_end_s", profile.FadeEndTimeSeconds);
        _material.SetShaderParameter("start_angle_deg", profile.StartAngleDegrees);
        _material.SetShaderParameter("end_angle_deg", profile.EndAngleDegrees);
        _material.SetShaderParameter("center_offset_px", profile.CenterOffsetPx);
        _material.SetShaderParameter("radius_px", profile.RadiusPx);
        _material.SetShaderParameter("thickness_px", profile.ThicknessPx);
        _material.SetShaderParameter("intensity", profile.Intensity);
        _material.SetShaderParameter("pixel_quant_steps", profile.PixelQuantSteps);
        _material.SetShaderParameter("core_color", profile.CoreColor);
        _material.SetShaderParameter("mid_color", profile.MidColor);
        _material.SetShaderParameter("edge_color", profile.EdgeColor);
        _material.SetShaderParameter("impact_flash", profile.ImpactFlashEnabled);
        _material.SetShaderParameter("impact_flash_start_s", profile.ResolvedImpactFlashStartSeconds);
        _material.SetShaderParameter("impact_flash_point_px", profile.ImpactFlashPointPx);
        _material.SetShaderParameter("impact_flash_duration_s", profile.ImpactFlashDurationSeconds);
        int count = profile.TraceFractions?.Length ?? 0;
        _material.SetShaderParameter("trace_count", count);
        if (count > 0)
        {
            using var keys = Image.CreateEmpty(count, 2, false, Image.Format.Rgbaf);
            for (int i = 0; i < count; i++)
            {
                Vector2 c = profile.TraceCenterOffsetsPx[i];
                keys.SetPixel(i, 0, new Color(c.X, c.Y, profile.TraceRadiiPx[i], profile.TraceAnglesDeg[i]));
                keys.SetPixel(i, 1, new Color(profile.TraceFractions[i], 0, 0));
            }
            _material.SetShaderParameter("trace_keys", ImageTexture.CreateFromImage(keys));
        }
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        Ribbon = AddRibbon("Ribbon", quad, _material);
        if (layered)
        {
            _backMaterial = (ShaderMaterial)_material.Duplicate();
            _backMaterial.SetShaderParameter("depth_pass", -1);
            _backMaterial.SetShaderParameter("z_bias", -.015f);
            BackRibbon = AddRibbon("BackRibbon", quad, _backMaterial);
        }
        TimeSeconds = profile.StartTimeSeconds;
        _syncFrame = Engine.GetProcessFrames();
        UpdateSample();
    }

    private MeshInstance3D AddRibbon(string name, QuadMesh quad, ShaderMaterial material)
    {
        var mesh = new MeshInstance3D { Name = name, Mesh = quad, MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Layers = _sprite.Layers };
        AddChild(mesh);
        mesh.AddToGroup(RelinkPostProcessEffect.DetailMeshGroup);
        return mesh;
    }

    internal void Sync(float clipSeconds)
    {
        _timelineDriven = true;
        _syncFrame = Engine.GetProcessFrames();
        TimeSeconds = Profile.StartTimeSeconds + clipSeconds;
        UpdateSample();
    }

    public override void _Process(double delta)
    {
        // A Timeline owns the same sampled seconds as the cel and contact marker.
        // Standalone effects and a released fade use the scaled render delta.
        if (!_timelineDriven && _syncFrame != Engine.GetProcessFrames()) TimeSeconds += (float)delta;
        UpdateSample();
    }

    private void UpdateSample()
    {
        if (TimeSeconds >= Profile.TotalDurationSeconds() - CompletionEpsilon || !IsInstanceValid(_sprite))
        {
            Stop(true);
            return;
        }
        GlobalTransform = _sprite.IsPhysicsInterpolatedAndEnabled()
            ? _sprite.GetGlobalTransformInterpolated() : _sprite.GlobalTransform;
        Visible = _sprite.IsVisibleInTree();
        Facing = _movement.Facing < 0 ? -1 : 1;
        _material.SetShaderParameter("facing", (float)Facing);
        _material.SetShaderParameter("time_s", TimeSeconds);
        _backMaterial?.SetShaderParameter("facing", (float)Facing);
        _backMaterial?.SetShaderParameter("time_s", TimeSeconds);
    }

    public void Stop(bool immediate)
    {
        if (!immediate)
        {
            _timelineDriven = false;
            TimeSeconds = Mathf.Max(TimeSeconds, Profile.EndTimeSeconds);
            if (TimeSeconds < Profile.TotalDurationSeconds() - CompletionEpsilon) return;
        }
        Hide();
        SetProcess(false);
        Finished?.Invoke();
    }

    public new void Dispose()
    {
        if (!IsInstanceValid(this) || IsQueuedForDeletion()) return;
        Finished = null;
        Stop(true);
        GetParent()?.RemoveChild(this);
        Free();
    }
}

