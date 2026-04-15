using System.Text.Json;
using CustomFoilSolver.ReviewWeb.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();
builder.Services.AddSingleton<SeligAirfoilLibraryService>();
builder.Services.AddSingleton<ReviewBundleService>();
builder.Services.AddSingleton<ReviewGenerationJobStore>();

var app = builder.Build();

app.UseStaticFiles();
app.UseRouting();

app.MapRazorPages();

app.MapGet("/api/review-bundles", async (ReviewBundleService service, CancellationToken cancellationToken) =>
{
    var bundles = await service.ListBundlesAsync(cancellationToken);
    return Results.Json(bundles, JsonOptions());
});

app.MapGet("/api/review-catalog", (ReviewBundleService service) =>
{
    return Results.Json(service.GetCatalog(), JsonOptions());
});

app.MapGet("/api/review-airfoil-library/{caseId}/thumbnail", (string caseId, ReviewBundleService service) =>
{
    try
    {
        return Results.Json(service.BuildLibraryThumbnail(caseId), JsonOptions());
    }
    catch (Exception exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
});

app.MapPost("/api/review-profile-preview", (ReviewBundleGenerationRequest request, ReviewBundleService service) =>
{
    if (string.Equals(request.ProfileSourceKind, "library", StringComparison.OrdinalIgnoreCase)
        && string.IsNullOrWhiteSpace(request.CaseId))
    {
        return Results.BadRequest(new { error = "caseId is required." });
    }

    try
    {
        return Results.Json(service.BuildProfilePreview(request), JsonOptions());
    }
    catch (Exception exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
});

app.MapGet("/api/review-bundles/content", (string path, ReviewBundleService service) =>
{
    if (!service.TryResolveBundlePath(path, out var fullPath, out var error))
    {
        return Results.BadRequest(new { error });
    }

    return Results.File(fullPath, "application/json");
});

app.MapPost("/api/review-bundles/generate", async (ReviewBundleGenerationRequest request, ReviewBundleService service, CancellationToken cancellationToken) =>
{
    if (string.Equals(request.ProfileSourceKind, "library", StringComparison.OrdinalIgnoreCase)
        && string.IsNullOrWhiteSpace(request.CaseId))
    {
        return Results.BadRequest(new { error = "caseId is required." });
    }

    if (!double.IsFinite(request.AngleOfAttackDegrees))
    {
        return Results.BadRequest(new { error = "angleOfAttackDegrees must be finite." });
    }

    try
    {
        var descriptor = await service.GenerateBenchmarkBundleAsync(request, cancellationToken);
        return Results.Json(descriptor, JsonOptions());
    }
    catch (Exception exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
});

app.MapPost("/api/review-bundles/generate-jobs", (ReviewBundleGenerationRequest request, ReviewBundleService service, ReviewGenerationJobStore jobs) =>
{
    if (string.Equals(request.ProfileSourceKind, "library", StringComparison.OrdinalIgnoreCase)
        && string.IsNullOrWhiteSpace(request.CaseId))
    {
        return Results.BadRequest(new { error = "caseId is required." });
    }

    if (!double.IsFinite(request.AngleOfAttackDegrees))
    {
        return Results.BadRequest(new { error = "angleOfAttackDegrees must be finite." });
    }

    var snapshot = jobs.StartJob((progress, cancellationToken) =>
        service.GenerateBenchmarkBundleAsync(request, cancellationToken, progress));
    return Results.Json(snapshot, JsonOptions());
});

app.MapGet("/api/review-bundles/generate-jobs/{jobId}", (string jobId, ReviewGenerationJobStore jobs) =>
{
    return jobs.TryGetSnapshot(jobId, out var snapshot)
        ? Results.Json(snapshot, JsonOptions())
        : Results.NotFound(new { error = $"Generation job '{jobId}' was not found." });
});

app.MapPost("/api/review-bundles/generate-jobs/{jobId}/cancel", (string jobId, ReviewGenerationJobStore jobs) =>
{
    return jobs.TryRequestCancellation(jobId, out var snapshot)
        ? Results.Json(snapshot, JsonOptions())
        : Results.NotFound(new { error = $"Generation job '{jobId}' was not found." });
});

app.Run();

static JsonSerializerOptions JsonOptions()
{
    return new JsonSerializerOptions(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };
}
