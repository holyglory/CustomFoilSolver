using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CustomFoilSolver.ReviewWeb.Services;

public sealed record SeligAirfoilLibraryEntry(
    string CaseId,
    string DisplayName,
    string FileName,
    string FileStem,
    string SourceUrl);

public sealed class SeligAirfoilLibraryService
{
    private const string CatalogUrl = "https://m-selig.ae.illinois.edu/ads/coord_database.html";
    private const string CoordinateBaseUrl = "https://m-selig.ae.illinois.edu/ads/coord/";

    private static readonly Regex CatalogLinkRegex = new(
        "href\\s*=\\s*[\"'](?:\\.\\./)?coord/(?<file>[^\"'#?]+\\.dat)[\"']",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };

    private readonly string repoRoot;
    private readonly string manifestPath;
    private readonly string cacheDirectory;
    private readonly string localCoordinateDirectory;
    private readonly HttpClient httpClient = new();
    private readonly ILogger<SeligAirfoilLibraryService> logger;
    private readonly Lock sync = new();
    private IReadOnlyList<SeligAirfoilLibraryEntry>? cachedEntries;
    private Dictionary<string, SeligAirfoilLibraryEntry>? cachedEntriesByCaseId;

    public SeligAirfoilLibraryService(IWebHostEnvironment environment, ILogger<SeligAirfoilLibraryService> logger)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(logger);

        this.logger = logger;
        repoRoot = Path.GetFullPath(Path.Combine(environment.ContentRootPath, "..", ".."));
        cacheDirectory = Path.Combine(repoRoot, "artifacts", "selig-airfoil-library");
        manifestPath = Path.Combine(cacheDirectory, "catalog.json");
        localCoordinateDirectory = Path.Combine(repoRoot, "external-data", "uiuc", "coordinates");
        Directory.CreateDirectory(cacheDirectory);
    }

    public IReadOnlyList<SeligAirfoilLibraryEntry> GetEntries()
    {
        lock (sync)
        {
            EnsureCatalogLoaded();
            return cachedEntries!;
        }
    }

    public SeligAirfoilLibraryEntry GetEntry(string caseId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);

        lock (sync)
        {
            EnsureCatalogLoaded();
            if (cachedEntriesByCaseId!.TryGetValue(caseId.Trim(), out var entry))
            {
                return entry;
            }
        }

        throw new InvalidOperationException($"Airfoil profile '{caseId}' was not found in the Selig library catalog.");
    }

    public string GetCoordinateText(string caseId)
    {
        var entry = GetEntry(caseId);
        var localSamplePath = Path.Combine(localCoordinateDirectory, entry.FileName);
        if (File.Exists(localSamplePath))
        {
            return File.ReadAllText(localSamplePath);
        }

        var cachedPath = Path.Combine(cacheDirectory, entry.FileName);
        if (!File.Exists(cachedPath))
        {
            logger.LogInformation("Downloading Selig airfoil '{CaseId}' from {SourceUrl}.", caseId, entry.SourceUrl);
            var content = httpClient.GetStringAsync(entry.SourceUrl).GetAwaiter().GetResult();
            File.WriteAllText(cachedPath, content.Replace("\r\n", "\n", StringComparison.Ordinal));
        }

        return File.ReadAllText(cachedPath);
    }

    private void EnsureCatalogLoaded()
    {
        if (cachedEntries is not null)
        {
            return;
        }

        IReadOnlyList<SeligAirfoilLibraryEntry> entries;
        try
        {
            entries = LoadCatalogFromCacheOrRemote();
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Falling back to local UIUC coordinate samples for the Selig library catalog.");
            entries = LoadLocalFallbackEntries();
        }

        cachedEntries = entries;
        cachedEntriesByCaseId = entries.ToDictionary(entry => entry.CaseId, StringComparer.Ordinal);
    }

    private IReadOnlyList<SeligAirfoilLibraryEntry> LoadCatalogFromCacheOrRemote()
    {
        if (File.Exists(manifestPath))
        {
            var cachedJson = File.ReadAllText(manifestPath);
            var cached = JsonSerializer.Deserialize<List<SeligAirfoilLibraryEntry>>(cachedJson, SerializerOptions);
            if (cached is { Count: > 0 })
            {
                return cached;
            }
        }

        logger.LogInformation("Fetching the full Selig airfoil catalog from {CatalogUrl}.", CatalogUrl);
        var html = httpClient.GetStringAsync(CatalogUrl).GetAwaiter().GetResult();
        var entries = CatalogLinkRegex.Matches(html)
            .Select(match => match.Groups["file"].Value.Trim())
            .Where(fileName => !string.IsNullOrWhiteSpace(fileName))
            .Select(fileName => CreateEntry(fileName))
            .DistinctBy(entry => entry.CaseId, StringComparer.Ordinal)
            .OrderBy(entry => entry.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (entries.Length == 0)
        {
            throw new InvalidOperationException("The Selig airfoil catalog page did not contain any DAT coordinate links.");
        }

        File.WriteAllText(manifestPath, JsonSerializer.Serialize(entries, SerializerOptions));
        return entries;
    }

    private IReadOnlyList<SeligAirfoilLibraryEntry> LoadLocalFallbackEntries()
    {
        if (!Directory.Exists(localCoordinateDirectory))
        {
            throw new InvalidOperationException("No local UIUC coordinate directory is available for fallback airfoil browsing.");
        }

        var entries = Directory.EnumerateFiles(localCoordinateDirectory, "*.dat", SearchOption.TopDirectoryOnly)
            .Select(path => CreateEntry(Path.GetFileName(path)))
            .OrderBy(entry => entry.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (entries.Length == 0)
        {
            throw new InvalidOperationException("The local UIUC coordinate directory does not contain any DAT profiles.");
        }

        return entries;
    }

    private static SeligAirfoilLibraryEntry CreateEntry(string fileName)
    {
        var sanitizedFileName = Path.GetFileName(fileName);
        var stem = Path.GetFileNameWithoutExtension(sanitizedFileName);
        var caseId = $"selig-{stem.ToLowerInvariant()}";
        return new SeligAirfoilLibraryEntry(
            caseId,
            stem.ToUpperInvariant(),
            sanitizedFileName,
            stem,
            $"{CoordinateBaseUrl}{sanitizedFileName}");
    }
}
