using CustomFoilSolver.Meshing.Cartesian;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Layers;
using CustomFoilSolver.Meshing.Sizing;
using CustomFoilSolver.Meshing.Surface;

namespace CustomFoilSolver.Meshing.Generation;

public sealed class SectionMesher
{
    public MeshGenerationResult Generate(MeshGenerationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Section.Elements.Count != 1)
        {
            throw new NotSupportedException("SectionMesher currently supports only the single-element path.");
        }

        var surfaces = new SectionSurfaceDiscretizer().Discretize(request.Section, request.Preset, request.Overrides);
        _ = new BoundaryLayerCollarBuilder().Build(surfaces, request.Preset, request.Overrides, request.OperatingPointHint);
        var sizing = MeshSizingField.Compose(surfaces, request.Preset, request.Overrides, request.OperatingPointHint);
        var domain = new FarfieldDomainBuilder().Build(surfaces, sizing);
        var backgroundGrid = new CartesianBackgroundGridBuilder().Build(surfaces, sizing, domain);
        var clipped = new CutCellClipper().Clip(backgroundGrid, surfaces);

        var mesh = new Domain.SolverMesh(
            clipped.Cells,
            clipped.Faces,
            clipped.Boundaries,
            clipped.BodyIdentities,
            sizing.Recipe);

        return new MeshGenerationResult(
            Accepted: true,
            Mesh: mesh,
            Recipe: sizing.Recipe,
            Diagnostics: MeshGenerationDiagnostics.Empty);
    }
}
