namespace GameLogic
{
    [GraphCallable("Current Weapon Attack", "技能 / 武器", GraphCallableUsage.Flow, ChineseName = "当前架势普攻")]
    public class AbilityCurrentWeaponAttackCondition : GraphConditionBase
    {
        public override string Description => "Current equipped stance attack";
        public override bool IsMet(GraphExecutionContext context)
        {
            var weapon = context?.GetUserData<GameObject3D>()?.GetComponent<WeaponEquipmentComponent3D>();
            return weapon?.CanRequestPrimaryAttack == true &&
                weapon.CurrentPrimaryAttack?.AbilityId == context.GetUserData<AbilityResource>()?.AbilityId;
        }
    }

    [GraphCallable("In Follow-Up Stance", "技能 / 武器", GraphCallableUsage.Flow, ChineseName = "当前处于续击架势")]
    public class AbilityInFollowUpStanceCondition : GraphConditionBase
    {
        public override string Description => "In follow-up stance";

        public override bool IsMet(GraphExecutionContext context)
        {
            var equipment = context?.GetUserData<GameObject3D>()?.GetComponent<WeaponEquipmentComponent3D>();
            string followUp = equipment?.CurrentWeapon?.FollowUpStance;
            return !string.IsNullOrEmpty(followUp) && equipment.CurrentStance == followUp;
        }
    }
}
