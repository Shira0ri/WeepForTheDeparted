using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

[StructLayout(LayoutKind.Auto)]
internal readonly struct NaughtSlashArcDef
{
    public int SweepFrames { get; init; }
    public int GatherFrames { get; init; }
    public float CreepAmt { get; init; }
    public float BurstTaut { get; init; }
    public float LandPop { get; init; }
    public int Life { get; init; }
    public int ErodeStart { get; init; }
    public int ErodeFrames { get; init; }
    public float ColorShiftDelay { get; init; }
    public float ColorShiftFrames { get; init; }
    public int DamageStart { get; init; }
    public int DamageEnd { get; init; }

    public float Rot { get; init; }
    public float Span { get; init; }
    public float Thick { get; init; }
    public float HalfX { get; init; }
    public float HalfY { get; init; }
    public float Flip { get; init; }
    public float DepthSign { get; init; }
    public float OffsetAlongAim { get; init; }

    public float Opacity { get; init; }
    public float FrontGlow { get; init; }
    public float TailErode { get; init; }
    public float FlashPower { get; init; }
    public float RazorTailWiden { get; init; }
    public float FarDim { get; init; }
    public float Seed { get; init; }

    public float BrushInk { get; init; }
    public float DryBrush { get; init; }
    public float SplitTail { get; init; }

    public Vector3 ColCore { get; init; }
    public Vector3 ColMid { get; init; }
    public Vector3 ColDeep { get; init; }
    public Vector3 ColEdge { get; init; }
}

[StructLayout(LayoutKind.Auto)]
internal readonly struct NaughtSlashBandSample
{
    public readonly Vector2 Center;
    public readonly float Width;

    public NaughtSlashBandSample(Vector2 center, float width)
    {
        Center = center;
        Width = width;
    }
}
