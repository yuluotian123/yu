using Godot;

namespace GameLogic
{
    [Tool]
    [GlobalClass]
    public partial class AbilityActivationPolicy : Resource
    {
        [Export] public int Priority { get; set; }
        [Export] public bool CanInterrupt { get; set; } = true;
        [Export] public bool AllowConcurrent { get; set; }
        [Export] public bool BlocksMovement { get; set; }
        /// <summary>On the first locked step, face that step's input and discard walking momentum.</summary>
        [Export] public bool StopAndFaceInputOnStart { get; set; }
        [Export] public bool BlocksJump { get; set; }

        public static AbilityActivationPolicy Default => new();
    }
}
