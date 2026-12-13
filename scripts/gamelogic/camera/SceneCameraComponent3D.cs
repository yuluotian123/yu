using Framework;
using Godot;

namespace GameLogic;

/// <summary>场景 CameraRig 上的镜头行为；保留场景中的镜头构图和投影。</summary>
[Tool, GlobalClass]
public partial class SceneCameraComponent3D : Component3D, ICharacterCameraShake
{
    public override int Priority => ComponentPriority.VFX;
    /// <summary>相对于 CameraRig 的场景 Camera3D 路径。投影、Size 和裁切面在该节点编辑；位置和旋转可由本组件接管。</summary>
    [Export] public NodePath CameraPath { get; set; } = new("Camera3D");
    /// <summary>相对于 CameraRig 的初始跟随目标路径，通常为 ../Player；运行时自动等待目标初始化后绑定。</summary>
    [Export] public NodePath TargetPath { get; set; } = new("../Player");
    /// <summary>相对于 CameraRig 的独立构图参照点路径，通常为 ../CameraFramingTarget。它表示编辑镜头时的角色参照位置；只改出生点时保持此参照点不动，镜头会按原构图跟随新落点。不要绑定 Arrival。留空则以激活时目标位置计算偏移，保留当时镜头位置。</summary>
    [Export] public NodePath FramingOriginPath { get; set; } = new("");
    /// <summary>镜头跟随配置资源：控制死区、响应速度和前视。</summary>
    [Export] public CameraProfile3D Profile { get; set; }

    /// <summary>使用本组件的 CameraOffset 和 CameraRotationDegrees 构图，可在编辑器预览。关闭时保留 Camera3D 的原始构图。</summary>
    [Export] public bool UseComponentFraming { get; set; }
    /// <summary>相对于构图参照点（运行时为跟随目标）的世界空间偏移，单位米。改变距离不会改变正交人物大小。</summary>
    [Export] public Vector3 CameraOffset { get; set; } = new(0f, 5.622f, 12.9845f);
    /// <summary>世界空间欧拉角，单位度。X 为负时俯视；森林镜头保持 Y/Z 为 0。</summary>
    [Export] public Vector3 CameraRotationDegrees { get; set; } = new(-20f, 0f, 0f);

    public bool HasShot { get; private set; }
    public Node3D FollowTarget => CameraModule.IsLive(_target) ? _target : null;
    public Vector3 FocusPosition => _focus;
    public Camera3D SceneCamera => CameraModule.IsLive(_camera) ? _camera : null;
    private Camera3D _camera;
    private CameraProfile3D _profile;
    private Node3D _target;
    private CharacterMovementComponent3D _movement;
    private IInputModule _input;
    private Vector3 _anchor;
    private Vector3 _focus;
    private Vector3 _previousPosition;
    private Vector3 _look;
    private Vector3 _direction;
    private float _viewHeight;
    private float _desiredViewHeight;
    private CameraShakeProfile _shake;
    private float _shakeElapsed;
    private Vector3 _authoredOffset;
    private Basis _authoredBasis;
    private ICameraModule _module;
    private bool _boundOnce;
    private Transform3D _sceneCameraTransform;
    private Camera3D _previewCamera;
    private Transform3D _previewOriginal;

    public override void OnInit()
    {
        _camera = Owner.GetNode<Camera3D>(CameraPath);
        _sceneCameraTransform = _camera.GlobalTransform;
        // 相机在渲染帧更新，只插值目标，避免再次对镜头做物理插值。
        _camera.PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.Off;
        Owner.SetMeta("scene_camera", this);
        if (HasShot)
        {
            Present(Vector2.Zero, 0f);
            _camera.MakeCurrent();
        }
    }

    internal void Activate(Node3D target, CameraProfile3D profile)
    {
        _module = ModuleSystem.GetModule<ICameraModule>();
        _boundOnce = true;
        _profile = profile ?? new CameraProfile3D();
        _input = _profile.EnableManualLook ? ModuleSystem.GetModule<IInputModule>() : null;
        _viewHeight = _desiredViewHeight = Mathf.Clamp(_camera.Size, 0.1f, 100f);
        // A scene marker defines the authored framing independently of a saved target position.
        // Never recalculate that offset from the already-following camera on reactivation.
        var origin = FramingOriginPath.IsEmpty ? null : Owner.GetNodeOrNull<Node3D>(FramingOriginPath);
        Transform3D frame = origin != null ? _sceneCameraTransform : _camera.GlobalTransform;
        _authoredOffset = frame.Origin - (origin?.GlobalPosition ?? target.GlobalPosition) - _profile.BaseOffset;
        _authoredBasis = frame.Basis.Orthonormalized();
        _shake = null;
        HasShot = true;
        Follow(target, true);
        if (CameraModule.IsLive(_camera)) _camera.MakeCurrent();
    }

    internal void Follow(Node3D target, bool snap)
    {
        _target = target;
        // 有 Movement 时使用其最终物理速度；普通 Node3D 仍能仅靠坐标跟随。
        _movement = (target as GameObject3D)?.GetComponent<CharacterMovementComponent3D>();
        _anchor = _previousPosition = target.GlobalPosition;
        // 提前初始化 Godot 的插值采样，首个跟随渲染帧即可使用。
        if (target.IsPhysicsInterpolatedAndEnabled()) target.GetGlobalTransformInterpolated();
        _look = _direction = Vector3.Zero;
        if (snap) SnapToTarget();
    }

    internal void Focus(Vector3 position, bool snap)
    {
        _target = null;
        _movement = null;
        _anchor = position;
        _look = Vector3.Zero;
        if (snap) SnapToTarget();
    }

    internal void SnapToTarget()
    {
        if (FollowTarget != null)
        {
            _anchor = _previousPosition = _target.GlobalPosition;
            _focus = _anchor + _profile.BaseOffset;
            _look = _direction = Vector3.Zero;
        }
        else if (_target != null)
        {
            _target = null;
            _movement = null;
            _anchor = _focus;
        }
        else _focus = _anchor;
        Present(Vector2.Zero, 0f);
    }

    internal void SetViewHeight(float height, bool snap)
    {
        _desiredViewHeight = Mathf.Clamp(height, 0.1f, 100f);
        if (!snap) return;
        _viewHeight = _desiredViewHeight;
        Present(Vector2.Zero, 0f);
    }

    public override void OnUpdate(double delta)
    {
        // CameraRig 往往排在 Player 前面；等目标完成 EC 初始化再绑定。
        if (!_boundOnce)
        {
            var target = ModuleSystem.GetModule<IWorldModule>().Player??Owner.GetNodeOrNull<Node3D>(TargetPath);
            if (target == null || !target.IsNodeReady()) return;
            ModuleSystem.GetModule<ICameraModule>().Activate(Owner, Owner, target, Profile);
        }
        if (!HasShot || _profile == null || delta <= 0d) return;
        float dt = (float)delta;
        Vector3 desired;
        if (FollowTarget != null)
        {
            Vector3 physicsPosition = _target.GlobalPosition;
            Vector3 displacement = physicsPosition - _previousPosition;
            bool teleported = _profile.TeleportDistance > 0f && displacement.Length() >= _profile.TeleportDistance;
            if (teleported)
            {
                _target.ResetPhysicsInterpolation();
                SnapToTarget();
            }
            // 角色实际渲染的位置与物理 tick 的终点不同，相机必须跟随前者。
            Vector3 position = !teleported && _target.IsPhysicsInterpolatedAndEnabled()
                ? _target.GetGlobalTransformInterpolated().Origin : physicsPosition;
            Vector3 velocity = teleported ? Vector3.Zero : _movement?.Velocity ?? displacement / dt;
            _previousPosition = physicsPosition;
            Vector3 planar = new(velocity.X, 0f, velocity.Z);
            if (planar.LengthSquared() > 0.0001f) _direction = planar.Normalized();
            Vector3 half = _profile.DeadZone.Max(Vector3.Zero) * 0.5f;
            _anchor = _anchor.Clamp(position - half, position + half);
            Vector3 look = (_movement?.FacingDirection ?? _direction) * _profile.LookAheadDistance;
            look.Y = Mathf.Clamp(velocity.Y / Mathf.Max(0.01f, _profile.VerticalVelocityReference), -1f, 1f)
                * _profile.VerticalVelocityLookDistance;
            if (_profile.EnableManualLook && _input != null && _movement?.MovementSpace != CharacterMovementSpace.Free3D)
            {
                float manual = _input.GetActionStrength(_profile.LookUpAction, handlerLayer: "Camera") -
                    _input.GetActionStrength(_profile.LookDownAction, handlerLayer: "Camera");
                if (Mathf.Abs(manual) > 0.01f) look.Y = manual * _profile.ManualLookDistance;
            }
            _look = _look.Lerp(look, Weight(_profile.LookSmooth, dt));
            desired = _anchor + _profile.BaseOffset + _look;
        }
        else
        {
            if (_target != null)
            {
                _target = null;
                _movement = null;
                _anchor = _focus;
            }
            desired = _anchor;
        }
        _focus = new Vector3(
            Mathf.Lerp(_focus.X, desired.X, Weight(_profile.FollowSmooth.X, dt)),
            Mathf.Lerp(_focus.Y, desired.Y, Weight(_profile.FollowSmooth.Y, dt)),
            Mathf.Lerp(_focus.Z, desired.Z, Weight(_profile.FollowSmooth.Z, dt)));
        _viewHeight = Mathf.Lerp(_viewHeight, _desiredViewHeight, Weight(_profile.ZoomSmooth, dt));
        Vector2 shake = UpdateShake(dt, out float roll);
        Present(shake, roll);
    }

    private void Present(Vector2 shake, float roll)
    {
        if (!CameraModule.IsLive(_camera) || _profile == null) return;
        Basis basis = UseComponentFraming ? ComponentBasis() : _authoredBasis;
        Vector3 offset = UseComponentFraming ? CameraOffset - _profile.BaseOffset : _authoredOffset;
        Vector3 up = basis.Y;
        Vector3 right = basis.X;
        Vector3 center = _focus + right * shake.X + up * shake.Y;
        if (_profile.PixelSnap && _camera.Projection == Camera3D.ProjectionType.Orthogonal)
        {
            float pixel = _viewHeight / Mathf.Max(1f, _camera.GetViewport().GetVisibleRect().Size.Y);
            float screenY = center.Dot(up);
            float screenX = center.Dot(right);
            center += right * (Mathf.Round(screenX / pixel) * pixel - screenX)
                + up * (Mathf.Round(screenY / pixel) * pixel - screenY);
        }
        _camera.Size = _viewHeight;
        _camera.GlobalPosition = center + offset;
        _camera.GlobalBasis = basis;
        _camera.RotateObjectLocal(Vector3.Back, roll);
    }

    private Basis ComponentBasis() => Basis.FromEuler(CameraRotationDegrees * (Mathf.Pi / 180f));

    public override void OnEditorUpdate(GameObject3D host)
    {
        var camera = host.GetNodeOrNull<Camera3D>(CameraPath);
        var origin = host.GetNodeOrNull<Node3D>(FramingOriginPath.IsEmpty ? TargetPath : FramingOriginPath);
        if (!IsActive || !UseComponentFraming || camera == null || origin == null)
        {
            RestoreEditorCamera();
            return;
        }
        if (_previewCamera != camera)
        {
            RestoreEditorCamera();
            _previewCamera = camera;
            _previewOriginal = camera.GlobalTransform;
        }
        camera.GlobalTransform = new Transform3D(ComponentBasis(), origin.GlobalPosition + CameraOffset);
    }

    // 组件保存构图参数，预览不反写 Camera3D 的备用构图，防止重复叠加偏移。
    public override void OnEditorPreSave(GameObject3D host) => RestoreEditorCamera();
    public override void OnEditorExit(GameObject3D host) => RestoreEditorCamera();

    private void RestoreEditorCamera()
    {
        if (GodotObject.IsInstanceValid(_previewCamera)) _previewCamera.GlobalTransform = _previewOriginal;
        _previewCamera = null;
    }

    public void Shake(CameraShakeProfile profile) { _shake = profile; _shakeElapsed = 0f; }
    internal void StopShake() { _shake = null; Present(Vector2.Zero, 0f); }

    private Vector2 UpdateShake(float dt, out float roll)
    {
        roll = 0f;
        if (_shake == null) return Vector2.Zero;
        _shakeElapsed += dt / Mathf.Max(CombatHitStop.FrameTimeScale, 0.0001f);
        if (_shakeElapsed >= _shake.SafeDuration)
        {
            _shake = null;
            return Vector2.Zero;
        }
        float decay = Mathf.Pow(1f - _shakeElapsed / _shake.SafeDuration, Mathf.Max(0f, _shake.DecayPower));
        float phase = _shakeElapsed * Mathf.Max(1f, _shake.Frequency);
        roll = Mathf.Sin(phase * 1.83f) * Mathf.DegToRad(_shake.RotationAmplitudeDegrees) * decay;
        return new Vector2(Mathf.Sin(phase * 1.17f) * _shake.SafeAmplitude.X,
            Mathf.Cos(phase * 1.41f) * _shake.SafeAmplitude.Y) * decay;
    }

    internal void Deactivate()
    {
        StopShake();
        HasShot = false;
        _target = null;
        _movement = null;
        _input = null;
        if (CameraModule.IsLive(_camera)) _camera.ClearCurrent(false);
    }

    public override void OnDestroy()
    {
        _module?.Release(Owner);
        Deactivate();
        if (GodotObject.IsInstanceValid(Owner)) Owner.RemoveMeta("scene_camera");
        _camera = null;
        _profile = null;
        _module = null;
        _boundOnce = false;
    }
    private static float Weight(float speed, float dt) => speed <= 0f ? 1f : 1f - Mathf.Exp(-speed * dt);
}
