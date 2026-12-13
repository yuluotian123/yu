using System;
using Godot;

namespace GameLogic;

[Tool, GlobalClass]
public partial class WeaponSlashProfile : Resource
{
    public enum SlashStyle { Arc = 0, ObliqueRing = 1, Thrust = 2 }

    [Export] public SlashStyle Style { get; set; } = SlashStyle.Arc;
    [Export] public StringName Animation { get; set; } = "";
    [Export] public float StartTimeSeconds { get; set; }
    [Export] public float EndTimeSeconds { get; set; }
    [Export] public float FadeEndTimeSeconds { get; set; }
    [Export] public float StartAngleDegrees { get; set; }
    [Export] public float EndAngleDegrees { get; set; }
    [Export] public Vector2 CenterOffsetPx { get; set; }
    [Export] public float RadiusPx { get; set; } = 128f;
    [Export] public float ThicknessPx { get; set; } = 16f;
    [Export(PropertyHint.Range, "0.1,3.0,0.05")] public float Intensity { get; set; } = 1f;
    [Export(PropertyHint.Range, "48,64,1")] public int PixelQuantSteps { get; set; } = 56;
    [Export] public Vector2I CanvasSizePx { get; set; } = new(512, 384);
    [Export] public Vector2I PivotPx { get; set; } = new(256, 347);
    [Export] public Color CoreColor { get; set; } = new("#FFF8E2");
    [Export] public Color MidColor { get; set; } = new("#FFD166");
    [Export] public Color EdgeColor { get; set; } = new("#E57F2E");

    [ExportGroup("Oblique Ring")]
    [Export(PropertyHint.Range, "0.1,1.0,0.01")] public float PlaneScaleY { get; set; } = 0.34f;
    [Export] public float PlaneTiltDegrees { get; set; } = 0f;
    [Export] public bool DepthLayeringEnabled { get; set; } = true;

    [ExportGroup("Thrust Mach")]
    [Export] public float SonicRingRadiusPx { get; set; } = 34f;
    [Export(PropertyHint.Range, "0,4,1")] public int SonicRingCount { get; set; } = 2;

    [ExportGroup("Trace")]
    [Export] public float[] TraceFractions { get; set; } = Array.Empty<float>();
    [Export] public Vector2[] TraceCenterOffsetsPx { get; set; } = Array.Empty<Vector2>();
    [Export] public float[] TraceRadiiPx { get; set; } = Array.Empty<float>();
    [Export] public float[] TraceAnglesDeg { get; set; } = Array.Empty<float>();

    [ExportGroup("Impact Flash")]
    [Export] public bool ImpactFlashEnabled { get; set; }
    [Export] public float ImpactFlashStartTimeSeconds { get; set; } = -1f;
    [Export] public Vector2 ImpactFlashPointPx { get; set; }
    [Export] public float ImpactFlashDurationSeconds { get; set; }

    public float ResolvedImpactFlashStartSeconds =>
        ImpactFlashStartTimeSeconds >= 0f ? ImpactFlashStartTimeSeconds : EndTimeSeconds;

    public float TotalDurationSeconds() => ImpactFlashEnabled
        ? Mathf.Max(FadeEndTimeSeconds, ResolvedImpactFlashStartSeconds + ImpactFlashDurationSeconds) : FadeEndTimeSeconds;

    public bool IsValid
    {
        get
        {
            if (Animation == null || Animation.IsEmpty || !(StartTimeSeconds >= 0f && EndTimeSeconds > StartTimeSeconds &&
                FadeEndTimeSeconds >= EndTimeSeconds && float.IsFinite(FadeEndTimeSeconds)) ||
                !float.IsFinite(StartAngleDegrees) || !float.IsFinite(EndAngleDegrees) || !CenterOffsetPx.IsFinite() ||
                !(RadiusPx > 0 && float.IsFinite(RadiusPx) && ThicknessPx > 0 && float.IsFinite(ThicknessPx)) ||
                !(Intensity >= .1f && Intensity <= 3f) || PixelQuantSteps is < 48 or > 64 ||
                CanvasSizePx.X <= 0 || CanvasSizePx.Y <= 0 || !new Rect2I(Vector2I.Zero, CanvasSizePx).HasPoint(PivotPx))
                return false;
            if (ImpactFlashEnabled && (!ImpactFlashPointPx.IsFinite() ||
                !float.IsFinite(ImpactFlashStartTimeSeconds) || ResolvedImpactFlashStartSeconds < StartTimeSeconds ||
                !(ImpactFlashDurationSeconds > 0 && float.IsFinite(TotalDurationSeconds()))))
                return false;
            if (!Enum.IsDefined(Style)) return false;
            if (Style == SlashStyle.ObliqueRing &&
                (!(PlaneScaleY >= .1f && PlaneScaleY <= 1f) || !float.IsFinite(PlaneTiltDegrees))) return false;
            if (Style == SlashStyle.Thrust &&
                (!(SonicRingRadiusPx > 0 && float.IsFinite(SonicRingRadiusPx)) || SonicRingCount is < 0 or > 4)) return false;
            int n = TraceFractions?.Length ?? 0;
            if ((TraceCenterOffsetsPx?.Length ?? 0) != n || (TraceRadiiPx?.Length ?? 0) != n ||
                (TraceAnglesDeg?.Length ?? 0) != n) return false;
            if (n == 0) return true;
            if (n < 2 || TraceFractions[0] != 0f || TraceFractions[^1] != 1f) return false;
            for (int i = 0; i < n; i++)
                if ((i > 0 && !(TraceFractions[i] > TraceFractions[i - 1])) || !TraceCenterOffsetsPx[i].IsFinite() ||
                    !(TraceRadiiPx[i] > 0 && float.IsFinite(TraceRadiiPx[i])) || !float.IsFinite(TraceAnglesDeg[i]))
                    return false;
            return true;
        }
    }
}

