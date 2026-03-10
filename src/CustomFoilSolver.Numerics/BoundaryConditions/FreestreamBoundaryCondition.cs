using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Physics;

namespace CustomFoilSolver.Numerics.BoundaryConditions;

public sealed class FreestreamBoundaryCondition
{
    public FreestreamBoundaryCondition(
        LowMachPrimitiveState primitiveState,
        IReadOnlyList<int> farfieldZoneIndices)
    {
        PrimitiveState = primitiveState ?? throw new ArgumentNullException(nameof(primitiveState));
        FarfieldZoneIndices = farfieldZoneIndices?.ToArray() ?? throw new ArgumentNullException(nameof(farfieldZoneIndices));
        if (FarfieldZoneIndices.Count == 0)
        {
            throw new ArgumentException("At least one farfield zone index is required.", nameof(farfieldZoneIndices));
        }
    }

    public LowMachPrimitiveState PrimitiveState { get; }

    public IReadOnlyList<int> FarfieldZoneIndices { get; }

    public double Density => PrimitiveState.Density;

    public double VelocityX => PrimitiveState.VelocityX;

    public double VelocityY => PrimitiveState.VelocityY;

    public double StaticPressure => PrimitiveState.StaticPressure;

    public double SpeedMetersPerSecond => Math.Sqrt((VelocityX * VelocityX) + (VelocityY * VelocityY));

    public static FreestreamBoundaryCondition Create(
        ControlVolumeMesh mesh,
        SimulationCase simulationCase,
        LowMachFlowModel flowModel)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(simulationCase);
        ArgumentNullException.ThrowIfNull(flowModel);

        var farfieldZoneIndices = mesh.BoundaryZones
            .Where(zone => zone.BoundaryType == SolverBoundaryType.Farfield)
            .Select(zone => zone.ZoneIndex)
            .ToArray();

        if (farfieldZoneIndices.Length == 0)
        {
            throw new InvalidOperationException("A steady solve requires at least one farfield boundary zone.");
        }

        return new FreestreamBoundaryCondition(
            flowModel.CreateFreestreamPrimitiveState(simulationCase.Medium, simulationCase.Freestream),
            farfieldZoneIndices);
    }
}
