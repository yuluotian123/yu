using Godot;

namespace GameLogic;

// TimeScale is engine-wide, so only the current hit owns its restoration.
internal static class CombatHitStop
{
    private static ulong _generation;
    private static Node _owner;

    private static ulong _changedFrame = ulong.MaxValue;
    private static float _frameScale;

    // Godot samples the scale once before physics and uses it again for this render delta.
    internal static float FrameTimeScale => _changedFrame == Engine.GetProcessFrames()
        ? _frameScale : (float)Engine.TimeScale;

    private static void SetScale(double value)
    {
        _frameScale = FrameTimeScale;
        _changedFrame = Engine.GetProcessFrames();
        Engine.TimeScale = value;
    }

    internal static void Start(Node owner, float duration, float scale)
    {
        if (duration <= 0f || !owner.IsInsideTree()) return;
        if (_owner != null) _owner.TreeExiting -= Restore;
        ulong token = ++_generation;
        _owner = owner;
        owner.TreeExiting += Restore;
        SetScale(Mathf.Clamp(scale, 0.0001f, 1f));
        owner.GetTree().CreateTimer(duration, true, false, true).Timeout += () =>
        {
            if (token == _generation) Restore();
        };
    }

    private static void Restore()
    {
        ++_generation;
        _owner.TreeExiting -= Restore;
        _owner = null;
        SetScale(1.0);
    }
}
