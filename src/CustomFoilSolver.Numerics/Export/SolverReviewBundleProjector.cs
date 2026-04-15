using System.Globalization;
using CustomFoilSolver.Meshing.Cartesian;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Surface;
using CustomFoilSolver.Numerics.Operators;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Surface;

namespace CustomFoilSolver.Numerics.Export;

public sealed class SolverReviewBundleProjector
{
    private readonly FieldExportProjector fieldExportProjector = new();

    public SolverReviewBundle Project(
        TurbulentSolveState solveState,
        SingleRunResult? outputs = null,
        SolverReviewReferencePoint? referencePoint = null,
        string? caseId = null,
        string? displayName = null,
        DateTimeOffset? generatedAtUtc = null)
    {
        ArgumentNullException.ThrowIfNull(solveState);

        var snapshot = fieldExportProjector.Project(solveState);
        var topology = FiniteVolumeTopology.Build(solveState.Mesh);
        var dynamicPressure = Math.Max(SurfaceForceIntegrator.ComputeDynamicPressure(solveState), 1.0e-9);
        var staticPressureInfinity = solveState.FreestreamBoundary.StaticPressure;

        var density = solveState.Fields.Density.ToArray();
        var velocityX = new double[solveState.Mesh.CellCount];
        var velocityY = new double[solveState.Mesh.CellCount];
        var speed = new double[solveState.Mesh.CellCount];
        var staticPressure = new double[solveState.Mesh.CellCount];
        var pressureCoefficient = new double[solveState.Mesh.CellCount];
        var turbulentKineticEnergy = solveState.TurbulenceFields.TurbulentKineticEnergy.ToArray();
        var turbulenceIntensityPercent = new double[solveState.Mesh.CellCount];
        var specificDissipationRate = solveState.TurbulenceFields.SpecificDissipationRate.ToArray();
        var eddyViscosity = solveState.TurbulenceFields.EddyViscosity.ToArray();
        var wallDistance = solveState.WallDistance.DistanceToWall.ToArray();
        var massResidual = solveState.Fields.MassResidual.ToArray();
        var momentumXResidual = solveState.Fields.MomentumXResidual.ToArray();
        var momentumYResidual = solveState.Fields.MomentumYResidual.ToArray();
        var momentumResidualMagnitude = new double[solveState.Mesh.CellCount];
        var turbulentKineticEnergyResidual = solveState.TurbulenceFields.TurbulentKineticEnergyResidual.ToArray();
        var specificDissipationRateResidual = solveState.TurbulenceFields.SpecificDissipationRateResidual.ToArray();
        var cellAspectRatio = new double[solveState.Mesh.CellCount];
        var minimumCornerAngleDegrees = new double[solveState.Mesh.CellCount];

        for (var cellIndex = 0; cellIndex < solveState.Mesh.CellCount; cellIndex++)
        {
            var cell = snapshot.Cells[cellIndex];
            var vx = solveState.Fields.GetVelocityX(cellIndex);
            var vy = solveState.Fields.GetVelocityY(cellIndex);
            var magnitude = Math.Sqrt((vx * vx) + (vy * vy));
            var pressure = SurfaceFieldSampling.ComputeStaticPressure(
                solveState.Fields,
                cellIndex,
                solveState.FlowModel.HeatCapacityRatio);

            velocityX[cellIndex] = vx;
            velocityY[cellIndex] = vy;
            speed[cellIndex] = magnitude;
            staticPressure[cellIndex] = pressure;
            pressureCoefficient[cellIndex] = (pressure - staticPressureInfinity) / dynamicPressure;
            turbulenceIntensityPercent[cellIndex] = 100.0
                * Math.Sqrt((2.0 * Math.Max(turbulentKineticEnergy[cellIndex], 0.0)) / 3.0)
                / Math.Max(solveState.FreestreamBoundary.SpeedMetersPerSecond, 1.0e-9);
            momentumResidualMagnitude[cellIndex] = Math.Sqrt(
                (momentumXResidual[cellIndex] * momentumXResidual[cellIndex])
                + (momentumYResidual[cellIndex] * momentumYResidual[cellIndex]));
            cellAspectRatio[cellIndex] = ComputeBoundingBoxAspectRatio(cell.Vertices);
            minimumCornerAngleDegrees[cellIndex] = ComputeMinimumCornerAngleDegrees(cell.Vertices);
        }

        var pressureGradientMagnitude = ComputeGradientMagnitude(topology, staticPressure);
        var speedGradientMagnitude = ComputeGradientMagnitude(topology, speed);
        var turbulentKineticEnergyGradientMagnitude = ComputeGradientMagnitude(topology, turbulentKineticEnergy);
        var specificDissipationRateGradientMagnitude = ComputeGradientMagnitude(topology, specificDissipationRate);
        var eddyViscosityGradientMagnitude = ComputeGradientMagnitude(topology, eddyViscosity);
        var densityGradientMagnitude = ComputeGradientMagnitude(topology, density);

        var (velocityGradientXx, velocityGradientXy) = ComputeGradient(topology, velocityX);
        var (velocityGradientYx, velocityGradientYy) = ComputeGradient(topology, velocityY);
        var divergence = new double[solveState.Mesh.CellCount];
        var vorticityZ = new double[solveState.Mesh.CellCount];

        for (var cellIndex = 0; cellIndex < solveState.Mesh.CellCount; cellIndex++)
        {
            divergence[cellIndex] = velocityGradientXx[cellIndex] + velocityGradientYy[cellIndex];
            vorticityZ[cellIndex] = velocityGradientYx[cellIndex] - velocityGradientXy[cellIndex];
        }

        var cells = snapshot.Cells
            .Select(cell => new SolverReviewCellGeometry(
                cell.CellIndex,
                cell.OriginalCellId,
                cell.CenterX,
                cell.CenterY,
                cell.Area,
                cell.Vertices))
            .ToArray();

        var faces = Enumerable.Range(0, solveState.Mesh.FaceCount)
            .Select(faceIndex =>
            {
                var zoneIndex = solveState.Mesh.FaceBoundaryZoneIndices[faceIndex];
                var zone = zoneIndex >= 0
                    ? solveState.Mesh.BoundaryZones[zoneIndex]
                    : null;
                return new SolverReviewFaceSegment(
                    faceIndex,
                    solveState.Mesh.OriginalFaceIds[faceIndex],
                    solveState.Mesh.FaceStartX[faceIndex],
                    solveState.Mesh.FaceStartY[faceIndex],
                    solveState.Mesh.FaceEndX[faceIndex],
                    solveState.Mesh.FaceEndY[faceIndex],
                    solveState.Mesh.FaceLeftCellIndices[faceIndex],
                    solveState.Mesh.FaceRightCellIndices[faceIndex],
                    solveState.Mesh.FaceRightCellIndices[faceIndex] < 0,
                    zone?.BoundaryType == Meshing.Domain.SolverBoundaryType.Wall,
                    zone?.BoundaryType.ToString() ?? "Interior",
                    zone?.BodyId);
            })
            .ToArray();

        var bounds = ComputeBounds(cells);
        var scalarFields = new[]
        {
            CreateScalarField("density", "Density", "kg/m^3", density),
            CreateScalarField("velocity-x", "Velocity X", "m/s", velocityX),
            CreateScalarField("velocity-y", "Velocity Y", "m/s", velocityY),
            CreateScalarField("speed", "Speed", "m/s", speed),
            CreateScalarField("pressure", "Static Pressure", "Pa", staticPressure),
            CreateScalarField("pressure-coefficient", "Pressure Coefficient", "Cp", pressureCoefficient),
            CreateScalarField("turbulent-kinetic-energy", "Turbulent Kinetic Energy", "m^2/s^2", turbulentKineticEnergy),
            CreateScalarField("turbulence-intensity-percent", "Turbulence Intensity", "%", turbulenceIntensityPercent),
            CreateScalarField("specific-dissipation-rate", "Specific Dissipation Rate", "1/s", specificDissipationRate),
            CreateScalarField("eddy-viscosity", "Eddy Viscosity", "Pa*s", eddyViscosity),
            CreateScalarField("wall-distance", "Wall Distance", "m", wallDistance),
            CreateScalarField("mass-residual", "Mass Residual", string.Empty, massResidual),
            CreateScalarField("x-momentum-residual", "X-Momentum Residual", string.Empty, momentumXResidual),
            CreateScalarField("y-momentum-residual", "Y-Momentum Residual", string.Empty, momentumYResidual),
            CreateScalarField("momentum-residual-magnitude", "Momentum Residual Magnitude", string.Empty, momentumResidualMagnitude),
            CreateScalarField("k-residual", "k Residual", string.Empty, turbulentKineticEnergyResidual),
            CreateScalarField("omega-residual", "omega Residual", string.Empty, specificDissipationRateResidual),
            CreateScalarField("pressure-gradient-magnitude", "|grad p|", "Pa/m", pressureGradientMagnitude),
            CreateScalarField("speed-gradient-magnitude", "|grad |U||", "1/s", speedGradientMagnitude),
            CreateScalarField("density-gradient-magnitude", "|grad rho|", "kg/m^4", densityGradientMagnitude),
            CreateScalarField("k-gradient-magnitude", "|grad k|", "(m^2/s^2)/m", turbulentKineticEnergyGradientMagnitude),
            CreateScalarField("omega-gradient-magnitude", "|grad omega|", "(1/s)/m", specificDissipationRateGradientMagnitude),
            CreateScalarField("eddy-viscosity-gradient-magnitude", "|grad mu_t|", "(Pa*s)/m", eddyViscosityGradientMagnitude),
            CreateScalarField("velocity-divergence", "Velocity Divergence", "1/s", divergence),
            CreateScalarField("vorticity-z", "Vorticity Z", "1/s", vorticityZ),
            CreateScalarField("cell-aspect-ratio", "Cell Aspect Ratio", string.Empty, cellAspectRatio),
            CreateScalarField("minimum-corner-angle-degrees", "Minimum Corner Angle", "deg", minimumCornerAngleDegrees),
        };

        var lastForce = solveState.ForceHistory.LastOrDefault();
        var runSummary = new SolverReviewRunSummary(
            outputs?.Lift ?? lastForce?.Lift,
            outputs?.Drag ?? lastForce?.Drag,
            outputs?.Cx ?? lastForce?.Cx,
            outputs?.Cy ?? lastForce?.Cy,
            outputs?.ReferenceArea ?? snapshot.Metadata.ReferenceArea);

        var metadata = new SolverReviewMetadata(
            caseId ?? "single-case",
            displayName ?? caseId ?? "Single Case",
            (generatedAtUtc ?? DateTimeOffset.UtcNow).UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
            solveState.Case.Freestream.AngleOfAttackDegrees,
            solveState.ModelId,
            solveState.ModelKind.ToString(),
            solveState.Status.ToString(),
            snapshot.Metadata.ReferenceArea,
            solveState.Mesh.CellCount,
            solveState.Mesh.FaceCount,
            solveState.Mesh.BoundaryZoneCount,
            solveState.IterationHistory.Count,
            solveState.Warnings.Select(warning => warning.Message).ToArray());

        return new SolverReviewBundle(
            metadata,
            bounds,
            runSummary,
            referencePoint,
            cells,
            faces,
            scalarFields,
            snapshot.Surfaces,
            solveState.IterationHistory.Select(MapResidualSample).ToArray(),
            solveState.ForceHistory.ToArray());
    }

    public SolverReviewBundle ProjectMeshPreview(
        SolverMesh mesh,
        SectionSurfaceDiscretization surfaces,
        double angleOfAttackDegrees,
        string caseId,
        string displayName,
        CartesianBackgroundGrid? squareLeafGrid = null,
        DateTimeOffset? generatedAtUtc = null,
        IReadOnlyList<string>? warnings = null)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(surfaces);

        var facesById = mesh.Faces.ToDictionary(face => face.Id);
        var boundaryLookup = mesh.Boundaries.ToDictionary(boundary => boundary.SegmentId, StringComparer.Ordinal);
        var wallAdjacentCellIds = mesh.Boundaries
            .Where(boundary => boundary.BoundaryType == SolverBoundaryType.Wall)
            .SelectMany(boundary => boundary.FaceIds)
            .Select(faceId => facesById[faceId].LeftCellId)
            .Distinct()
            .ToHashSet();
        var wallCrossingLengthByCellId = mesh.Boundaries
            .Where(boundary => boundary.BoundaryType == SolverBoundaryType.Wall)
            .SelectMany(boundary => boundary.FaceIds)
            .Select(faceId => facesById[faceId])
            .GroupBy(face => face.LeftCellId)
            .ToDictionary(
                group => group.Key,
                group => group.Sum(face => Math.Sqrt(
                    ((face.End.X - face.Start.X) * (face.End.X - face.Start.X))
                    + ((face.End.Y - face.Start.Y) * (face.End.Y - face.Start.Y)))));
        var squareCellsById = squareLeafGrid?.Cells.ToDictionary(cell => cell.Id);
        var squareBoundsByCellId = squareLeafGrid is null
            ? null
            : squareCellsById!.ToDictionary(
                entry => entry.Key,
                entry => squareLeafGrid.ResolveBounds(entry.Value));
        var previewCutCellGeometryBuilder = squareLeafGrid is null
            ? null
            : new PreviewCutCellGeometryBuilder(surfaces);

        var cells = new List<SolverReviewCellGeometry>(mesh.Cells.Count);
        var area = new double[mesh.Cells.Count];
        var aspectRatio = new double[mesh.Cells.Count];
        var minimumCornerAngleDegrees = new double[mesh.Cells.Count];
        var wallAdjacentIndicator = new double[mesh.Cells.Count];
        var bodyCrossingLength = new double[mesh.Cells.Count];
        var sharpCornerIndicator = new double[mesh.Cells.Count];
        var highAspectRatioIndicator = new double[mesh.Cells.Count];
        var cellType = new double[mesh.Cells.Count];
        var refinementLevel = new double[mesh.Cells.Count];

        for (var cellIndex = 0; cellIndex < mesh.Cells.Count; cellIndex++)
        {
            var cell = mesh.Cells[cellIndex];
            var (centroid, cellArea, vertices, resolvedAspectRatio, resolvedMinimumCornerAngleDegrees) =
                squareBoundsByCellId is not null && squareBoundsByCellId.TryGetValue(cell.Id, out var squareBounds)
                    ? cell.CellType == SolverCellType.CutCell
                        && previewCutCellGeometryBuilder is not null
                        && previewCutCellGeometryBuilder.TryBuildFluidPolygon(squareBounds, out var cutPolygon)
                            ? BuildPolygonCellGeometry(cutPolygon)
                            : BuildSquareCellGeometry(squareBounds)
                    : BuildFaceDerivedCellGeometry(cell, facesById);

            area[cellIndex] = cellArea;
            aspectRatio[cellIndex] = resolvedAspectRatio;
            minimumCornerAngleDegrees[cellIndex] = resolvedMinimumCornerAngleDegrees;
            wallAdjacentIndicator[cellIndex] = wallAdjacentCellIds.Contains(cell.Id) ? 1.0 : 0.0;
            bodyCrossingLength[cellIndex] = wallCrossingLengthByCellId.TryGetValue(cell.Id, out var crossingLength)
                ? crossingLength
                : 0.0;
            sharpCornerIndicator[cellIndex] = minimumCornerAngleDegrees[cellIndex] <= 12.0 ? 1.0 : 0.0;
            highAspectRatioIndicator[cellIndex] = aspectRatio[cellIndex] >= 25.0 ? 1.0 : 0.0;
            cellType[cellIndex] = cell.CellType switch
            {
                SolverCellType.Fluid => 0.0,
                SolverCellType.CutCell => 1.0,
                SolverCellType.BoundaryLayer => 2.0,
                _ => -1.0,
            };
            refinementLevel[cellIndex] = squareCellsById is not null
                && squareCellsById.TryGetValue(cell.Id, out var squareCell)
                && squareCell.SquareAddress is not null
                    ? squareCell.SquareAddress.Level
                    : 0.0;

            cells.Add(new SolverReviewCellGeometry(
                cellIndex,
                cell.Id,
                centroid.X,
                centroid.Y,
                cellArea,
                vertices));
        }

        var faces = mesh.Faces
            .Select(face =>
            {
                var boundary = face.BoundarySegmentId is not null && boundaryLookup.TryGetValue(face.BoundarySegmentId, out var resolvedBoundary)
                    ? resolvedBoundary
                    : null;
                return new SolverReviewFaceSegment(
                    face.Id,
                    face.Id,
                    face.Start.X,
                    face.Start.Y,
                    face.End.X,
                    face.End.Y,
                    face.LeftCellId,
                    face.RightCellId ?? -1,
                    face.RightCellId is null,
                    boundary?.BoundaryType == SolverBoundaryType.Wall,
                    boundary?.BoundaryType.ToString() ?? "Interior",
                    boundary?.BodyId);
            })
            .ToArray();

        var scalarFields = new[]
        {
            CreateScalarField("cell-area", "Cell Area", "m^2", area),
            CreateScalarField("cell-aspect-ratio", "Cell Aspect Ratio", string.Empty, aspectRatio),
            CreateScalarField("minimum-corner-angle-degrees", "Minimum Corner Angle", "deg", minimumCornerAngleDegrees),
            CreateScalarField("wall-adjacent-indicator", "Wall Adjacent Indicator", string.Empty, wallAdjacentIndicator),
            CreateScalarField("body-crossing-length", "Cell-To-Body Crossing Length", "m", bodyCrossingLength),
            CreateScalarField("sharp-corner-indicator", "Sharp Corner Indicator", string.Empty, sharpCornerIndicator),
            CreateScalarField("high-aspect-indicator", "High Aspect Indicator", string.Empty, highAspectRatioIndicator),
            CreateScalarField("cell-type", "Cell Type", string.Empty, cellType),
            CreateScalarField("refinement-level", "Refinement Level", string.Empty, refinementLevel),
        };

        var surfaceSeries = surfaces.Chains
            .OrderBy(chain => chain.InputOrder)
            .ThenBy(chain => chain.BodyId, StringComparer.Ordinal)
            .Select(chain => new FieldExportSurfaceSeries(
                chain.BodyId,
                chain.DisplayName,
                chain.InputOrder,
                chain.Loop
                    .Select(point => new FieldExportSurfacePoint(
                        point.X,
                        point.Y,
                        Cp: 0.0,
                        ApproximateWallShearStressMagnitudePascal: 0.0))
                    .ToArray()))
            .ToArray();

        var metadata = new SolverReviewMetadata(
            caseId,
            displayName,
            (generatedAtUtc ?? DateTimeOffset.UtcNow).UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
            angleOfAttackDegrees,
            ModelId: squareLeafGrid is null ? "mesh-preview" : "mesh-preview-square-v2",
            ModelKind: "MeshPreview",
            Status: "MeshPreview",
            ReferenceArea: Math.Max(surfaces.SectionReferenceChord, 1.0e-9),
            CellCount: mesh.Cells.Count,
            FaceCount: mesh.Faces.Count,
            BoundaryZoneCount: mesh.Boundaries.Count,
            CompletedIterations: 0,
            Warnings: warnings ?? []);

        return new SolverReviewBundle(
            metadata,
            ComputeBounds(cells),
            new SolverReviewRunSummary(
                Lift: null,
                Drag: null,
                Cx: null,
                Cy: null,
                ReferenceArea: Math.Max(surfaces.SectionReferenceChord, 1.0e-9)),
            ReferencePoint: null,
            cells,
            faces,
            scalarFields,
            surfaceSeries,
            ResidualHistory: [],
            ForceHistory: []);
    }

    private static (SolverPoint Centroid, double Area, FieldExportPoint[] Vertices, double AspectRatio, double MinimumCornerAngleDegrees)
        BuildFaceDerivedCellGeometry(
        SolverCell cell,
        IReadOnlyDictionary<int, SolverFace> facesById)
    {
        var polygon = SolverCellGeometry.BuildOrderedPolygon(cell, facesById);
        return BuildPolygonCellGeometry(polygon);
    }

    private static (SolverPoint Centroid, double Area, FieldExportPoint[] Vertices, double AspectRatio, double MinimumCornerAngleDegrees)
        BuildPolygonCellGeometry(
        IReadOnlyList<SolverPoint> polygon)
    {
        var centroid = SolverCellGeometry.ComputeCentroid(polygon);
        var cellArea = Math.Abs(SolverCellGeometry.ComputeSignedArea(polygon));
        var vertices = polygon
            .Select(point => new FieldExportPoint(point.X, point.Y))
            .ToArray();

        return (
            centroid,
            cellArea,
            vertices,
            ComputeBoundingBoxAspectRatio(vertices),
            ComputeMinimumCornerAngleDegrees(vertices));
    }

    private static (SolverPoint Centroid, double Area, FieldExportPoint[] Vertices, double AspectRatio, double MinimumCornerAngleDegrees)
        BuildSquareCellGeometry(CartesianCellBounds bounds)
    {
        var width = bounds.MaxX - bounds.MinX;
        var height = bounds.MaxY - bounds.MinY;
        var vertices = new[]
        {
            new FieldExportPoint(bounds.MinX, bounds.MinY),
            new FieldExportPoint(bounds.MaxX, bounds.MinY),
            new FieldExportPoint(bounds.MaxX, bounds.MaxY),
            new FieldExportPoint(bounds.MinX, bounds.MaxY),
        };

        return (
            new SolverPoint(
                0.5 * (bounds.MinX + bounds.MaxX),
                0.5 * (bounds.MinY + bounds.MaxY)),
            Math.Max(width * height, 1.0e-12),
            vertices,
            Math.Max(width, height) / Math.Max(Math.Min(width, height), 1.0e-12),
            90.0);
    }

    private static SolverReviewBounds ComputeBounds(IReadOnlyList<SolverReviewCellGeometry> cells)
    {
        var minX = double.PositiveInfinity;
        var maxX = double.NegativeInfinity;
        var minY = double.PositiveInfinity;
        var maxY = double.NegativeInfinity;

        foreach (var cell in cells)
        {
            foreach (var point in cell.Vertices)
            {
                minX = Math.Min(minX, point.X);
                maxX = Math.Max(maxX, point.X);
                minY = Math.Min(minY, point.Y);
                maxY = Math.Max(maxY, point.Y);
            }
        }

        return new SolverReviewBounds(minX, maxX, minY, maxY);
    }

    private static SolverReviewScalarField CreateScalarField(
        string id,
        string displayName,
        string unit,
        IReadOnlyList<double> values)
    {
        var minimum = double.PositiveInfinity;
        var maximum = double.NegativeInfinity;

        for (var index = 0; index < values.Count; index++)
        {
            var value = values[index];
            if (!double.IsFinite(value))
            {
                continue;
            }

            minimum = Math.Min(minimum, value);
            maximum = Math.Max(maximum, value);
        }

        if (!double.IsFinite(minimum) || !double.IsFinite(maximum))
        {
            minimum = 0.0;
            maximum = 0.0;
        }

        return new SolverReviewScalarField(id, displayName, unit, minimum, maximum, values);
    }

    private static SingleRunResidualSample MapResidualSample(TurbulentIterationSample sample)
    {
        return new SingleRunResidualSample(
            sample.Iteration,
            sample.MaximumMassResidual,
            sample.L2MassResidual,
            sample.BoundaryMassImbalance,
            sample.MaximumKResidual,
            sample.MaximumOmegaResidual,
            sample.MaximumEddyViscosity,
            sample.MinimumDensity,
            sample.MaximumDensity,
            sample.MaximumMomentumXResidual,
            sample.MaximumMomentumYResidual,
            sample.MaximumPressureCorrection,
            sample.MomentumXLinearSolve,
            sample.MomentumYLinearSolve,
            sample.PressureCorrectionLinearSolve,
            sample.KLinearSolve,
            sample.OmegaLinearSolve,
            sample.PressureCorrectionSweepCount,
            sample.IterationSolveMilliseconds,
            sample.TransportScheme,
            sample.MinimumGaugePressure,
            sample.MaximumGaugePressure,
            sample.PressureFloorHitCount,
            sample.PressureFloorActiveCellCount,
            sample.MinimumAppliedPressureCorrection,
            sample.MaximumAppliedPressureCorrection);
    }

    private static (double[] GradientX, double[] GradientY) ComputeGradient(
        FiniteVolumeTopology topology,
        IReadOnlyList<double> values)
    {
        var gradientX = new double[topology.Mesh.CellCount];
        var gradientY = new double[topology.Mesh.CellCount];
        LeastSquaresGradientCalculator.ComputeScalarGradient(
            topology,
            values is double[] denseValues ? denseValues : values.ToArray(),
            static (_, _) => double.NaN,
            gradientX,
            gradientY);
        return (gradientX, gradientY);
    }

    private static double[] ComputeGradientMagnitude(
        FiniteVolumeTopology topology,
        IReadOnlyList<double> values)
    {
        var (gradientX, gradientY) = ComputeGradient(topology, values);
        var magnitude = new double[topology.Mesh.CellCount];

        for (var cellIndex = 0; cellIndex < topology.Mesh.CellCount; cellIndex++)
        {
            magnitude[cellIndex] = Math.Sqrt(
                (gradientX[cellIndex] * gradientX[cellIndex])
                + (gradientY[cellIndex] * gradientY[cellIndex]));
        }

        return magnitude;
    }

    private static double ComputeBoundingBoxAspectRatio(IReadOnlyList<FieldExportPoint> vertices)
    {
        var minX = double.PositiveInfinity;
        var maxX = double.NegativeInfinity;
        var minY = double.PositiveInfinity;
        var maxY = double.NegativeInfinity;

        foreach (var vertex in vertices)
        {
            minX = Math.Min(minX, vertex.X);
            maxX = Math.Max(maxX, vertex.X);
            minY = Math.Min(minY, vertex.Y);
            maxY = Math.Max(maxY, vertex.Y);
        }

        var width = Math.Max(maxX - minX, 1.0e-12);
        var height = Math.Max(maxY - minY, 1.0e-12);
        return Math.Max(width, height) / Math.Min(width, height);
    }

    private static double ComputeMinimumCornerAngleDegrees(IReadOnlyList<FieldExportPoint> vertices)
    {
        var minimumAngle = 180.0;

        for (var index = 0; index < vertices.Count; index++)
        {
            var previous = vertices[(index - 1 + vertices.Count) % vertices.Count];
            var current = vertices[index];
            var next = vertices[(index + 1) % vertices.Count];
            var incomingX = previous.X - current.X;
            var incomingY = previous.Y - current.Y;
            var outgoingX = next.X - current.X;
            var outgoingY = next.Y - current.Y;
            var incomingLength = Math.Sqrt((incomingX * incomingX) + (incomingY * incomingY));
            var outgoingLength = Math.Sqrt((outgoingX * outgoingX) + (outgoingY * outgoingY));
            if (incomingLength <= 1.0e-12 || outgoingLength <= 1.0e-12)
            {
                continue;
            }

            var cosine = ((incomingX * outgoingX) + (incomingY * outgoingY)) / (incomingLength * outgoingLength);
            var angleDegrees = Math.Acos(Math.Clamp(cosine, -1.0, 1.0)) * (180.0 / Math.PI);
            minimumAngle = Math.Min(minimumAngle, angleDegrees);
        }

        return double.IsFinite(minimumAngle) ? minimumAngle : 0.0;
    }
}
