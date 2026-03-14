using CustomFoilSolver.Contracts;
using CustomFoilSolver.Services;

namespace CustomFoilSolver.Tests.Visualization;

public sealed class VisualizationIntegrationRegressionTests
{
    [Fact]
    public void RunSingleAsync_remains_the_lean_default_solve_surface()
    {
        var method = typeof(ICustomFoilSolver).GetMethod(nameof(ICustomFoilSolver.RunSingleAsync));

        Assert.NotNull(method);
        Assert.Equal(3, method!.GetParameters().Length);
        Assert.Equal(typeof(SingleCaseSolveRequest), method.GetParameters()[0].ParameterType);
        Assert.Equal(typeof(Task<SingleCaseSolveResult>), method.ReturnType);
        Assert.DoesNotContain(
            typeof(SingleCaseSolveResult.Completed).GetProperties(),
            property => property.Name is nameof(SingleCaseVisualizationResult.Completed.Visualization)
                or nameof(SingleCaseVisualizationResult.Completed.Artifacts)
                or nameof(SingleCaseVisualizationResult.Completed.Quality));
    }

    [Fact]
    public void Visualization_surfaces_remain_explicit_and_separate_from_default_solving()
    {
        var visualizationMethod = typeof(ICustomFoilSolver).GetMethod(nameof(ICustomFoilSolver.RunSingleVisualizationAsync));
        var standardSolveMethod = typeof(ICustomFoilSolver).GetMethod(nameof(ICustomFoilSolver.RunSingleAsync));

        Assert.NotNull(visualizationMethod);
        Assert.NotNull(standardSolveMethod);
        Assert.NotEqual(standardSolveMethod!.Name, visualizationMethod!.Name);
        Assert.Equal(typeof(SingleCaseVisualizationRequest), visualizationMethod.GetParameters()[0].ParameterType);
        Assert.Equal(typeof(Task<SingleCaseVisualizationResult>), visualizationMethod.ReturnType);
    }
}
