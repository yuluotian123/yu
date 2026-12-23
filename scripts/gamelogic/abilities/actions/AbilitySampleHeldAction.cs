namespace GameLogic
{
    // Sample at the contact marker. Releasing during hit stop must not change this branch.
    [GraphCallable("Sample Held Input", "技能 / 输入", GraphCallableUsage.Timeline,
        TimelineKind = GraphTimelineActionKind.Marker, ChineseName = "触点采样按住的输入")]
    public class AbilitySampleHeldAction : GraphActionBase
    {
        public string ActionName { get; set; } = string.Empty;
        public string HandlerLayer { get; set; } = "Combat";
        public string BufferedInput { get; set; } = string.Empty;
        public override string Description => $"Sample {ActionName} -> {BufferedInput}";

        public override void Execute(GraphExecutionContext context)
        {
            if (context?.GetUserData<FlowTimelineContext>()?.Phase != FlowTimelinePhase.Event) return;
            context.GetUserData<AbilityRuntime>()?.SampleHeldInput(ActionName, HandlerLayer, BufferedInput);
        }
    }
}
