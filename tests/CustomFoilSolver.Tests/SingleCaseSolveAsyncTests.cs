using CustomFoilSolver.Contracts;
using CustomFoilSolver.Progress;
using CustomFoilSolver.Services;
using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;

namespace CustomFoilSolver.Tests;

public sealed class SingleCaseSolveAsyncTests
{
    [Fact]
    public void SingleCaseSolveRequest_composes_existing_leaf_contracts_and_freezes_host_signature()
    {
        var geometry = new GeometryImportRequest(
            physicalReferenceChord: 1.0,
            elements:
            [
                new GeometryElementInput(
                    "main",
                    "Unit test foil\n1.0 0.0\n0.5 0.1\n0.0 0.0\n0.5 -0.1\n1.0 0.0",
                    "unit-test.dat")
            ],
            sectionName: "Unit test");
        var medium = WorkingMediumDefinition.FromPreset(WorkingMediumPreset.Air);
        var freestream = new FreestreamDefinition(32.0, 4.0);
        var initialization = TurbulenceInitializationPolicy.Explicit(0.02, 0.05);
        var options = new TurbulentFlowSolverOptions(IterationCount: 12, RelaxationFactor: 0.4, WarmStartIterations: 2);
        var request = new SingleCaseSolveRequest(
            geometry,
            MeshGenerationPreset.SolverDefault,
            new MeshGenerationOverrides(TargetSurfacePointsPerBody: 180),
            new MeshOperatingPointHint(1_200_000.0, 1.0),
            medium,
            freestream,
            TurbulenceModelKind.SstKOmega,
            initialization,
            options);

        Assert.Same(geometry, request.Geometry);
        Assert.Equal(MeshGenerationPreset.SolverDefault, request.MeshPreset);
        Assert.Equal(180, request.MeshOverrides!.TargetSurfacePointsPerBody);
        Assert.Equal(1_200_000.0, request.MeshOperatingPointHint!.ReferenceReynoldsNumber);
        Assert.Same(medium, request.Medium);
        Assert.Same(freestream, request.Freestream);
        Assert.Equal(TurbulenceModelKind.SstKOmega, request.ModelKind);
        Assert.Same(initialization, request.Initialization);
        Assert.Same(options, request.SolverOptions);
    }

    [Fact]
    public void Completed_single_case_result_keeps_host_friendly_status_with_optional_advanced_detail()
    {
        var completed = new SingleCaseSolveResult.Completed(
            SolveTerminalStatus.Converged,
            Outputs: null,
            Warnings: [],
            AdvancedDetail: null);

        Assert.Equal(SolveTerminalStatus.Converged, completed.Status);
        Assert.Null(completed.AdvancedDetail);
        Assert.Empty(completed.Warnings);
    }

    [Fact]
    public void Facade_interface_accepts_progress_and_cancellation_from_day_one()
    {
        var method = typeof(ICustomFoilSolver).GetMethod(nameof(ICustomFoilSolver.RunSingleAsync));

        Assert.NotNull(method);
        Assert.Equal(typeof(IProgress<SolverProgress>), method!.GetParameters()[1].ParameterType);
        Assert.Equal(typeof(CancellationToken), method.GetParameters()[2].ParameterType);
    }
}
