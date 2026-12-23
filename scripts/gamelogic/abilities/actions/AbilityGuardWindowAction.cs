namespace GameLogic
{
    [GraphCallable("Guard Window", "技能 / 武器", GraphCallableUsage.Timeline,
        TimelineKind = GraphTimelineActionKind.Clip, ChineseName = "正面格挡窗口")]
    public class AbilityGuardWindowAction : GraphActionBase
    {
        private const string ActiveClip = "Weapon:GuardClip";
        public override string Description => "正面格挡一次";

        // The graph asset is shared. Each ability activation owns its guard.
        public override void Execute(GraphExecutionContext context)
        {
            var ability = context?.GetUserData<AbilityRuntime>();
            var timeline = context?.GetUserData<FlowTimelineContext>();
            if (ability == null || timeline == null) return;
            if (timeline.Phase == FlowTimelinePhase.Start)
                ability.SetData(ActiveClip, timeline.ClipId);
            else if (timeline.Phase is FlowTimelinePhase.Complete or FlowTimelinePhase.Cancel &&
                     ability.GetData<string>(ActiveClip) == timeline.ClipId)
                ability.SetData(ActiveClip, null);
        }

        internal static bool IsOpen(AbilityRuntime ability) =>
            ability?.IsRunning == true && ability.TryGetData(ActiveClip, out string _);

        internal static bool TryConsume(AbilityRuntime ability)
        {
            if (!IsOpen(ability)) return false;
            ability.SetData(ActiveClip, null);
            return true;
        }
    }
}
