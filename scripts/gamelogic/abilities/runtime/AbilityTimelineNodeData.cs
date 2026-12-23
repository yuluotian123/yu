using System.Collections.Generic;
using System.Linq;

namespace GameLogic
{
    public class AbilityTimelineNodeData : FlowTimelineNodeData
    {
        // Two mutually exclusive paths may start the same timeline at time zero.
        // Each port keeps its single incoming connection.
        public string AlternateEntryName { get; set; } = string.Empty;
        public override int GetInputCount() => string.IsNullOrWhiteSpace(AlternateEntryName) ? 1 : 2;
        public override string GetInputPortName(int port) => port == 1 ? AlternateEntryName : "In";

        public override List<string> GetGraphTypes() => new() { AbilityFlowGraphAsset.AbilityGraphTypeName };
        public override string GetMenuName() => "Ability Timeline";
        public override bool CanBePrime() => true;

        public override void Validate(GraphAsset graph, GraphValidationResult result)
        {
            base.Validate(graph, result);
            if (graph is not AbilityFlowGraphAsset abilityGraph ||
                abilityGraph.Nodes.Any(node => node is FlowEntryNodeData or AbilityInputNodeData))
                return;

            List<AbilityTimelineNodeData> timelines = abilityGraph.Nodes.OfType<AbilityTimelineNodeData>().ToList();
            if (timelines.Count != 1 && timelines.FirstOrDefault()?.Id == Id)
                result.AddError("An AbilityFlowGraph without Entry requires exactly one Ability Timeline.", Id);
        }
    }
}
