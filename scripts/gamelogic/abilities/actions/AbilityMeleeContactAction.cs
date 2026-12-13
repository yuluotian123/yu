using System.Collections.Generic;
using Godot;

namespace GameLogic
{
    [GraphCallable("Melee Contact", "技能 / 武器", GraphCallableUsage.Timeline,
        TimelineKind = GraphTimelineActionKind.Marker, ChineseName = "近战触点")]
    public class AbilityMeleeContactAction : GraphActionBase
    {
        public float Reach { get; set; } = 0.9f;
        public int Damage { get; set; } = 1;
        public float HitStopDuration { get; set; }
        public float HitStopTimeScale { get; set; } = 0.06f;
        public override string Description => $"Melee contact ({Reach:0.00} m)";

        public override void Execute(GraphExecutionContext context)
        {
            if (context?.GetUserData<FlowTimelineContext>()?.Phase != FlowTimelinePhase.Event) return;
            var source = AbilityActionRuntimeHelper.GetGameObject(context);
            var movement = source?.GetComponent<CharacterMovementComponent3D>();
            if (movement?.Body == null || Reach <= 0 || Damage <= 0) return;
            var forward = movement.MovementSpace == CharacterMovementSpace.SideView
                ? Vector3.Right * movement.Facing : movement.FacingDirection;
            forward.Y = 0;
            if (forward.IsZeroApprox()) return;
            forward = forward.Normalized();
            using var shape = new BoxShape3D { Size = new Vector3(0.42f, 0.84f, Reach) };
            using var query = new PhysicsShapeQueryParameters3D {
                Shape = shape, CollisionMask = CombatTargetComponent3D.HurtboxLayer,
                CollideWithBodies = false, CollideWithAreas = true,
                Transform = new Transform3D(Basis.LookingAt(forward, Vector3.Up),
                    movement.Body.GlobalPosition + forward * (Reach * 0.5f))
            };
            var space = source.GetWorld3D().DirectSpaceState;
            var seen = new HashSet<GameObject3D>();
            bool landed = false;
            foreach (var hit in space.IntersectShape(query))
            {
                var area = hit["collider"].As<Area3D>();
                if (area?.GetParent() is GameObject3D target && target != source && seen.Add(target))
                    landed |= target.GetComponent<CombatTargetComponent3D>()?.ReceiveHit(source, Damage) == CombatHitResult.Hit;
            }
            if (landed && HitStopDuration > 0f)
                CombatHitStop.Start(source, HitStopDuration, HitStopTimeScale);
        }
    }
}
