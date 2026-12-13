using System.Collections.Generic;
using Godot;

public partial class FlowTimelineNodeData : GraphNodeData, IFlowNode
{
    public float Duration { get; set; } = 1f;
    public List<FlowTimelineTrack> Tracks { get; set; } = new();
    public List<FlowTimelineMarker> Markers { get; set; } = new();
    public List<GraphActionBase> CancelActions { get; set; } = new();

    public override List<string> GetGraphTypes() => new() { FlowGraphAsset.GraphTypeName };
    public override string GetCategory() => "Flow";
    public override string GetDisplayName() => $"FlowTimeline";
    public override string GetMenuName() => "Timeline";
    public override List<string> GetSearchKeywords() => new() { "ability", "timeline", "clip", "track" };
    public override Color GetNodeColor() => new(0.48f, 0.58f, 0.95f);
    public override int GetInputCount() => 1;
    public override int GetOutputCount() => 1;
    public override bool CanBePrime() => false;
    public override string GetOutputPortName(int port) => "Completed";

    public override void Validate(GraphAsset graph, GraphValidationResult result)
    {
        NormalizeTimelineData();

        var clipIds = new HashSet<string>(System.StringComparer.Ordinal);
        for (int trackIndex = 0; trackIndex < Tracks.Count; trackIndex++)
        {
            FlowTimelineTrack track = Tracks[trackIndex];
            if (track?.Clips == null)
                continue;

            for (int clipIndex = 0; clipIndex < track.Clips.Count; clipIndex++)
            {
                FlowTimelineClip clip = track.Clips[clipIndex];
                clip?.Action?.Validate(graph, Id, result);
                if (clip?.Action != null && !GraphTimelineActionRules.Supports(clip.Action.GetType(), GraphTimelineActionKind.Clip))
                    result.AddError($"动作 {clip.Action.Description} 不支持 Clip；请选择持续动作，瞬时动作用 Marker，异步任务使用 Action 节点。", Id);
                if (clip == null || clipIds.Add(clip.Id))
                    continue;

                result.AddError(
                    $"Timeline clip Id is duplicated: '{clip.Id}'.",
                    Id);

            }
        }

        foreach (FlowTimelineMarker marker in Markers)
            foreach (GraphActionBase action in marker?.Actions ?? new List<GraphActionBase>())
            {
                action?.Validate(graph, Id, result);
                if (action != null && !GraphTimelineActionRules.Supports(action.GetType(), GraphTimelineActionKind.Marker))
                    result.AddError($"动作 {action.Description} 不支持 Marker；请选择瞬时动作，持续动作用 Clip，异步任务使用 Action 节点。", Id);
            }
        foreach (GraphActionBase action in CancelActions)
            action?.Validate(graph, Id, result);
    }

    public void Enter(FlowGraphRuntime runtime, GraphExecutionContext context)
    {
        NormalizeTimelineData();

        var data = new TimelineRuntimeData();
        runtime.SetNodeData(Id, data);

        FireMarkers(context, data, 0f, 0f);
        EnterClipsAt(context, data, 0f);

        if (Duration <= 0f)
        {
            data.Completed = true;
            CompleteActiveClips(context, data, 0f);
        }
    }

    public void Tick(FlowGraphRuntime runtime, GraphExecutionContext context, double delta)
    {
        NormalizeTimelineData();

        var data = runtime.GetNodeData<TimelineRuntimeData>(Id);
        // Accumulate physics time before rounding to the float precision of authored keys.
        float previousTime = (float)data.Elapsed;
        data.Elapsed = System.Math.Min(Duration, data.Elapsed + delta);
        float nextTime = (float)data.Elapsed;
        EvaluateClips(context, data, previousTime, nextTime, (float)delta);
        FireMarkers(context, data, previousTime, nextTime);

        if (nextTime >= Duration)
        {
            data.Completed = true;
            CompleteActiveClips(context, data, nextTime);
        }
    }

    public bool TryGetCompletion(FlowGraphRuntime runtime, GraphExecutionContext context, out NodeCompletion completion)
    {
        if (Duration <= 0f ||
            runtime.TryGetNodeData<TimelineRuntimeData>(Id, out var data) &&
            data.Completed)
        {
            completion = NodeCompletion.Completed();
            return true;
        }

        completion = default;
        return false;
    }

    public void Exit(FlowGraphRuntime runtime, GraphExecutionContext context)
    {
        var data = runtime.GetNodeData<TimelineRuntimeData>(Id);
        if (!data.Completed)
        {
            float time = (float)data.Elapsed;
            CancelActiveClips(context, data, time);
            ExecuteActions(context, data, CancelActions, FlowTimelinePhase.Cancel, time, time, 0f);
        }

        runtime.ClearNodeData(Id);
    }
}
