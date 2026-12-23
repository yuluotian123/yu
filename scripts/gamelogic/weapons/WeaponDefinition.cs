using Godot;
using System.Collections.Generic;

namespace GameLogic
{
    public enum WeaponCategory { Greatsword, Katana }

    [Tool, GlobalClass]
    public partial class WeaponDefinition : Resource
    {
        [Export] public string WeaponId { get; set; } = string.Empty;
        [Export] public string DisplayName { get; set; } = string.Empty;
        [Export] public WeaponCategory Category { get; set; }
        [Export] public AbilityResource PrimaryAttack { get; set; }
        [Export] public Godot.Collections.Dictionary<string, AbilityResource> StancePrimaryAttacks { get; set; } = new();
        [Export] public WeaponAnimationProfile AnimationProfile { get; set; }
        [Export] public string DefaultStance { get; set; } = "mid";
        // These guards are reached by completing a move, never by cycling the draw key.
        [Export] public string DrawnStance { get; set; } = string.Empty;
        [Export] public string FollowUpStance { get; set; } = string.Empty;
        [Export] public string DerivedStance { get; set; } = string.Empty;
        public bool RequiresDraw => !string.IsNullOrEmpty(DrawnStance);

        public bool AllowsSwitch(string from, string to) => !RequiresDraw ||
            (from == DefaultStance ? to == DrawnStance : to == DefaultStance);
        [Export] public Godot.Collections.Dictionary<string, string> StanceIdleAnimations { get; set; } = new();
        [Export] public Godot.Collections.Dictionary<string, string> StanceMoveAnimations { get; set; } = new();
        [Export] public Godot.Collections.Dictionary<string, string> StanceMoveStartAnimations { get; set; } = new();
        internal static readonly string[] JumpPhases = { "jump_prepare", "jumpup", "inair", "isfalling", "land" };
        // Directed edges, for example "high>mid". Empty keeps legacy weapons instant.
        [Export] public Godot.Collections.Dictionary<string, string> StanceTransitions { get; set; } = new();
        [Export(PropertyHint.Range, "0,2,0.01")] public float StanceSwitchInterval { get; set; }
        // Start inclusive, end exclusive, on the actual transition sprite.
        [Export] public Vector2I StanceParryFrames { get; set; }
        [Export] public AbilityFlowGraphAsset StanceEffectGraph { get; set; }
        [Export] public Texture2D Icon { get; set; }
        [Export] public Texture2D Portrait { get; set; }
        [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;

        public AbilityResource PrimaryAttackFor(string stance) =>
            stance != null && StancePrimaryAttacks.TryGetValue(stance, out var attack) ? attack : PrimaryAttack;

        public IEnumerable<AbilityResource> GetPrimaryAttacks()
        {
            yield return PrimaryAttack;
            foreach (var attack in StancePrimaryAttacks.Values)
                if (attack != PrimaryAttack) yield return attack;
        }

        public bool HasValidStances()
        {
            if (RequiresDraw)
            {
                if (DrawnStance == DefaultStance || !StanceIdleAnimations.ContainsKey(DrawnStance) || StanceTransitions.Count == 0)
                    return false;
                bool ValidGuard(string id) => string.IsNullOrEmpty(id) ||
                    (id != DefaultStance && id != DrawnStance && StanceIdleAnimations.ContainsKey(id));
                if (!ValidGuard(FollowUpStance) || !ValidGuard(DerivedStance) ||
                    (!string.IsNullOrEmpty(FollowUpStance) && FollowUpStance == DerivedStance)) return false;
            }
            if (StanceIdleAnimations.Count == 0) return AnimationProfile?.HasAnimation("idle") == true && StanceTransitions.Count == 0
                && StanceMoveAnimations.Count == 0 && StanceMoveStartAnimations.Count == 0
                && StancePrimaryAttacks.Count == 0;
            if (!StanceIdleAnimations.ContainsKey(DefaultStance)) return false;
            foreach (var stance in StanceIdleAnimations)
                if (string.IsNullOrWhiteSpace(stance.Key) || string.IsNullOrWhiteSpace(stance.Value) ||
                    AnimationProfile?.HasAnimation(stance.Value) != true)
                    return false;
            if (StancePrimaryAttacks.Count > 0)
            {
                if (StancePrimaryAttacks.Count != StanceIdleAnimations.Count) return false;
                foreach (string stance in StanceIdleAnimations.Keys)
                    if (!StancePrimaryAttacks.TryGetValue(stance, out var attack) ||
                        attack?.Graph == null || string.IsNullOrWhiteSpace(attack.AbilityId)) return false;
            }
            if (StanceMoveAnimations.Count > 0)
            {
                if (StanceMoveAnimations.Count != StanceIdleAnimations.Count) return false;
                foreach (string stance in StanceIdleAnimations.Keys)
                    if (!StanceMoveAnimations.TryGetValue(stance, out string clip) ||
                        string.IsNullOrWhiteSpace(clip) || AnimationProfile?.IsLoop(clip) != true) return false;
            }
            foreach (var start in StanceMoveStartAnimations)
                if (!StanceMoveAnimations.ContainsKey(start.Key) || AnimationProfile?.IsOneShot(start.Value) != true)
                    return false;
            if (StanceParryFrames.X < 0 || StanceParryFrames.Y < StanceParryFrames.X) return false;
            if (StanceTransitions.Count > 0)
                foreach (string from in StanceIdleAnimations.Keys)
                    foreach (string to in StanceIdleAnimations.Keys)
                        if (from != to && AllowsSwitch(from, to) && (!StanceTransitions.TryGetValue(from + ">" + to, out string clip) ||
                            AnimationProfile?.IsOneShot(clip) != true ||
                            (StanceParryFrames.Y > 0 && (AnimationProfile.TransitionFrames == null ||
                             AnimationProfile.TransitionFrames.GetFrameCount(clip) < StanceParryFrames.Y))))
                            return false;
            return true;
        }

    }
}
