using System;
using Godot;

namespace GameLogic
{
    public enum CombatHitResult { Ignored, Hit, Parried }

    [Tool, GlobalClass]
    public partial class CombatTargetComponent3D : Component3D
    {
        public const uint HurtboxLayer = 1u << 14;
        [Export(PropertyHint.Range, "1,1000,1")] public int MaxHealth { get; set; } = 5;
        public override int Priority => ComponentPriority.Health;
        public int Health { get; private set; }
        public event Action<GameObject3D, CombatHitResult> Contact;

        public override void OnInit() => RestoreHealth();
        public override void OnDestroy() => Contact = null;
        public void RestoreHealth() => Health = Math.Max(1, MaxHealth);

        public CombatHitResult ReceiveHit(GameObject3D attacker, int damage, bool practice = false)
        {
            if (!IsActive || Health <= 0 || damage <= 0 || attacker == Owner) return CombatHitResult.Ignored;
            var result = Owner.GetComponent<WeaponEquipmentComponent3D>()?.TryParry(attacker) == true
                ? CombatHitResult.Parried : CombatHitResult.Hit;
            if (result == CombatHitResult.Hit)
                Health = Math.Max(practice ? 1 : 0, Health - damage);
            Contact?.Invoke(attacker, result);
            return result;
        }
    }
}
