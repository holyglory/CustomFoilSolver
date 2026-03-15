namespace CustomFoilSolver.Contracts;

public sealed record MeshVisualizationRequestOptions(
    int Width = 1400,
    int Height = 900,
    bool ShowCellFill = true,
    bool ShowFaceWireframe = true,
    bool ShowBoundaryLabels = true,
    bool ShowQualityOverlay = true)
{
    public int Width { get; } = Width > 0
        ? Width
        : throw new ArgumentOutOfRangeException(nameof(Width), "Mesh visualization width must be positive.");

    public int Height { get; } = Height > 0
        ? Height
        : throw new ArgumentOutOfRangeException(nameof(Height), "Mesh visualization height must be positive.");

    public bool ShowCellFill { get; } = ShowCellFill;

    public bool ShowFaceWireframe { get; } = ShowFaceWireframe;

    public bool ShowBoundaryLabels { get; } = ShowBoundaryLabels;

    public bool ShowQualityOverlay { get; } = ShowQualityOverlay;
}
