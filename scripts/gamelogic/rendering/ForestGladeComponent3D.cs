using Framework;
using Godot;

namespace GameLogic;

/// <summary>森林小镇独立的绘制参数，跨场景的主角与视口只在本关采用这套设置。</summary>
[Tool, GlobalClass]
public partial class ForestGladeComponent3D : Component3D
{
    public override int Priority => ComponentPriority.VFX - 3;
    internal const float Unit = 11f / 13f;
    internal static readonly Vector3 Origin = new(1.56f, 0, 22.62f);
    private ShaderMaterial _surface, _motes;
    private DayNightEnvironmentComponent3D _day;
    private WeatherComponent3D _weather;
    private WorldClock _clock;
    private IInputModule _input;
    private float _yaw, _pitch;
    private const float OrbitDistance = 9.1f;
    private RelinkPostProcessEffect _film;
    private SceneCameraComponent3D _camera;
    private Viewport _viewport;
    private Viewport.Msaa _msaa;
    private Viewport.ScreenSpaceAAEnum _aa;
    private AnimatedSprite3D _actor;
    private VillageCharacterLighting _lighting;
    private VillageForeground _foreground;
    private VillageWater _water;
    private Transform3D _pose;
    private Transform3D _scaledPose;
    private float _elapsed;
    private Vector3 _playerPosition;

    public override void OnInit()
    {
        var world = Owner.GetNode<WorldEnvironment>("WorldEnvironment");
        _day = Owner.GetComponent<DayNightEnvironmentComponent3D>();
        _weather = Owner.GetComponent<WeatherComponent3D>();
        _clock = ModuleSystem.GetModule<ITimeOfDayModule>().Clock;
        _input = ModuleSystem.GetModule<IInputModule>();
        _yaw = 0;
        _pitch = .249f;
        foreach (var effect in world.Compositor.CompositorEffects)
            if (effect is RelinkPostProcessEffect { GladeSun: not null } film) _film = film;
        var art = Owner.GetNode<Node3D>("../Village/Art");
        // WeatherSurface has already made one local copy for the entire village.
        _surface = (ShaderMaterial)art.GetNode<MeshInstance3D>("Path").MaterialOverride;
        _lighting = new VillageCharacterLighting(_surface, false);
        _foreground = new VillageForeground(art, _surface);
        _water = new VillageWater(art, _surface);
        RenderingServer.FramePreDraw += ReflectWater;
        var particles = art.GetNode<MeshInstance3D>("Motes");
        _motes = (ShaderMaterial)particles.MaterialOverride.Duplicate();
        particles.MaterialOverride = _motes;
        var dummy = Owner.GetNode<Node3D>("../TrainingDummy");
        foreach (var node in dummy.FindChildren("*", "MeshInstance3D", true, false))
            if (node is MeshInstance3D mesh) mesh.MaterialOverride = _surface;

        _viewport = Owner.GetViewport();
        _msaa = _viewport.Msaa3D;
        _aa = _viewport.ScreenSpaceAA;
        _viewport.Msaa3D = Viewport.Msaa.Disabled;
        _viewport.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Disabled;
        _elapsed = 0;
    }

    private void Orbit()
    {
        if (_camera == null || !_input.IsLayerEnabled("Camera")) return;
        Vector2 motion = _input.IsPressed("camera_drag", "Camera", true) ? _input.GetMouseDelta() : Vector2.Zero;
        if (motion.IsZeroApprox()) return;
        _yaw = Mathf.Clamp(_yaw - motion.X * .004f, -.91f, .91f);
        _pitch = Mathf.Clamp(_pitch + motion.Y * .002f, .105f, .55f);
        var angles = new Vector3(-_pitch, _yaw, 0);
        _camera.CameraRotationDegrees = angles * (180f / Mathf.Pi);
        _camera.CameraOffset = Vector3.Up * (1.26f * Unit - .503f)
            + Basis.FromEuler(angles).Z * (OrbitDistance * Unit);
    }

    public override void OnUpdate(double delta)
    {
        _elapsed += (float)delta;
        UpdateActor();
        _lighting.Sync(Owner, _actor);
        var state = _clock.State;
        Vector3 sun = CelestialMath.Direction(state.Hour, 0, _day.Profile.NoonElevation, _day.Profile.Azimuth);
        float night = 1f - CelestialMath.Smooth(-.16f, .25f, sun.Y);
        float twilight = (1f - CelestialMath.Smooth(.02f, .54f, Mathf.Abs(sun.Y))) * (1f - night * .55f);
        float cloud = _weather.Overcast;
        float loss = cloud * _weather.Profile.DirectLightLoss;
        float precipitation = (_weather.RainAmount + _weather.SnowAmount) * _weather.Profile.Intensity;
        float moon = (float)state.MoonIllumination;
        float weight = CelestialMath.Smooth(.08f, .42f, Mathf.Abs((float)state.Hour - 12f) * Mathf.Pi / 12f);
        float realShadow = weight * CelestialMath.Smooth(.01f, .28f, sun.Y);
        var horizon = sun.X > 0 ? new Vector3(1.08f, .9f, .88f) : new Vector3(1.23f, .75f, .52f);
        Vector3 sky = Vector3.One.Lerp(horizon, twilight * (1f-cloud));
        sky *= (1f - night * (1f - moon) * .28f) * (1f - cloud * _weather.Profile.SkyLightLoss * .48f);
        _lighting.SetLighting("sun_dir", sun);
        _lighting.SetLighting("sky_light", sky);
        _lighting.SetLighting("shadow_mix", realShadow);
        _surface.SetShaderParameter("moon", moon);
        _lighting.SetLighting("cloud", cloud);
        _lighting.SetLighting("direct_loss", loss);
        _lighting.SetLighting("twilight", twilight);
        _surface.SetShaderParameter("air_density", precipitation * _weather.Profile.PrecipitationFog * (1f - _weather.Profile.FogDistanceScale) * .68f);
        var wind = _weather.Profile.Wind;
        _surface.SetShaderParameter("wind", new Vector2(wind.X, wind.Z));
        _motes.SetShaderParameter("cloud", cloud);
        _lighting.SetLighting("time", _elapsed);
        _lighting.SetLighting("night", night);
        _motes.SetShaderParameter("time", _elapsed);
        _motes.SetShaderParameter("night", night);
        _camera ??= Owner.GetNode<GameObject3D>("../CameraRig").GetComponent<SceneCameraComponent3D>();
        Orbit();
        if (GodotObject.IsInstanceValid(_actor))
            _foreground.Update(_camera?.SceneCamera, _playerPosition, (float)delta);
        if (_film != null)
        {
            _film.GladeTime = _elapsed;
            _film.GladeNight = night;
            _film.GladeCloud = cloud;
            _film.GladeTwilight = twilight;
            _film.GladeSunX = sun.X;
            if (_camera != null)
                _film.GladeFocus = (_camera.CameraOffset - Vector3.Up * (1.26f * Unit - .503f)).Length() / Unit;
        }
    }

    // The camera rig finishes following the player after this component's update.
    private void ReflectWater() => _water?.Update(_camera?.SceneCamera);

    private void UpdateActor()
    {
        var player = ModuleSystem.GetModule<IWorldModule>().Player;
        if (!GodotObject.IsInstanceValid(player) || !player.IsInsideTree()) return;
        var sprite = player.GetNodeOrNull<AnimatedSprite3D>("VisualRoot/AnimatedSprite3D");
        if (sprite == null) return;
        if (_actor != sprite)
        {
            RestoreActor();
            _actor = sprite;
            _scaledPose = default;
        }
        // Each animation can install a different pixel size and foot offset.
        // Use the same scale ratio for all poses, relative to their own foot anchor.
        if (!sprite.Transform.IsEqualApprox(_scaledPose))
        {
            _pose = sprite.Transform;
            var weapon = player.GetComponent<WeaponEquipmentComponent3D>()?.CurrentWeapon;
            var profile = weapon?.AnimationProfile;
            string idle = weapon?.StanceIdleAnimations.TryGetValue(weapon.DefaultStance, out string name) == true ? name : "idle";
            float reference = profile == null ? 0 : profile.PixelSizeFor(idle) * profile.VisualScale;
            float ratio = reference > 0 ? .0061f * Unit / reference : 1f;
            Vector3 foot = Vector3.Down * .468f;
            _scaledPose = new Transform3D(_pose.Basis.Scaled(Vector3.One * ratio),
                foot + (_pose.Origin - foot) * ratio + Vector3.Up * (.048f * Unit - .035f));
            sprite.Transform = _scaledPose;
        }
        Vector3 pos = player.IsPhysicsInterpolatedAndEnabled() ? player.GetGlobalTransformInterpolated().Origin : player.GlobalPosition;
        _playerPosition = pos;
        _surface.SetShaderParameter("hero", (pos - Origin - Vector3.Up * .468f) / Unit);
    }

    private void RestoreActor()
    {
        if (GodotObject.IsInstanceValid(_actor) && _actor.Transform.IsEqualApprox(_scaledPose))
            _actor.Transform = _pose;
        _actor = null;
    }

    public override void OnDestroy()
    {
        RestoreActor();
        _lighting?.Restore();
        _foreground?.Restore();
        _foreground = null;
        RenderingServer.FramePreDraw -= ReflectWater;
        _water?.Restore();
        _water = null;
        if (GodotObject.IsInstanceValid(_viewport))
        {
            _viewport.Msaa3D = _msaa;
            _viewport.ScreenSpaceAA = _aa;
        }
        _surface = _motes = null;
        _day = null;
        _weather = null;
        _clock = null;
        _input = null;
        _camera = null;
        _film = null;
        _lighting = null;
    }
}
