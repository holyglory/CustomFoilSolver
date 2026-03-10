using CustomFoilSolver.Meshing.Contracts;

namespace CustomFoilSolver.Meshing.Sizing;

public static class BoundaryLayerDefaults
{
    public static MeshWallSpacingAssumption ConservativeEnvelope { get; } = new(
        AssumptionId: "BL_DEFAULT_CONSERVATIVE",
        ReferenceReynoldsNumber: 3_000_000.0,
        TargetWallYPlus: 1.0,
        FirstLayerHeight: 5.0e-6,
        Notes: "Conservative default envelope for wall-resolved airfoil meshing when no operating-point hint is supplied.");
}
