using System.Diagnostics;
using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Numerics.BoundaryConditions;
using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.LinearAlgebra;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Operators;
using CustomFoilSolver.Numerics.Physics;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Surface;

namespace CustomFoilSolver.Numerics.Solvers;

internal sealed record SegregatedFlowIterationMetrics(
    double MaximumMassResidual,
    double L2MassResidual,
    double BoundaryMassImbalance,
    double MaximumMomentumXResidual,
    double MaximumMomentumYResidual,
    double MaximumPressureCorrection,
    double MinimumDensity,
    double MaximumDensity,
    LinearSolveEvidence? MomentumXLinearSolve = null,
    LinearSolveEvidence? MomentumYLinearSolve = null,
    LinearSolveEvidence? PressureCorrectionLinearSolve = null,
    int PressureCorrectionSweepCount = 0,
    double IterationSolveMilliseconds = 0.0,
    TransportDiscretizationKind TransportScheme = TransportDiscretizationKind.FirstOrderUpwind,
    double MinimumGaugePressure = 0.0,
    double MaximumGaugePressure = 0.0,
    int PressureFloorHitCount = 0,
    int PressureFloorActiveCellCount = 0,
    double MinimumAppliedPressureCorrection = 0.0,
    double MaximumAppliedPressureCorrection = 0.0)
{
    public double MaximumMassResidual { get; } = MaximumMassResidual >= 0.0 && double.IsFinite(MaximumMassResidual)
        ? MaximumMassResidual
        : throw new ArgumentOutOfRangeException(nameof(MaximumMassResidual));

    public double L2MassResidual { get; } = L2MassResidual >= 0.0 && double.IsFinite(L2MassResidual)
        ? L2MassResidual
        : throw new ArgumentOutOfRangeException(nameof(L2MassResidual));

    public double BoundaryMassImbalance { get; } = double.IsFinite(BoundaryMassImbalance)
        ? BoundaryMassImbalance
        : throw new ArgumentOutOfRangeException(nameof(BoundaryMassImbalance));

    public double MaximumMomentumXResidual { get; } = MaximumMomentumXResidual >= 0.0 && double.IsFinite(MaximumMomentumXResidual)
        ? MaximumMomentumXResidual
        : throw new ArgumentOutOfRangeException(nameof(MaximumMomentumXResidual));

    public double MaximumMomentumYResidual { get; } = MaximumMomentumYResidual >= 0.0 && double.IsFinite(MaximumMomentumYResidual)
        ? MaximumMomentumYResidual
        : throw new ArgumentOutOfRangeException(nameof(MaximumMomentumYResidual));

    public double MaximumPressureCorrection { get; } = MaximumPressureCorrection >= 0.0 && double.IsFinite(MaximumPressureCorrection)
        ? MaximumPressureCorrection
        : throw new ArgumentOutOfRangeException(nameof(MaximumPressureCorrection));

    public double MinimumDensity { get; } = MinimumDensity > 0.0 && double.IsFinite(MinimumDensity)
        ? MinimumDensity
        : throw new ArgumentOutOfRangeException(nameof(MinimumDensity));

    public double MaximumDensity { get; } = MaximumDensity >= MinimumDensity && double.IsFinite(MaximumDensity)
        ? MaximumDensity
        : throw new ArgumentOutOfRangeException(nameof(MaximumDensity));

    public LinearSolveEvidence? MomentumXLinearSolve { get; } = MomentumXLinearSolve;

    public LinearSolveEvidence? MomentumYLinearSolve { get; } = MomentumYLinearSolve;

    public LinearSolveEvidence? PressureCorrectionLinearSolve { get; } = PressureCorrectionLinearSolve;

    public int PressureCorrectionSweepCount { get; } = PressureCorrectionSweepCount >= 0
        ? PressureCorrectionSweepCount
        : throw new ArgumentOutOfRangeException(nameof(PressureCorrectionSweepCount));

    public double IterationSolveMilliseconds { get; } = IterationSolveMilliseconds >= 0.0 && double.IsFinite(IterationSolveMilliseconds)
        ? IterationSolveMilliseconds
        : throw new ArgumentOutOfRangeException(nameof(IterationSolveMilliseconds));

    public TransportDiscretizationKind TransportScheme { get; } = Enum.IsDefined(TransportScheme)
        ? TransportScheme
        : throw new ArgumentOutOfRangeException(nameof(TransportScheme));

    public double MinimumGaugePressure { get; } = double.IsFinite(MinimumGaugePressure)
        ? MinimumGaugePressure
        : throw new ArgumentOutOfRangeException(nameof(MinimumGaugePressure));

    public double MaximumGaugePressure { get; } = double.IsFinite(MaximumGaugePressure) && MaximumGaugePressure >= MinimumGaugePressure
        ? MaximumGaugePressure
        : throw new ArgumentOutOfRangeException(nameof(MaximumGaugePressure));

    public int PressureFloorHitCount { get; } = PressureFloorHitCount >= 0
        ? PressureFloorHitCount
        : throw new ArgumentOutOfRangeException(nameof(PressureFloorHitCount));

    public int PressureFloorActiveCellCount { get; } = PressureFloorActiveCellCount >= 0
        ? PressureFloorActiveCellCount
        : throw new ArgumentOutOfRangeException(nameof(PressureFloorActiveCellCount));

    public double MinimumAppliedPressureCorrection { get; } = double.IsFinite(MinimumAppliedPressureCorrection)
        ? MinimumAppliedPressureCorrection
        : throw new ArgumentOutOfRangeException(nameof(MinimumAppliedPressureCorrection));

    public double MaximumAppliedPressureCorrection { get; } = double.IsFinite(MaximumAppliedPressureCorrection)
        && MaximumAppliedPressureCorrection >= MinimumAppliedPressureCorrection
        ? MaximumAppliedPressureCorrection
        : throw new ArgumentOutOfRangeException(nameof(MaximumAppliedPressureCorrection));
}

internal sealed class SegregatedFlowSolverCore
{
    private const double NonOrthogonalCorrectionBlend = 0.15;
    private readonly ControlVolumeMesh mesh;
    private readonly FiniteVolumeTopology topology;
    private readonly LowMachFlowModel flowModel;
    private readonly BiCgStabSolver linearSolver = new();

    public SegregatedFlowSolverCore(ControlVolumeMesh mesh, LowMachFlowModel flowModel)
    {
        this.mesh = mesh ?? throw new ArgumentNullException(nameof(mesh));
        this.flowModel = flowModel ?? throw new ArgumentNullException(nameof(flowModel));
        topology = FiniteVolumeTopology.Build(mesh);
    }

    public SegregatedFlowIterationMetrics Advance(
        SimulationCase simulationCase,
        FlowFieldState fields,
        FreestreamBoundaryCondition freestreamBoundary,
        ReadOnlySpan<double> eddyViscosity,
        RansNumericalControls controls,
        double masterRelaxationFactor,
        bool useSecondOrder = false)
    {
        ArgumentNullException.ThrowIfNull(simulationCase);
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(freestreamBoundary);
        ArgumentNullException.ThrowIfNull(controls);

        if (eddyViscosity.Length != 0 && eddyViscosity.Length != mesh.CellCount)
        {
            throw new ArgumentException("Eddy-viscosity buffer must be empty or match the mesh cell count.", nameof(eddyViscosity));
        }

        var stopwatch = Stopwatch.StartNew();
        var transportScheme = useSecondOrder
            ? TransportDiscretizationKind.BoundedSecondOrderUpwind
            : TransportDiscretizationKind.FirstOrderUpwind;
        var density = freestreamBoundary.Density;
        var referencePressure = freestreamBoundary.StaticPressure;
        var dynamicPressure = 0.5 * density * freestreamBoundary.SpeedMetersPerSecond * freestreamBoundary.SpeedMetersPerSecond;
        var pressureMagnitudeLimit = Math.Max(0.80 * referencePressure, 50.0 * dynamicPressure);
        var pressureFloor = -pressureMagnitudeLimit;
        var pressureCeiling = pressureMagnitudeLimit;
        var molecularViscosity = simulationCase.Medium.DynamicViscosityPascalSeconds;
        var pressure = ExtractPressure(fields, flowModel.HeatCapacityRatio, referencePressure);
        var velocityX = ExtractVelocity(fields, xComponent: true);
        var velocityY = ExtractVelocity(fields, xComponent: false);
        var pressureGradientX = new double[mesh.CellCount];
        var pressureGradientY = new double[mesh.CellCount];
        var dudx = new double[mesh.CellCount];
        var dudy = new double[mesh.CellCount];
        var dvdx = new double[mesh.CellCount];
        var dvdy = new double[mesh.CellCount];
        var momentumDiagonalX = new double[mesh.CellCount];
        var momentumDiagonalY = new double[mesh.CellCount];
        var faceMassFlux = new double[mesh.FaceCount];
        var boundaryZoneMassFluxes = new double[mesh.BoundaryZoneCount];
        var lastPressureCorrection = new double[mesh.CellCount];

        InitializeMomentumDiagonal(momentumDiagonalX, density, molecularViscosity, freestreamBoundary.SpeedMetersPerSecond, controls.FlowPseudoTimeScale);
        InitializeMomentumDiagonal(momentumDiagonalY, density, molecularViscosity, freestreamBoundary.SpeedMetersPerSecond, controls.FlowPseudoTimeScale);
        ComputePressureGradient(pressure, pressureGradientX, pressureGradientY, freestreamBoundary);
        ComputeVelocityGradients(velocityX, velocityY, freestreamBoundary, dudx, dudy, dvdx, dvdy);
        UpdateFaceMassFluxes(
            velocityX,
            velocityY,
            pressure,
            pressureGradientX,
            pressureGradientY,
            momentumDiagonalX,
            momentumDiagonalY,
            dudx,
            dudy,
            dvdx,
            dvdy,
            freestreamBoundary,
            density,
            faceMassFlux);

        // Equation-specific relaxation controls are already tuned on their own scale. Multiplying them by
        // the legacy master factor over-damps the solve and makes benchmark cases look artificially stalled.
        var momentumRelaxation = ResolveEquationRelaxation(masterRelaxationFactor, controls.MomentumRelaxation, 0.05, 0.95);
        var pressureRelaxation = ResolveEquationRelaxation(masterRelaxationFactor, controls.PressureRelaxation, 0.05, 0.95);

        var xSolve = SolveMomentumComponent(
            simulationCase,
            velocityX,
            velocityY,
            faceMassFlux,
            eddyViscosity,
            freestreamBoundary,
            density,
            molecularViscosity,
            controls,
            momentumRelaxation,
            xComponent: true,
            diagonalBuffer: momentumDiagonalX,
            pressureGradientComponent: pressureGradientX,
            gradientX: dudx,
            gradientY: dudy,
            transportScheme: transportScheme);
        var ySolve = SolveMomentumComponent(
            simulationCase,
            velocityX,
            velocityY,
            faceMassFlux,
            eddyViscosity,
            freestreamBoundary,
            density,
            molecularViscosity,
            controls,
            momentumRelaxation,
            xComponent: false,
            diagonalBuffer: momentumDiagonalY,
            pressureGradientComponent: pressureGradientY,
            gradientX: dvdx,
            gradientY: dvdy,
            transportScheme: transportScheme);

        xSolve.Solution.CopyTo(velocityX, 0);
        ySolve.Solution.CopyTo(velocityY, 0);

        ComputeVelocityGradients(velocityX, velocityY, freestreamBoundary, dudx, dudy, dvdx, dvdy);
        UpdateFaceMassFluxes(
            velocityX,
            velocityY,
            pressure,
            pressureGradientX,
            pressureGradientY,
            momentumDiagonalX,
            momentumDiagonalY,
            dudx,
            dudy,
            dvdx,
            dvdy,
            freestreamBoundary,
            density,
            faceMassFlux);
        CopyFaceMassFlux(faceMassFlux, fields);
        FiniteVolumeOperators.ComputeCellMassResiduals(mesh, fields, boundaryZoneMassFluxes);

        var pressureCorrectionGradientX = new double[mesh.CellCount];
        var pressureCorrectionGradientY = new double[mesh.CellCount];
        var appliedPressureCorrection = new double[mesh.CellCount];
        var maximumPressureCorrection = 0.0;
        var pressureCorrectionSweepCount = 0;
        var pressureFloorHitCount = 0;
        LinearSolveEvidence? pressureCorrectionEvidence = null;
        var minimumAppliedPressureCorrection = double.PositiveInfinity;
        var maximumAppliedPressureCorrection = double.NegativeInfinity;
        var continuityResidualTolerance = Math.Max(
            1.0e-3,
            1.0e-5 * density * freestreamBoundary.SpeedMetersPerSecond * Math.Max(simulationCase.Mesh.Recipe.ReferenceChord, 1.0));

        for (var sweep = 0; sweep < controls.MaximumPressureCorrectionIterations; sweep++)
        {
            var pressureCorrectionSolve = SolvePressureCorrection(
                density,
                momentumDiagonalX,
                momentumDiagonalY,
                controls,
                freestreamBoundary,
                fields);
            pressureCorrectionEvidence = LinearSolveEvidence.From(pressureCorrectionSolve.LinearSolve);
            pressureCorrectionSweepCount = sweep + 1;
            var sweepMaximumPressureCorrection = 0.0;
            for (var cellIndex = 0; cellIndex < mesh.CellCount; cellIndex++)
            {
                var inverseDiagonalX = mesh.CellArea[cellIndex] / Math.Max(momentumDiagonalX[cellIndex], 1.0e-9);
                var inverseDiagonalY = mesh.CellArea[cellIndex] / Math.Max(momentumDiagonalY[cellIndex], 1.0e-9);
                var rawPressureCorrection = pressureCorrectionSolve.Correction[cellIndex];
                var unclampedPressure = pressure[cellIndex] + (pressureRelaxation * rawPressureCorrection);
                var updatedPressure = Math.Clamp(unclampedPressure, pressureFloor, pressureCeiling);
                if (updatedPressure <= pressureFloor + 1.0e-9 && unclampedPressure < pressureFloor)
                {
                    pressureFloorHitCount++;
                }

                var appliedPressureDelta = updatedPressure - pressure[cellIndex];
                var effectivePressureCorrection = pressureRelaxation > 1.0e-12
                    ? appliedPressureDelta / pressureRelaxation
                    : 0.0;
                appliedPressureCorrection[cellIndex] = Math.Clamp(
                    effectivePressureCorrection,
                    Math.Min(rawPressureCorrection, 0.0),
                    Math.Max(rawPressureCorrection, 0.0));
                minimumAppliedPressureCorrection = Math.Min(minimumAppliedPressureCorrection, appliedPressureDelta);
                maximumAppliedPressureCorrection = Math.Max(maximumAppliedPressureCorrection, appliedPressureDelta);
                pressure[cellIndex] = updatedPressure;
                sweepMaximumPressureCorrection = Math.Max(
                    sweepMaximumPressureCorrection,
                    Math.Abs(appliedPressureCorrection[cellIndex]));
            }

            appliedPressureCorrection.CopyTo(lastPressureCorrection, 0);
            ComputePressureCorrectionGradient(
                appliedPressureCorrection,
                pressureCorrectionGradientX,
                pressureCorrectionGradientY,
                freestreamBoundary);
            for (var cellIndex = 0; cellIndex < mesh.CellCount; cellIndex++)
            {
                var inverseDiagonalX = mesh.CellArea[cellIndex] / Math.Max(momentumDiagonalX[cellIndex], 1.0e-9);
                var inverseDiagonalY = mesh.CellArea[cellIndex] / Math.Max(momentumDiagonalY[cellIndex], 1.0e-9);
                velocityX[cellIndex] -= inverseDiagonalX * pressureCorrectionGradientX[cellIndex];
                velocityY[cellIndex] -= inverseDiagonalY * pressureCorrectionGradientY[cellIndex];
            }

            maximumPressureCorrection = Math.Max(maximumPressureCorrection, sweepMaximumPressureCorrection);
            ApplyPressureCorrectionToFaceMassFluxes(
                appliedPressureCorrection,
                momentumDiagonalX,
                momentumDiagonalY,
                density,
                freestreamBoundary,
                faceMassFlux);
            CopyFaceMassFlux(faceMassFlux, fields);
            FiniteVolumeOperators.ComputeCellMassResiduals(mesh, fields, boundaryZoneMassFluxes);
            var sweepMaximumMassResidual = 0.0;
            for (var cellIndex = 0; cellIndex < mesh.CellCount; cellIndex++)
            {
                sweepMaximumMassResidual = Math.Max(sweepMaximumMassResidual, Math.Abs(fields.MassResidual[cellIndex]));
            }

            if (sweepMaximumPressureCorrection <= controls.PressureCorrectionTolerance
                && sweepMaximumMassResidual <= continuityResidualTolerance)
            {
                break;
            }
        }

        var minimumDensity = double.PositiveInfinity;
        var maximumDensity = double.NegativeInfinity;
        var maximumMassResidual = 0.0;
        var squaredMassResidual = 0.0;
        var minimumGaugePressure = double.PositiveInfinity;
        var maximumGaugePressure = double.NegativeInfinity;
        var pressureFloorActiveCellCount = 0;
        for (var cellIndex = 0; cellIndex < mesh.CellCount; cellIndex++)
        {
            fields.SetPrimitiveState(
                cellIndex,
                density,
                velocityX[cellIndex],
                velocityY[cellIndex],
                pressure[cellIndex] + referencePressure);
            minimumDensity = Math.Min(minimumDensity, density);
            maximumDensity = Math.Max(maximumDensity, density);
            minimumGaugePressure = Math.Min(minimumGaugePressure, pressure[cellIndex]);
            maximumGaugePressure = Math.Max(maximumGaugePressure, pressure[cellIndex]);
            if (pressure[cellIndex] <= pressureFloor + 1.0e-9)
            {
                pressureFloorActiveCellCount++;
            }

            maximumMassResidual = Math.Max(maximumMassResidual, Math.Abs(fields.MassResidual[cellIndex]));
            squaredMassResidual += fields.MassResidual[cellIndex] * fields.MassResidual[cellIndex];
            fields.MomentumXResidual[cellIndex] = xSolve.CellResiduals[cellIndex];
            fields.MomentumYResidual[cellIndex] = ySolve.CellResiduals[cellIndex];
            fields.EnergyResidual[cellIndex] = Math.Abs(lastPressureCorrection[cellIndex]);
        }

        if (!double.IsFinite(minimumAppliedPressureCorrection))
        {
            minimumAppliedPressureCorrection = 0.0;
        }

        if (!double.IsFinite(maximumAppliedPressureCorrection))
        {
            maximumAppliedPressureCorrection = 0.0;
        }

        stopwatch.Stop();
        return new SegregatedFlowIterationMetrics(
            maximumMassResidual,
            Math.Sqrt(squaredMassResidual / Math.Max(mesh.CellCount, 1)),
            Math.Abs(boundaryZoneMassFluxes.Sum()),
            xSolve.MaximumResidual,
            ySolve.MaximumResidual,
            maximumPressureCorrection,
            minimumDensity,
            maximumDensity,
            LinearSolveEvidence.From(xSolve.LinearSolve),
            LinearSolveEvidence.From(ySolve.LinearSolve),
            pressureCorrectionEvidence,
            pressureCorrectionSweepCount,
            stopwatch.Elapsed.TotalMilliseconds,
            transportScheme,
            minimumGaugePressure,
            maximumGaugePressure,
            pressureFloorHitCount,
            pressureFloorActiveCellCount,
            minimumAppliedPressureCorrection,
            maximumAppliedPressureCorrection);
    }

    private void ApplyPressureCorrectionToFaceMassFluxes(
        ReadOnlySpan<double> pressureCorrection,
        ReadOnlySpan<double> momentumDiagonalX,
        ReadOnlySpan<double> momentumDiagonalY,
        double density,
        FreestreamBoundaryCondition freestreamBoundary,
        Span<double> faceMassFlux)
    {
        for (var faceIndex = 0; faceIndex < mesh.FaceCount; faceIndex++)
        {
            var leftCellIndex = mesh.FaceLeftCellIndices[faceIndex];
            var rightCellIndex = mesh.FaceRightCellIndices[faceIndex];
            var correctionCoefficient = ComputePressureCorrectionFaceCoefficient(
                faceIndex,
                leftCellIndex,
                rightCellIndex,
                momentumDiagonalX,
                momentumDiagonalY,
                density);

            if (rightCellIndex >= 0)
            {
                faceMassFlux[faceIndex] += correctionCoefficient
                    * (pressureCorrection[leftCellIndex] - pressureCorrection[rightCellIndex]);
                continue;
            }

            var zone = mesh.BoundaryZones[mesh.FaceBoundaryZoneIndices[faceIndex]];
            if (zone.BoundaryType == SolverBoundaryType.Farfield)
            {
                faceMassFlux[faceIndex] += correctionCoefficient * pressureCorrection[leftCellIndex];
            }
        }
    }

    private void ComputePressureGradient(
        ReadOnlySpan<double> pressure,
        Span<double> gradientX,
        Span<double> gradientY,
        FreestreamBoundaryCondition freestreamBoundary)
    {
        var pressureValues = pressure.ToArray();
        LeastSquaresGradientCalculator.ComputeScalarGradient(
            topology,
            pressureValues,
            (cellIndex, boundaryFace) => boundaryFace.BoundaryType switch
            {
                SolverBoundaryType.Farfield => 0.0,
                // Solid walls do not impose a zero static-pressure gradient. Using the cell value
                // here artificially damps the wall-normal pressure build-up near stagnation regions,
                // which suppresses lift on body-fitted airfoil meshes.
                SolverBoundaryType.Wall => double.NaN,
                SolverBoundaryType.Symmetry => pressureValues[cellIndex],
                _ => pressureValues[cellIndex],
            },
            gradientX,
            gradientY);
    }

    private void ComputePressureCorrectionGradient(
        ReadOnlySpan<double> correction,
        Span<double> gradientX,
        Span<double> gradientY,
        FreestreamBoundaryCondition freestreamBoundary)
    {
        var correctionValues = correction.ToArray();
        LeastSquaresGradientCalculator.ComputeScalarGradient(
            topology,
            correctionValues,
            (cellIndex, boundaryFace) => boundaryFace.BoundaryType switch
            {
                SolverBoundaryType.Farfield => 0.0,
                SolverBoundaryType.Wall => correctionValues[cellIndex],
                SolverBoundaryType.Symmetry => correctionValues[cellIndex],
                _ => correctionValues[cellIndex],
            },
            gradientX,
            gradientY);
    }

    private void ComputeVelocityGradients(
        ReadOnlySpan<double> velocityX,
        ReadOnlySpan<double> velocityY,
        FreestreamBoundaryCondition freestreamBoundary,
        Span<double> dudx,
        Span<double> dudy,
        Span<double> dvdx,
        Span<double> dvdy)
    {
        var velocityXValues = velocityX.ToArray();
        var velocityYValues = velocityY.ToArray();
        LeastSquaresGradientCalculator.ComputeScalarGradient(
            topology,
            velocityXValues,
            (cellIndex, boundaryFace) => ResolveBoundaryVelocity(
                boundaryFace.BoundaryType,
                boundaryFace.FaceIndex,
                freestreamBoundary,
                velocityXValues[cellIndex],
                velocityYValues[cellIndex]).VelocityX,
            dudx,
            dudy);
        LeastSquaresGradientCalculator.ComputeScalarGradient(
            topology,
            velocityYValues,
            (cellIndex, boundaryFace) => ResolveBoundaryVelocity(
                boundaryFace.BoundaryType,
                boundaryFace.FaceIndex,
                freestreamBoundary,
                velocityXValues[cellIndex],
                velocityYValues[cellIndex]).VelocityY,
            dvdx,
            dvdy);
    }

    private void InitializeMomentumDiagonal(
        Span<double> diagonal,
        double density,
        double molecularViscosity,
        double freestreamSpeed,
        double pseudoTimeScale)
    {
        for (var cellIndex = 0; cellIndex < mesh.CellCount; cellIndex++)
        {
            var characteristicLength = Math.Max(topology.CharacteristicLengths[cellIndex], 1.0e-6);
            diagonal[cellIndex] = density * mesh.CellArea[cellIndex] * pseudoTimeScale * ((freestreamSpeed / characteristicLength) + 1.0)
                + (molecularViscosity * mesh.CellArea[cellIndex] / (characteristicLength * characteristicLength));
        }
    }

    private void UpdateFaceMassFluxes(
        ReadOnlySpan<double> velocityX,
        ReadOnlySpan<double> velocityY,
        ReadOnlySpan<double> pressure,
        ReadOnlySpan<double> pressureGradientX,
        ReadOnlySpan<double> pressureGradientY,
        ReadOnlySpan<double> momentumDiagonalX,
        ReadOnlySpan<double> momentumDiagonalY,
        ReadOnlySpan<double> velocityGradientXX,
        ReadOnlySpan<double> velocityGradientXY,
        ReadOnlySpan<double> velocityGradientYX,
        ReadOnlySpan<double> velocityGradientYY,
        FreestreamBoundaryCondition freestreamBoundary,
        double density,
        Span<double> faceMassFlux)
    {
        for (var faceIndex = 0; faceIndex < mesh.FaceCount; faceIndex++)
        {
            var leftCellIndex = mesh.FaceLeftCellIndices[faceIndex];
            var rightCellIndex = mesh.FaceRightCellIndices[faceIndex];

            if (rightCellIndex < 0)
            {
                var zone = mesh.BoundaryZones[mesh.FaceBoundaryZoneIndices[faceIndex]];
                faceMassFlux[faceIndex] = zone.BoundaryType switch
                {
                    SolverBoundaryType.Farfield => density
                        * ((ResolveBoundaryVelocity(
                                zone.BoundaryType,
                                faceIndex,
                                freestreamBoundary,
                                velocityX[leftCellIndex],
                                velocityY[leftCellIndex]).VelocityX * mesh.FaceNormalX[faceIndex])
                            + (ResolveBoundaryVelocity(
                                zone.BoundaryType,
                                faceIndex,
                                freestreamBoundary,
                                velocityX[leftCellIndex],
                                velocityY[leftCellIndex]).VelocityY * mesh.FaceNormalY[faceIndex]))
                        * mesh.FaceLength[faceIndex],
                    SolverBoundaryType.Symmetry => 0.0,
                    _ => 0.0,
                };
                continue;
            }

            var interpolatedVelocityX = 0.5 * (velocityX[leftCellIndex] + velocityX[rightCellIndex]);
            var interpolatedVelocityY = 0.5 * (velocityY[leftCellIndex] + velocityY[rightCellIndex]);
            var deltaX = mesh.CellCenterX[rightCellIndex] - mesh.CellCenterX[leftCellIndex];
            var deltaY = mesh.CellCenterY[rightCellIndex] - mesh.CellCenterY[leftCellIndex];
            var distance = Math.Max(
                Math.Abs((deltaX * mesh.FaceNormalX[faceIndex]) + (deltaY * mesh.FaceNormalY[faceIndex])),
                1.0e-9);
            var normalVelocity =
                (interpolatedVelocityX * mesh.FaceNormalX[faceIndex])
                + (interpolatedVelocityY * mesh.FaceNormalY[faceIndex]);
            var dLeft = mesh.CellArea[leftCellIndex]
                * (((mesh.FaceNormalX[faceIndex] * mesh.FaceNormalX[faceIndex]) / Math.Max(momentumDiagonalX[leftCellIndex], 1.0e-9))
                    + ((mesh.FaceNormalY[faceIndex] * mesh.FaceNormalY[faceIndex]) / Math.Max(momentumDiagonalY[leftCellIndex], 1.0e-9)));
            var dRight = mesh.CellArea[rightCellIndex]
                * (((mesh.FaceNormalX[faceIndex] * mesh.FaceNormalX[faceIndex]) / Math.Max(momentumDiagonalX[rightCellIndex], 1.0e-9))
                    + ((mesh.FaceNormalY[faceIndex] * mesh.FaceNormalY[faceIndex]) / Math.Max(momentumDiagonalY[rightCellIndex], 1.0e-9)));
            var averagePressureGradient = 0.5
                * (((pressureGradientX[leftCellIndex] + pressureGradientX[rightCellIndex]) * mesh.FaceNormalX[faceIndex])
                    + ((pressureGradientY[leftCellIndex] + pressureGradientY[rightCellIndex]) * mesh.FaceNormalY[faceIndex]));
            var pressureSlope = (pressure[rightCellIndex] - pressure[leftCellIndex]) / distance;
            var rhieChowCorrection = 0.5 * (dLeft + dRight) * (averagePressureGradient - pressureSlope);
            faceMassFlux[faceIndex] = density
                * (normalVelocity + rhieChowCorrection)
                * mesh.FaceLength[faceIndex];
        }
    }

    private MomentumSolveResult SolveMomentumComponent(
        SimulationCase simulationCase,
        ReadOnlySpan<double> velocityX,
        ReadOnlySpan<double> velocityY,
        ReadOnlySpan<double> faceMassFlux,
        ReadOnlySpan<double> eddyViscosity,
        FreestreamBoundaryCondition freestreamBoundary,
        double density,
        double molecularViscosity,
        RansNumericalControls controls,
        double relaxation,
        bool xComponent,
        double[] diagonalBuffer,
        ReadOnlySpan<double> pressureGradientComponent,
        ReadOnlySpan<double> gradientX,
        ReadOnlySpan<double> gradientY,
        TransportDiscretizationKind transportScheme)
    {
        var builder = new SparseMatrixBuilder(mesh.CellCount, mesh.CellCount);
        var rightHandSide = new double[mesh.CellCount];
        var initialGuess = xComponent ? velocityX.ToArray() : velocityY.ToArray();
        var componentValues = initialGuess;
        var freestreamSpeed = freestreamBoundary.SpeedMetersPerSecond;

        for (var cellIndex = 0; cellIndex < mesh.CellCount; cellIndex++)
        {
            var diagonal = 0.0;
            var source = 0.0;
            var currentValue = componentValues[cellIndex];
            var cellValueX = velocityX[cellIndex];
            var cellValueY = velocityY[cellIndex];
            var characteristicLength = Math.Max(topology.CharacteristicLengths[cellIndex], 1.0e-6);
            var pseudoTimeDiagonal = density
                * mesh.CellArea[cellIndex]
                * controls.FlowPseudoTimeScale
                * ((freestreamSpeed / characteristicLength) + 1.0);
            diagonal += pseudoTimeDiagonal;
            source += pseudoTimeDiagonal * currentValue;
            source -= mesh.CellArea[cellIndex] * pressureGradientComponent[cellIndex];

            foreach (var neighbor in topology.Neighbors[cellIndex])
            {
                var faceIndex = neighbor.FaceIndex;
                var orientation = mesh.FaceLeftCellIndices[faceIndex] == cellIndex ? 1.0 : -1.0;
                var flux = orientation * faceMassFlux[faceIndex];
                var neighborEddyViscosity = eddyViscosity.Length == 0 ? 0.0 : eddyViscosity[neighbor.CellIndex];
                var cellEddyViscosity = eddyViscosity.Length == 0 ? 0.0 : eddyViscosity[cellIndex];
                var effectiveViscosity = molecularViscosity + (0.5 * (cellEddyViscosity + neighborEddyViscosity));
                var diffusion = effectiveViscosity * mesh.FaceLength[faceIndex] / neighbor.NormalDistance;
                diagonal += diffusion + Math.Max(flux, 0.0);
                builder.Add(cellIndex, neighbor.CellIndex, -(diffusion + Math.Max(-flux, 0.0)));
                source -= ComputeInteriorNonOrthogonalDiffusionSource(
                    faceIndex,
                    orientation,
                    neighbor.DeltaX,
                    neighbor.DeltaY,
                    effectiveViscosity,
                    gradientX[cellIndex],
                    gradientY[cellIndex],
                    gradientX[neighbor.CellIndex],
                    gradientY[neighbor.CellIndex]);

                if (transportScheme == TransportDiscretizationKind.BoundedSecondOrderUpwind)
                {
                    var upwindValue = ResolveUpwindValue(faceIndex, componentValues, faceMassFlux[faceIndex]);
                    var highOrderFaceValue = InterpolateInteriorFaceValue(
                        faceIndex,
                        componentValues,
                        gradientX,
                        gradientY,
                        faceMassFlux[faceIndex],
                        transportScheme);
                    source += flux * (upwindValue - highOrderFaceValue);
                }
            }

            foreach (var boundaryFace in topology.BoundaryFaces[cellIndex])
            {
                var faceIndex = boundaryFace.FaceIndex;
                var zone = mesh.BoundaryZones[boundaryFace.ZoneIndex];
                var isFarfieldInflow = zone.BoundaryType == SolverBoundaryType.Farfield
                    && IsFarfieldInflow(faceIndex, freestreamBoundary);
                var boundaryVelocity = ResolveBoundaryVelocity(zone.BoundaryType, faceIndex, freestreamBoundary, cellValueX, cellValueY);
                var boundaryComponent = xComponent ? boundaryVelocity.VelocityX : boundaryVelocity.VelocityY;
                var flux = zone.BoundaryType == SolverBoundaryType.Farfield
                    ? density
                        * ((boundaryVelocity.VelocityX * mesh.FaceNormalX[faceIndex])
                            + (boundaryVelocity.VelocityY * mesh.FaceNormalY[faceIndex]))
                        * mesh.FaceLength[faceIndex]
                    : 0.0;
                var effectiveViscosity = zone.BoundaryType == SolverBoundaryType.Wall
                    ? molecularViscosity
                    : molecularViscosity + (eddyViscosity.Length == 0 ? 0.0 : eddyViscosity[cellIndex]);
                var diffusion = effectiveViscosity * mesh.FaceLength[faceIndex] / boundaryFace.NormalDistance;
                var boundaryNonOrthogonalCorrection = ComputeBoundaryNonOrthogonalDiffusionSource(
                    faceIndex,
                    cellIndex,
                    effectiveViscosity,
                    gradientX[cellIndex],
                    gradientY[cellIndex]);
                switch (zone.BoundaryType)
                {
                    case SolverBoundaryType.Farfield when isFarfieldInflow:
                        diagonal += diffusion + Math.Max(flux, 0.0);
                        source += (diffusion + Math.Max(-flux, 0.0)) * boundaryComponent;
                        source -= boundaryNonOrthogonalCorrection;
                        break;
                    case SolverBoundaryType.Farfield:
                        diagonal += Math.Max(flux, 0.0);
                        source += Math.Max(-flux, 0.0) * boundaryComponent;
                        break;
                    case SolverBoundaryType.Wall:
                        diagonal += diffusion;
                        source += diffusion * boundaryComponent;
                        source -= boundaryNonOrthogonalCorrection;
                        break;
                    case SolverBoundaryType.Symmetry:
                        break;
                    default:
                        diagonal += diffusion + Math.Max(flux, 0.0);
                        source += (diffusion + Math.Max(-flux, 0.0)) * boundaryComponent;
                        source -= boundaryNonOrthogonalCorrection;
                        break;
                }
            }

            var relaxedDiagonal = diagonal / relaxation;
            source += (relaxedDiagonal - diagonal) * currentValue;
            builder.AddDiagonal(cellIndex, Math.Max(relaxedDiagonal, 1.0e-9));
            rightHandSide[cellIndex] = source;
            diagonalBuffer[cellIndex] = Math.Max(diagonal, 1.0e-9);
        }

        var matrix = builder.Build();
        var solution = (double[])initialGuess.Clone();
        var linearSolve = SolveLinearSystem(
            matrix,
            rightHandSide,
            solution,
            controls.LinearSolverTolerance,
            controls.LinearSolverMaximumIterations);

        var cellResiduals = ComputeEquationResiduals(matrix, solution, rightHandSide);
        return new MomentumSolveResult(solution, cellResiduals, cellResiduals.Max(), linearSolve);
    }

    private PressureCorrectionSolveResult SolvePressureCorrection(
        double density,
        ReadOnlySpan<double> momentumDiagonalX,
        ReadOnlySpan<double> momentumDiagonalY,
        RansNumericalControls controls,
        FreestreamBoundaryCondition freestreamBoundary,
        FlowFieldState fields)
    {
        var builder = new SparseMatrixBuilder(mesh.CellCount, mesh.CellCount);
        var rightHandSide = new double[mesh.CellCount];
        var hasFarfieldPressureReference = false;

        for (var cellIndex = 0; cellIndex < mesh.CellCount; cellIndex++)
        {
            rightHandSide[cellIndex] = -fields.MassResidual[cellIndex];
            var diagonal = 0.0;

            foreach (var neighbor in topology.Neighbors[cellIndex])
            {
                var faceIndex = neighbor.FaceIndex;
                var coefficient = ComputePressureCorrectionFaceCoefficient(
                    faceIndex,
                    cellIndex,
                    neighbor.CellIndex,
                    momentumDiagonalX,
                    momentumDiagonalY,
                    density);
                diagonal += coefficient;
                builder.Add(cellIndex, neighbor.CellIndex, -coefficient);
            }

            foreach (var boundaryFace in topology.BoundaryFaces[cellIndex])
            {
                if (boundaryFace.BoundaryType != SolverBoundaryType.Farfield)
                {
                    continue;
                }

                var faceIndex = boundaryFace.FaceIndex;
                hasFarfieldPressureReference = true;
                var coefficient = ComputePressureCorrectionFaceCoefficient(
                    faceIndex,
                    cellIndex,
                    rightCellIndex: -1,
                    momentumDiagonalX,
                    momentumDiagonalY,
                    density);
                diagonal += coefficient;
            }

            builder.AddDiagonal(cellIndex, Math.Max(diagonal, 1.0e-12));
        }

        if (!hasFarfieldPressureReference)
        {
            builder.AddDiagonal(0, 1.0e8);
            rightHandSide[0] = 0.0;
        }

        var matrix = builder.Build();
        var correction = new double[mesh.CellCount];
        // Pressure-correction matrices on these low-Mach airfoil meshes can be very weakly scaled. A "small" continuity
        // residual does not imply a small pressure update, so the pressure solve must honor the configured linear tolerance
        // instead of short-circuiting on a looser absolute threshold.
        var pressureCorrectionLinearTolerance = controls.LinearSolverTolerance;
        var linearSolve = SolveLinearSystem(
            matrix,
            rightHandSide,
            correction,
            pressureCorrectionLinearTolerance,
            controls.LinearSolverMaximumIterations);
        if (!hasFarfieldPressureReference)
        {
            NormalizePressureCorrectionReference(correction);
        }

        return new PressureCorrectionSolveResult(correction, linearSolve);
    }

    private double ComputePressureCorrectionFaceCoefficient(
        int faceIndex,
        int leftCellIndex,
        int rightCellIndex,
        ReadOnlySpan<double> momentumDiagonalX,
        ReadOnlySpan<double> momentumDiagonalY,
        double density)
    {
        var leftMobility = ComputePressureCorrectionCellMobility(faceIndex, leftCellIndex, momentumDiagonalX, momentumDiagonalY);
        var normalDistance = rightCellIndex >= 0
            ? ComputeInteriorFaceNormalDistance(faceIndex, leftCellIndex, rightCellIndex)
            : ComputeBoundaryFaceNormalDistance(faceIndex, leftCellIndex);

        if (rightCellIndex < 0)
        {
            return density * mesh.FaceLength[faceIndex] * leftMobility / normalDistance;
        }

        var rightMobility = ComputePressureCorrectionCellMobility(faceIndex, rightCellIndex, momentumDiagonalX, momentumDiagonalY);
        return density
            * mesh.FaceLength[faceIndex]
            * 0.5
            * (leftMobility + rightMobility)
            / normalDistance;
    }

    private double ComputePressureCorrectionCellMobility(
        int faceIndex,
        int cellIndex,
        ReadOnlySpan<double> momentumDiagonalX,
        ReadOnlySpan<double> momentumDiagonalY)
    {
        return mesh.CellArea[cellIndex]
            * (((mesh.FaceNormalX[faceIndex] * mesh.FaceNormalX[faceIndex]) / Math.Max(momentumDiagonalX[cellIndex], 1.0e-9))
                + ((mesh.FaceNormalY[faceIndex] * mesh.FaceNormalY[faceIndex]) / Math.Max(momentumDiagonalY[cellIndex], 1.0e-9)));
    }

    private double ComputeInteriorFaceNormalDistance(int faceIndex, int leftCellIndex, int rightCellIndex)
    {
        var deltaX = mesh.CellCenterX[rightCellIndex] - mesh.CellCenterX[leftCellIndex];
        var deltaY = mesh.CellCenterY[rightCellIndex] - mesh.CellCenterY[leftCellIndex];
        return Math.Max(
            Math.Abs((deltaX * mesh.FaceNormalX[faceIndex]) + (deltaY * mesh.FaceNormalY[faceIndex])),
            1.0e-9);
    }

    private double ComputeBoundaryFaceNormalDistance(int faceIndex, int cellIndex)
    {
        var deltaX = mesh.FaceCenterX[faceIndex] - mesh.CellCenterX[cellIndex];
        var deltaY = mesh.FaceCenterY[faceIndex] - mesh.CellCenterY[cellIndex];
        return Math.Max(
            Math.Abs((deltaX * mesh.FaceNormalX[faceIndex]) + (deltaY * mesh.FaceNormalY[faceIndex])),
            1.0e-9);
    }

    private static double[] ExtractPressure(FlowFieldState fields, double gamma, double referencePressure)
    {
        var pressure = new double[fields.CellCount];
        for (var cellIndex = 0; cellIndex < fields.CellCount; cellIndex++)
        {
            pressure[cellIndex] = SurfaceFieldSampling.ComputeStaticPressure(fields, cellIndex, gamma) - referencePressure;
        }

        return pressure;
    }

    private static double[] ExtractVelocity(FlowFieldState fields, bool xComponent)
    {
        var velocity = new double[fields.CellCount];
        for (var cellIndex = 0; cellIndex < fields.CellCount; cellIndex++)
        {
            velocity[cellIndex] = xComponent
                ? fields.GetVelocityX(cellIndex)
                : fields.GetVelocityY(cellIndex);
        }

        return velocity;
    }

    private static double ResolveEquationRelaxation(
        double legacyMasterRelaxation,
        double equationRelaxation,
        double minimum,
        double maximum)
    {
        if (equationRelaxation > 0.0 && double.IsFinite(equationRelaxation))
        {
            return Math.Clamp(equationRelaxation, minimum, maximum);
        }

        return Math.Clamp(legacyMasterRelaxation, minimum, maximum);
    }

    private (double VelocityX, double VelocityY) ResolveBoundaryVelocity(
        SolverBoundaryType boundaryType,
        int faceIndex,
        FreestreamBoundaryCondition freestreamBoundary,
        double cellVelocityX,
        double cellVelocityY)
    {
        return boundaryType switch
        {
            SolverBoundaryType.Farfield => ResolveFarfieldBoundaryVelocity(
                faceIndex,
                freestreamBoundary,
                cellVelocityX,
                cellVelocityY),
            SolverBoundaryType.Wall => (0.0, 0.0),
            SolverBoundaryType.Symmetry => (cellVelocityX, cellVelocityY),
            _ => (cellVelocityX, cellVelocityY),
        };
    }

    private bool IsFarfieldInflow(int faceIndex, FreestreamBoundaryCondition freestreamBoundary)
    {
        var normalVelocity = (freestreamBoundary.VelocityX * mesh.FaceNormalX[faceIndex])
            + (freestreamBoundary.VelocityY * mesh.FaceNormalY[faceIndex]);
        return normalVelocity < 0.0;
    }

    private (double VelocityX, double VelocityY) ResolveFarfieldBoundaryVelocity(
        int faceIndex,
        FreestreamBoundaryCondition freestreamBoundary,
        double cellVelocityX,
        double cellVelocityY)
    {
        if (!IsFarfieldInflow(faceIndex, freestreamBoundary))
        {
            return (cellVelocityX, cellVelocityY);
        }

        return (freestreamBoundary.VelocityX, freestreamBoundary.VelocityY);
    }

    private double InterpolateInteriorFaceValue(
        int faceIndex,
        ReadOnlySpan<double> cellValues,
        ReadOnlySpan<double> gradientX,
        ReadOnlySpan<double> gradientY,
        double convectingNormalVelocity,
        TransportDiscretizationKind transportScheme)
    {
        var leftCellIndex = mesh.FaceLeftCellIndices[faceIndex];
        var rightCellIndex = mesh.FaceRightCellIndices[faceIndex];
        if (rightCellIndex < 0)
        {
            return cellValues[leftCellIndex];
        }

        var upwindCellIndex = ResolveUpwindCellIndex(faceIndex, convectingNormalVelocity);
        if (transportScheme == TransportDiscretizationKind.FirstOrderUpwind)
        {
            return cellValues[upwindCellIndex];
        }

        var deltaX = mesh.FaceCenterX[faceIndex] - mesh.CellCenterX[upwindCellIndex];
        var deltaY = mesh.FaceCenterY[faceIndex] - mesh.CellCenterY[upwindCellIndex];
        var reconstructed = cellValues[upwindCellIndex]
            + (gradientX[upwindCellIndex] * deltaX)
            + (gradientY[upwindCellIndex] * deltaY);
        var minimum = Math.Min(cellValues[leftCellIndex], cellValues[rightCellIndex]);
        var maximum = Math.Max(cellValues[leftCellIndex], cellValues[rightCellIndex]);
        return Math.Clamp(reconstructed, minimum, maximum);
    }

    private double ResolveUpwindValue(int faceIndex, ReadOnlySpan<double> cellValues, double faceFlux)
    {
        return cellValues[ResolveUpwindCellIndex(faceIndex, faceFlux)];
    }

    private double ComputeInteriorNonOrthogonalDiffusionSource(
        int faceIndex,
        double orientation,
        double deltaX,
        double deltaY,
        double diffusivity,
        double gradientXCell,
        double gradientYCell,
        double gradientXNeighbor,
        double gradientYNeighbor)
    {
        var surfaceVectorX = orientation * mesh.FaceLength[faceIndex] * mesh.FaceNormalX[faceIndex];
        var surfaceVectorY = orientation * mesh.FaceLength[faceIndex] * mesh.FaceNormalY[faceIndex];
        var surfaceDotDelta = (surfaceVectorX * deltaX) + (surfaceVectorY * deltaY);
        if (Math.Abs(surfaceDotDelta) <= 1.0e-12)
        {
            return 0.0;
        }

        var surfaceMagnitudeSquared = mesh.FaceLength[faceIndex] * mesh.FaceLength[faceIndex];
        var orthogonalScale = surfaceMagnitudeSquared / surfaceDotDelta;
        var correctionVectorX = surfaceVectorX - (orthogonalScale * deltaX);
        var correctionVectorY = surfaceVectorY - (orthogonalScale * deltaY);
        var faceGradientX = 0.5 * (gradientXCell + gradientXNeighbor);
        var faceGradientY = 0.5 * (gradientYCell + gradientYNeighbor);
        return NonOrthogonalCorrectionBlend
            * diffusivity
            * ((faceGradientX * correctionVectorX) + (faceGradientY * correctionVectorY));
    }

    private double ComputeBoundaryNonOrthogonalDiffusionSource(
        int faceIndex,
        int cellIndex,
        double diffusivity,
        double gradientX,
        double gradientY)
    {
        var deltaX = mesh.FaceCenterX[faceIndex] - mesh.CellCenterX[cellIndex];
        var deltaY = mesh.FaceCenterY[faceIndex] - mesh.CellCenterY[cellIndex];
        var surfaceVectorX = mesh.FaceLength[faceIndex] * mesh.FaceNormalX[faceIndex];
        var surfaceVectorY = mesh.FaceLength[faceIndex] * mesh.FaceNormalY[faceIndex];
        var surfaceDotDelta = (surfaceVectorX * deltaX) + (surfaceVectorY * deltaY);
        if (Math.Abs(surfaceDotDelta) <= 1.0e-12)
        {
            return 0.0;
        }

        var surfaceMagnitudeSquared = mesh.FaceLength[faceIndex] * mesh.FaceLength[faceIndex];
        var orthogonalScale = surfaceMagnitudeSquared / surfaceDotDelta;
        var correctionVectorX = surfaceVectorX - (orthogonalScale * deltaX);
        var correctionVectorY = surfaceVectorY - (orthogonalScale * deltaY);
        return NonOrthogonalCorrectionBlend
            * diffusivity
            * ((gradientX * correctionVectorX) + (gradientY * correctionVectorY));
    }

    private int ResolveUpwindCellIndex(int faceIndex, double directedFlux)
    {
        var leftCellIndex = mesh.FaceLeftCellIndices[faceIndex];
        var rightCellIndex = mesh.FaceRightCellIndices[faceIndex];
        if (rightCellIndex < 0)
        {
            return leftCellIndex;
        }

        if (directedFlux > 1.0e-12)
        {
            return leftCellIndex;
        }

        if (directedFlux < -1.0e-12)
        {
            return rightCellIndex;
        }

        return leftCellIndex;
    }

    private static void CopyFaceMassFlux(ReadOnlySpan<double> faceMassFlux, FlowFieldState fields)
    {
        for (var faceIndex = 0; faceIndex < faceMassFlux.Length; faceIndex++)
        {
            fields.FaceMassFlux[faceIndex] = faceMassFlux[faceIndex];
        }
    }

    private static void NormalizePressureCorrectionReference(Span<double> correction)
    {
        if (correction.Length == 0)
        {
            return;
        }

        var reference = correction[0];
        if (!double.IsFinite(reference) || Math.Abs(reference) <= 1.0e-12)
        {
            correction[0] = 0.0;
            return;
        }

        for (var cellIndex = 0; cellIndex < correction.Length; cellIndex++)
        {
            correction[cellIndex] -= reference;
        }

        correction[0] = 0.0;
    }

    private static double[] ComputeEquationResiduals(
        CompressedRowMatrix matrix,
        ReadOnlySpan<double> solution,
        ReadOnlySpan<double> rightHandSide)
    {
        var product = new double[matrix.RowCount];
        matrix.Multiply(solution, product);
        for (var row = 0; row < product.Length; row++)
        {
            product[row] = Math.Abs(product[row] - rightHandSide[row]);
        }

        return product;
    }

    private LinearSolveResult SolveLinearSystem(
        CompressedRowMatrix matrix,
        ReadOnlySpan<double> rightHandSide,
        Span<double> solution,
        double tolerance,
        int maximumIterations)
    {
        var initialGuess = solution.ToArray();
        try
        {
            var preconditioner = new Ilu0Preconditioner(matrix);
            return linearSolver.Solve(
                matrix,
                rightHandSide,
                solution,
                tolerance,
                maximumIterations,
                preconditioner);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IndexOutOfRangeException)
        {
            initialGuess.CopyTo(solution);
            return linearSolver.Solve(
                matrix,
                rightHandSide,
                solution,
                tolerance,
                maximumIterations);
        }
    }

    private sealed record MomentumSolveResult(
        double[] Solution,
        double[] CellResiduals,
        double MaximumResidual,
        LinearSolveResult LinearSolve);

    private sealed record PressureCorrectionSolveResult(
        double[] Correction,
        LinearSolveResult LinearSolve);
}
