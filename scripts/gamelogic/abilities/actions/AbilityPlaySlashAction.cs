using Godot;

namespace GameLogic;

[GraphCallable("Play Weapon Slash", "动画与表现 / 特效", GraphCallableUsage.Timeline,
    TimelineKind = GraphTimelineActionKind.Clip, ChineseName = "武器刀光")]
public class AbilityPlaySlashAction : GraphActionBase
{
    public string SlashProfilePath { get; set; } = string.Empty;
    public string EffectKey { get; set; } = "weapon-slash";
    public override string Description => $"Weapon slash: {EffectKey}";

    public override void Execute(GraphExecutionContext context)
    {
        var player = context?.GetUserData<AbilitySystemComponent3D>()?.Effects;
        var timeline = context?.GetUserData<FlowTimelineContext>();
        if (player == null || timeline == null) return;
        switch (timeline.Phase)
        {
            case FlowTimelinePhase.Start:
                player.PlaySlash(EffectKey, GD.Load<WeaponSlashProfile>(SlashProfilePath), context);
                break;
            case FlowTimelinePhase.Update:
                player.SyncSlash(EffectKey, context, timeline.ClipTime);
                break;
            case FlowTimelinePhase.Complete:
                player.StopSlash(EffectKey, context, immediate: false);
                break;
            case FlowTimelinePhase.Cancel:
                player.StopSlash(EffectKey, context, immediate: true);
                break;
        }
    }

    public override void Validate(GraphAsset graph, string nodeId, GraphValidationResult result)
    {
        base.Validate(graph, nodeId, result);
        if (string.IsNullOrWhiteSpace(EffectKey) || string.IsNullOrWhiteSpace(SlashProfilePath) ||
            !ResourceLoader.Exists(SlashProfilePath) || GD.Load<Resource>(SlashProfilePath) is not WeaponSlashProfile { IsValid: true })
            result.AddError("武器刀光需要特效键与有效的 WeaponSlashProfile 资源。", nodeId);
    }

#if TOOLS
    public override Control CreateEditUI(GraphEditorContext context)
    {
        var root = new VBoxContainer();
        root.AddChild(GraphEditorUi.BuildLineEditRow("刀光配置", SlashProfilePath, "res://...tres", value => SlashProfilePath = value));
        root.AddChild(GraphEditorUi.BuildLineEditRow("特效键", EffectKey, "weapon-slash", value => EffectKey = value));
        return root;
    }
#endif
}

