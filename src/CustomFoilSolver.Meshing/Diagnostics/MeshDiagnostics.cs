using CustomFoilSolver.Meshing.Contracts;

namespace CustomFoilSolver.Meshing.Diagnostics;

public sealed record MeshQualityReport(
    bool Accepted,
    int CellCount,
    double MinimumSignedCellArea,
    double MaximumAspectRatio,
    double MinimumCornerAngleDegrees,
    double MinimumFaceOrthogonality,
    int WakeCellCount,
    int CompressedLayerCount,
    int NarrowGapPairCount,
    double AverageBodyTouchingCellArea,
    double BodyTouchingCellAreaStandardDeviation,
    double AverageBodyCrossingLength,
    double BodyCrossingLengthStandardDeviation,
    int SharpCornerCellCount,
    int VeryHighAspectRatioCellCount,
    MeshGenerationDiagnostics Diagnostics)
{
    public MeshGenerationDiagnostics Diagnostics { get; } = Diagnostics ?? throw new ArgumentNullException(nameof(Diagnostics));
}
