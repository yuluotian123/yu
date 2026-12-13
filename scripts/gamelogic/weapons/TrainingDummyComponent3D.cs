using Godot;

namespace GameLogic
{
    [Tool, GlobalClass]
    public partial class TrainingDummyComponent3D : Component3D
    {
        [Export(PropertyHint.Range, "0.2,2,0.05")] public float WindupSeconds { get; set; } = 0.55f;
        public override int Priority => ComponentPriority.Combat;
        public int HitsTaken { get; private set; }
        public int Parries { get; private set; }
        public int Misses { get; private set; }

        private const float Rest = 0.85f, Sweep = 0.18f, Reset = 0.46f;
        private Area3D _range;
        private Node3D _post, _arm;
        private Marker3D _readoutAnchor;
        private Label _label;
        private CombatTargetComponent3D _health;
        private GameObject3D _partner;
        private float _time, _recoil, _rebuild, _readout;
        private bool _resolved;
        private string _result = "";

        public override void OnInit()
        {
            _range = Owner.GetNode<Area3D>("PracticeRange");
            _post = Owner.GetNode<Node3D>("Post");
            _arm = _post.GetNode<Node3D>("Arm");
            _readoutAnchor = Owner.GetNode<Marker3D>("ReadoutAnchor");
            _label = Owner.GetNode<Label>("Feedback/Readout");
            _health = Owner.GetComponent<CombatTargetComponent3D>();
            _health.Contact += OnContact;
            HitsTaken = Parries = Misses = 0;
            _partner = null;
            _recoil = _rebuild = _readout = 0f;
            _result = "";
            _post.Rotation = Vector3.Zero;
            ResetSwing();
            SetLabel("练习木桩");
        }

        public override void OnDestroy()
        {
            if (_health != null) _health.Contact -= OnContact;
            if (GodotObject.IsInstanceValid(_label)) _label.Hide();
            _partner = null;
        }

        public override void OnUpdate(double delta)
        {
            var camera = Owner.GetViewport().GetCamera3D();
            Vector3 anchor = _readoutAnchor.GlobalPosition;
            _label.Visible = (_partner != null || _readout > 0 || _rebuild > 0)
                && Owner.IsVisibleInTree() && camera != null && camera.IsPositionInFrustum(anchor);
            if (_label.Visible)
                _label.Position = (camera.UnprojectPosition(anchor) - new Vector2(_label.Size.X * 0.5f, _label.Size.Y)).Round();
        }

        private void OnContact(GameObject3D attacker, CombatHitResult result)
        {
            if (result != CombatHitResult.Hit) return;
            HitsTaken++;
            _recoil = 0.23f;
            var stance = attacker?.GetComponent<WeaponEquipmentComponent3D>()?.CurrentStance;
            string name = stance switch { "high" => "上段", "mid" => "中段", "low" => "下段", _ => "" };
            ShowResult($"{name}命中　{_health.Health}/{_health.MaxHealth}");
            if (_health.Health == 0) _rebuild = 1.1f;
        }

        public override void OnPhysicsUpdate(double delta)
        {
            float dt = (float)delta;
            _recoil = Mathf.Max(0f, _recoil - dt);
            _readout = Mathf.Max(0f, _readout - dt);
            _post.Rotation = new Vector3(0, 0, 0.13f * Mathf.Sin(Mathf.Pi * _recoil / 0.23f));
            if (_rebuild > 0)
            {
                _rebuild = Mathf.Max(0, _rebuild - dt);
                if (_rebuild == 0) _health.RestoreHealth();
                ResetSwing();
                SetLabel("木桩复位");
                return;
            }

            var partner = FindPartner();
            if (partner != _partner)
            {
                _partner = partner;
                ResetSwing();
            }
            if (partner == null)
            {
                SetLabel(_readout > 0 ? _result : "练习木桩");
                return;
            }

            _time += dt;
            float release = Rest + WindupSeconds;
            float windup = Mathf.SmoothStep(0f, 1f, (_time - Rest) / WindupSeconds);
            float sweep = Mathf.SmoothStep(0f, 1f, (_time - release) / Sweep);
            float reset = Mathf.SmoothStep(0f, 1f, (_time - release - Sweep) / Reset);
            _arm.Rotation = new Vector3(0f, -0.9f * windup + 1.8f * sweep - 0.9f * reset, 0f);

            if (!_resolved && _time >= release + Sweep * 0.5f)
            {
                _resolved = true;
                var hit = partner.GetComponent<CombatTargetComponent3D>().ReceiveHit(Owner, 1, practice: true);
                if (hit == CombatHitResult.Parried)
                {
                    Parries++;
                    _recoil = 0.23f;
                    ShowResult("弹反成功");
                }
                else if (hit == CombatHitResult.Hit)
                {
                    Misses++;
                    ShowResult("漏防");
                }
            }
            bool warning = _time >= Rest && !_resolved;
            SetLabel(warning ? "木桩蓄势" : _readout > 0 ? _result : "练习木桩");
            if (_time >= release + Sweep + Reset) ResetSwing();
        }

        private GameObject3D FindPartner()
        {
            GameObject3D nearest = null;
            float nearestDistance = float.PositiveInfinity;
            foreach (var body in _range.GetOverlappingBodies())
            {
                if (body.GetParent() is not GameObject3D actor ||
                    actor.GetComponent<PlayerCharacterInputComponent3D>() == null ||
                    actor.GetComponent<CombatTargetComponent3D>() == null) continue;
                if (actor == _partner) return actor;
                float distance = body.GlobalPosition.DistanceSquaredTo(Owner.GlobalPosition);
                if (distance < nearestDistance) { nearest = actor; nearestDistance = distance; }
            }
            return nearest;
        }

        private void ResetSwing()
        {
            _time = 0;
            _resolved = false;
            _arm.Rotation = Vector3.Zero;
        }

        private void ShowResult(string text)
        {
            _result = text;
            _readout = 0.78f;
            SetLabel(text);
        }

        private void SetLabel(string title)
        {
            string text = HitsTaken + Parries + Misses == 0 ? title : $"{title}\n命中 {HitsTaken}　弹反 {Parries}　漏防 {Misses}";
            if (_label.Text == text) return;
            _label.Text = text;
            _label.ResetSize();
        }
    }
}
