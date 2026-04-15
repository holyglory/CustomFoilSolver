using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Numerics.BoundaryConditions;
using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.LinearAlgebra;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Operators;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;

namespace CustomFoilSolver.Numerics.Turbulence;

internal sealed class KOmegaTransportSolver
{
    private const double StandardBeta = 0.075;
    private const double StandardGamma = 5.0 / 9.0;
    private const double StandardSigmaK = 2.0;
    private const double StandardSigmaOmega = 2.0;
    private const double SstSigmaK1 = 0.85;
    private const double SstSigmaK2 = 1.0;
    private const double SstSigmaOmega1 = 0.5;
    private const double SstSigmaOmega2 = 0.856;
    private const double SstBeta1 = 0.075;
    private const double SstBeta2 = 0.0828;
    private const double SstGamma1 = 0.5532;
    private const double SstGamma2 = 0.4403;
    private const double SstA1 = 0.31;

    private readonly ControlVolumeMesh mesh;
    private readonly FiniteVolumeTopology topology;
    private readonly BiCgStabSolver linearSolver = new();

    public KOmegaTransportSolver(ControlVolumeMesh mesh)
    {
        this.mesh = mesh ?? throw new ArgumentNullException(nameof(mesh));
        topology = FiniteVolumeTopology.Build(mesh);
    }

    public TurbulenceStepMetrics Advance(
        SimulationCase simulationCase,
        FlowFieldState flowFields,
        TurbulenceFieldState turbulence,
        WallDistanceField wallDistance,
        FreestreamBoundaryCondition freestreamBoundary,
        bool useSst,
        TurbulenceInitializationPolicy initialization,
        double relaxationFactor,
        RansNumericalControls? numericalControls,
        TransportDiscretizationKind transportScheme)
    {
        ArgumentNullException.ThrowIfNull(simulationCase);
        ArgumentNullException.ThrowIfNull(flowFields);
        ArgumentNullException.ThrowIfNull(turbulence);
        ArgumentNullException.ThrowIfNull(wallDistance);
        ArgumentNullException.ThrowIfNull(freestreamBoundary);
        ArgumentNullException.ThrowIfNull(initialization);

        var controls = numericalControls ?? RansNumericalControls.Default;
        var density = freestreamBoundary.Density;
        var molecularViscosity = simulationCase.Medium.DynamicViscosityPascalSeconds;
        var freestreamK = StandardKOmegaModel.ComputeFreestreamK(
            freestreamBoundary.SpeedMetersPerSecond,
            initialization.TurbulenceIntensity);
        var freestreamOmega = StandardKOmegaModel.ComputeFreestreamOmega(
            freestreamK,
            initialization.LengthScaleMeters);
        var velocityX = ExtractVelocity(flowFields, xComponent: true);
        var velocityY = ExtractVelocity(flowFields, xComponent: false);
        var dudx = new double[mesh.CellCount];
        var dudy = new double[mesh.CellCount];
        var dvdx = new double[mesh.CellCount];
        var dvdy = new double[mesh.CellCount];
        ComputeVelocityGradients(
            velocityX,
            velocityY,
            freestreamBoundary,
            dudx,
            dudy,
            dvdx,
            dvdy);

        var kGradientX = new double[mesh.CellCount];
        var kGradientY = new double[mesh.CellCount];
        var omegaGradientX = new double[mesh.CellCount];
        var omegaGradientY = new double[mesh.CellCount];
        LeastSquaresGradientCalculator.ComputeScalarGradient(
            topology,
            turbulence.TurbulentKineticEnergy,
            (_, boundaryFace) => boundaryFace.BoundaryType switch
            {
                SolverBoundaryType.Wall => 0.0,
                SolverBoundaryType.Farfield => freestreamK,
                _ => freestreamK,
            },
            kGradientX,
            kGradientY);
        LeastSquaresGradientCalculator.ComputeScalarGradient(
            topology,
            turbulence.SpecificDissipationRate,
            (cellIndex, boundaryFace) => boundaryFace.BoundaryType switch
            {
                SolverBoundaryType.Wall => StandardKOmegaModel.ComputeWallLimitedOmega(
                    simulationCase,
                    wallDistance.DistanceToWall[cellIndex],
                    density),
                SolverBoundaryType.Farfield => freestreamOmega,
                _ => turbulence.SpecificDissipationRate[cellIndex],
            },
            omegaGradientX,
            omegaGradientY);

        var production = new double[mesh.CellCount];
        var sigmaK = new double[mesh.CellCount];
        var sigmaOmega = new double[mesh.CellCount];
        var beta = new double[mesh.CellCount];
        var gamma = new double[mesh.CellCount];
        var sstLimiterBlend = new double[mesh.CellCount];
        var crossDiffusion = new double[mesh.CellCount];

        for (var cellIndex = 0; cellIndex < mesh.CellCount; cellIndex++)
        {
            var k = Math.Max(turbulence.TurbulentKineticEnergy[cellIndex], StandardKOmegaModel.KFloor);
            var omega = Math.Max(turbulence.SpecificDissipationRate[cellIndex], StandardKOmegaModel.OmegaFloor);
            var sxx = dudx[cellIndex];
            var syy = dvdy[cellIndex];
            var sxy = 0.5 * (dudy[cellIndex] + dvdx[cellIndex]);
            var strainMagnitude = Math.Sqrt(2.0 * ((sxx * sxx) + (syy * syy) + (2.0 * sxy * sxy)));
            var muT = Math.Max(turbulence.EddyViscosity[cellIndex], 0.0);
            production[cellIndex] = Math.Min(
                muT * strainMagnitude * strainMagnitude,
                20.0 * StandardKOmegaModel.BetaStar * density * k * omega);

            if (!useSst)
            {
                sigmaK[cellIndex] = StandardSigmaK;
                sigmaOmega[cellIndex] = StandardSigmaOmega;
                beta[cellIndex] = StandardBeta;
                gamma[cellIndex] = StandardGamma;
                sstLimiterBlend[cellIndex] = 1.0;
                continue;
            }

            var y = Math.Max(wallDistance.DistanceToWall[cellIndex], 1.0e-6);
            var nu = molecularViscosity / density;
            var gradientDot = (kGradientX[cellIndex] * omegaGradientX[cellIndex]) + (kGradientY[cellIndex] * omegaGradientY[cellIndex]);
            var cdKw = Math.Max(2.0 * density * SstSigmaOmega2 * gradientDot / Math.Max(omega, StandardKOmegaModel.OmegaFloor), 1.0e-20);
            var arg1a = Math.Sqrt(k) / (StandardKOmegaModel.BetaStar * omega * y);
            var arg1b = 500.0 * nu / (y * y * omega);
            var arg1c = 4.0 * density * SstSigmaOmega2 * k / (cdKw * y * y);
            var f1 = Math.Tanh(Math.Pow(Math.Min(Math.Max(arg1a, arg1b), arg1c), 4.0));
            var arg2 = Math.Max((2.0 * Math.Sqrt(k)) / (StandardKOmegaModel.BetaStar * omega * y), arg1b);
            var f2 = Math.Tanh(arg2 * arg2);
            sigmaK[cellIndex] = (f1 * SstSigmaK1) + ((1.0 - f1) * SstSigmaK2);
            sigmaOmega[cellIndex] = (f1 * SstSigmaOmega1) + ((1.0 - f1) * SstSigmaOmega2);
            beta[cellIndex] = (f1 * SstBeta1) + ((1.0 - f1) * SstBeta2);
            gamma[cellIndex] = (f1 * SstGamma1) + ((1.0 - f1) * SstGamma2);
            sstLimiterBlend[cellIndex] = f2;
            crossDiffusion[cellIndex] = Math.Max(
                2.0 * (1.0 - f1) * density * SstSigmaOmega2 * gradientDot / Math.Max(omega, StandardKOmegaModel.OmegaFloor),
                0.0);
        }

        var scalarRelaxation = ResolveEquationRelaxation(relaxationFactor, controls.TurbulenceRelaxation, 0.05, 0.90);
        var solvedK = SolveScalarTransport(
            fieldValues: turbulence.TurbulentKineticEnergy,
            gradientX: kGradientX,
            gradientY: kGradientY,
            boundaryValueSelector: (cellIndex, boundaryFace) => boundaryFace.BoundaryType switch
            {
                SolverBoundaryType.Wall => 0.0,
                SolverBoundaryType.Farfield => freestreamK,
                _ => turbulence.TurbulentKineticEnergy[cellIndex],
            },
            effectiveDiffusivitySelector: (cellIndex, averageMuT) => molecularViscosity + (sigmaK[cellIndex] * averageMuT),
            sourceSelector: (cellIndex, phiOld) => production[cellIndex],
            sinkSelector: (cellIndex, phiOld) => density * StandardKOmegaModel.BetaStar * Math.Max(turbulence.SpecificDissipationRate[cellIndex], StandardKOmegaModel.OmegaFloor),
            flowFields.FaceMassFlux,
            turbulence.EddyViscosity,
            freestreamBoundary,
            density,
            scalarRelaxation,
            controls,
            transportScheme);

        var solvedOmega = SolveScalarTransport(
            fieldValues: turbulence.SpecificDissipationRate,
            gradientX: omegaGradientX,
            gradientY: omegaGradientY,
            boundaryValueSelector: (cellIndex, boundaryFace) => boundaryFace.BoundaryType switch
            {
                SolverBoundaryType.Wall => StandardKOmegaModel.ComputeWallLimitedOmega(
                    simulationCase,
                    wallDistance.DistanceToWall[cellIndex],
                    density),
                SolverBoundaryType.Farfield => freestreamOmega,
                _ => turbulence.SpecificDissipationRate[cellIndex],
            },
            effectiveDiffusivitySelector: (cellIndex, averageMuT) => molecularViscosity + (sigmaOmega[cellIndex] * averageMuT),
            sourceSelector: (cellIndex, phiOld) =>
            {
                var muT = Math.Max(turbulence.EddyViscosity[cellIndex], molecularViscosity);
                return (gamma[cellIndex] * production[cellIndex] / muT) + crossDiffusion[cellIndex];
            },
            sinkSelector: (cellIndex, phiOld) => density * beta[cellIndex] * Math.Max(phiOld, StandardKOmegaModel.OmegaFloor),
            flowFields.FaceMassFlux,
            turbulence.EddyViscosity,
            freestreamBoundary,
            density,
            scalarRelaxation,
            controls,
            transportScheme);

        var maximumKResidual = 0.0;
        var maximumOmegaResidual = 0.0;
        var maximumEddyViscosity = 0.0;
        for (var cellIndex = 0; cellIndex < mesh.CellCount; cellIndex++)
        {
            var previousK = Math.Max(turbulence.TurbulentKineticEnergy[cellIndex], StandardKOmegaModel.KFloor);
            var previousOmega = Math.Max(turbulence.SpecificDissipationRate[cellIndex], StandardKOmegaModel.OmegaFloor);
            var updatedK = Math.Max(solvedK.Solution[cellIndex], StandardKOmegaModel.KFloor);
            var updatedOmega = Math.Max(solvedOmega.Solution[cellIndex], StandardKOmegaModel.OmegaFloor);
            var updatedEddyViscosity = useSst
                ? ComputeSstEddyViscosity(
                    density,
                    molecularViscosity,
                    updatedK,
                    updatedOmega,
                    sstLimiterBlend[cellIndex],
                    dudx[cellIndex],
                    dudy[cellIndex],
                    dvdx[cellIndex],
                    dvdy[cellIndex])
                : Math.Clamp(
                    density * updatedK / Math.Max(updatedOmega, StandardKOmegaModel.OmegaFloor),
                    0.0,
                    molecularViscosity * StandardKOmegaModel.DynamicEddyViscosityCapRatio);

            turbulence.TurbulentKineticEnergy[cellIndex] = updatedK;
            turbulence.SpecificDissipationRate[cellIndex] = updatedOmega;
            turbulence.EddyViscosity[cellIndex] = updatedEddyViscosity;
            turbulence.TurbulentKineticEnergyResidual[cellIndex] = Math.Abs(updatedK - previousK);
            turbulence.SpecificDissipationRateResidual[cellIndex] = Math.Abs(updatedOmega - previousOmega);
            maximumKResidual = Math.Max(maximumKResidual, turbulence.TurbulentKineticEnergyResidual[cellIndex]);
            maximumOmegaResidual = Math.Max(maximumOmegaResidual, turbulence.SpecificDissipationRateResidual[cellIndex]);
            maximumEddyViscosity = Math.Max(maximumEddyViscosity, updatedEddyViscosity);
        }

        return new TurbulenceStepMetrics(
            maximumKResidual,
            maximumOmegaResidual,
            maximumEddyViscosity,
            LinearSolveEvidence.From(solvedK.LinearSolve),
            LinearSolveEvidence.From(solvedOmega.LinearSolve));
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
            (cellIndex, boundaryFace) => ResolveBoundaryVelocityX(boundaryFace.BoundaryType, freestreamBoundary, velocityXValues[cellIndex]),
            dudx,
            dudy);
        LeastSquaresGradientCalculator.ComputeScalarGradient(
            topology,
            velocityYValues,
            (cellIndex, boundaryFace) => ResolveBoundaryVelocityY(boundaryFace.BoundaryType, freestreamBoundary, velocityYValues[cellIndex]),
            dvdx,
            dvdy);
    }

    private ScalarSolveResult SolveScalarTransport(
        IReadOnlyList<double> fieldValues,
        IReadOnlyList<double> gradientX,
        IReadOnlyList<double> gradientY,
        Func<int, FiniteVolumeTopology.BoundaryFace, double> boundaryValueSelector,
        Func<int, double, double> effectiveDiffusivitySelector,
        Func<int, double, double> sourceSelector,
        Func<int, double, double> sinkSelector,
        IReadOnlyList<double> faceMassFlux,
        IReadOnlyList<double> eddyViscosity,
        FreestreamBoundaryCondition freestreamBoundary,
        double density,
        double relaxation,
        RansNumericalControls controls,
        TransportDiscretizationKind transportScheme)
    {
        var builder = new SparseMatrixBuilder(mesh.CellCount, mesh.CellCount);
        var rightHandSide = new double[mesh.CellCount];
        var initialGuess = fieldValues.ToArray();

        for (var cellIndex = 0; cellIndex < mesh.CellCount; cellIndex++)
        {
            var diagonal = density
                * mesh.CellArea[cellIndex]
                * controls.TurbulencePseudoTimeScale
                * (freestreamBoundary.SpeedMetersPerSecond / Math.Max(topology.CharacteristicLengths[cellIndex], 1.0e-6));
            var source = diagonal * fieldValues[cellIndex];
            foreach (var neighbor in topology.Neighbors[cellIndex])
            {
                var faceIndex = neighbor.FaceIndex;
                var orientation = mesh.FaceLeftCellIndices[faceIndex] == cellIndex ? 1.0 : -1.0;
                var flux = orientation * faceMassFlux[faceIndex];
                var averageMuT = 0.5 * (eddyViscosity[cellIndex] + eddyViscosity[neighbor.CellIndex]);
                var diffusion = effectiveDiffusivitySelector(cellIndex, averageMuT) * mesh.FaceLength[faceIndex] / neighbor.NormalDistance;
                diagonal += diffusion + Math.Max(flux, 0.0);
                builder.Add(cellIndex, neighbor.CellIndex, -(diffusion + Math.Max(-flux, 0.0)));

                if (transportScheme == TransportDiscretizationKind.BoundedSecondOrderUpwind)
                {
                    var upwindValue = ResolveUpwindValue(faceIndex, fieldValues, faceMassFlux[faceIndex]);
                    var highOrderFaceValue = InterpolateInteriorFaceValue(
                        faceIndex,
                        fieldValues,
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
                var flux = boundaryFace.BoundaryType == SolverBoundaryType.Farfield
                    ? density
                        * ((freestreamBoundary.VelocityX * mesh.FaceNormalX[faceIndex])
                            + (freestreamBoundary.VelocityY * mesh.FaceNormalY[faceIndex]))
                        * mesh.FaceLength[faceIndex]
                    : 0.0;
                var diffusion = effectiveDiffusivitySelector(cellIndex, eddyViscosity[cellIndex]) * mesh.FaceLength[faceIndex] / boundaryFace.NormalDistance;
                var boundaryValue = boundaryValueSelector(cellIndex, boundaryFace);
                diagonal += diffusion + Math.Max(flux, 0.0);
                source += (diffusion + Math.Max(-flux, 0.0)) * boundaryValue;
            }

            diagonal += sinkSelector(cellIndex, fieldValues[cellIndex]) * mesh.CellArea[cellIndex];
            source += sourceSelector(cellIndex, fieldValues[cellIndex]) * mesh.CellArea[cellIndex];
            var relaxedDiagonal = diagonal / relaxation;
            source += (relaxedDiagonal - diagonal) * fieldValues[cellIndex];
            builder.AddDiagonal(cellIndex, Math.Max(relaxedDiagonal, 1.0e-9));
            rightHandSide[cellIndex] = source;
        }

        var matrix = builder.Build();
        var solution = initialGuess.ToArray();
        var linearSolve = SolveLinearSystem(
            matrix,
            rightHandSide,
            solution,
            controls.LinearSolverTolerance,
            controls.LinearSolverMaximumIterations);
        return new ScalarSolveResult(solution, linearSolve);
    }

    private double InterpolateInteriorFaceValue(
        int faceIndex,
        IReadOnlyList<double> cellValues,
        IReadOnlyList<double> gradientX,
        IReadOnlyList<double> gradientY,
        double faceFlux,
        TransportDiscretizationKind transportScheme)
    {
        var leftCellIndex = mesh.FaceLeftCellIndices[faceIndex];
        var rightCellIndex = mesh.FaceRightCellIndices[faceIndex];
        if (rightCellIndex < 0)
        {
            return cellValues[leftCellIndex];
        }

        var upwindCellIndex = ResolveUpwindCellIndex(faceIndex, faceFlux);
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

    private double ResolveUpwindValue(int faceIndex, IReadOnlyList<double> cellValues, double faceFlux)
    {
        return cellValues[ResolveUpwindCellIndex(faceIndex, faceFlux)];
    }

    private int ResolveUpwindCellIndex(int faceIndex, double faceFlux)
    {
        var leftCellIndex = mesh.FaceLeftCellIndices[faceIndex];
        var rightCellIndex = mesh.FaceRightCellIndices[faceIndex];
        if (rightCellIndex < 0)
        {
            return leftCellIndex;
        }

        if (faceFlux > 1.0e-12)
        {
            return leftCellIndex;
        }

        if (faceFlux < -1.0e-12)
        {
            return rightCellIndex;
        }

        return leftCellIndex;
    }

    private static double[] ExtractVelocity(FlowFieldState flowFields, bool xComponent)
    {
        var velocity = new double[flowFields.CellCount];
        for (var cellIndex = 0; cellIndex < flowFields.CellCount; cellIndex++)
        {
            velocity[cellIndex] = xComponent
                ? flowFields.GetVelocityX(cellIndex)
                : flowFields.GetVelocityY(cellIndex);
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

    private static double ResolveBoundaryVelocityX(
        SolverBoundaryType boundaryType,
        FreestreamBoundaryCondition freestreamBoundary,
        double cellVelocity)
    {
        return boundaryType switch
        {
            SolverBoundaryType.Farfield => freestreamBoundary.VelocityX,
            SolverBoundaryType.Wall => 0.0,
            _ => cellVelocity,
        };
    }

    private static double ResolveBoundaryVelocityY(
        SolverBoundaryType boundaryType,
        FreestreamBoundaryCondition freestreamBoundary,
        double cellVelocity)
    {
        return boundaryType switch
        {
            SolverBoundaryType.Farfield => freestreamBoundary.VelocityY,
            SolverBoundaryType.Wall => 0.0,
            _ => cellVelocity,
        };
    }

    private static double ComputeSstEddyViscosity(
        double density,
        double molecularViscosity,
        double turbulentKineticEnergy,
        double specificDissipationRate,
        double limiterBlend,
        double dudx,
        double dudy,
        double dvdx,
        double dvdy)
    {
        var sxx = dudx;
        var syy = dvdy;
        var sxy = 0.5 * (dudy + dvdx);
        var strainMagnitude = Math.Sqrt(2.0 * ((sxx * sxx) + (syy * syy) + (2.0 * sxy * sxy)));
        var denominator = Math.Max(SstA1 * specificDissipationRate, strainMagnitude * limiterBlend + 1.0e-9);
        var eddyViscosity = density * SstA1 * turbulentKineticEnergy / denominator;
        return Math.Clamp(eddyViscosity, 0.0, molecularViscosity * 250.0);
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

    private sealed record ScalarSolveResult(
        double[] Solution,
        LinearSolveResult LinearSolve);
}
