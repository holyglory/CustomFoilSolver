using System.Collections.Concurrent;

namespace CustomFoilSolver.ReviewWeb.Services;

public sealed record ReviewGenerationProgress(
    double FractionComplete,
    string Stage,
    string Message,
    int? CurrentCellCount = null)
{
    public double FractionComplete { get; } = double.IsFinite(FractionComplete)
        ? Math.Clamp(FractionComplete, 0.0, 1.0)
        : throw new ArgumentOutOfRangeException(nameof(FractionComplete), "Review-generation progress fraction must be finite.");

    public string Stage { get; } = string.IsNullOrWhiteSpace(Stage)
        ? throw new ArgumentException("Review-generation progress stage is required.", nameof(Stage))
        : Stage;

    public string Message { get; } = string.IsNullOrWhiteSpace(Message)
        ? throw new ArgumentException("Review-generation progress message is required.", nameof(Message))
        : Message;

    public int? CurrentCellCount { get; } = CurrentCellCount is null || CurrentCellCount >= 0
        ? CurrentCellCount
        : throw new ArgumentOutOfRangeException(nameof(CurrentCellCount), "Review-generation current cell count must be non-negative when provided.");
}

public sealed record ReviewGenerationJobSnapshot(
    string JobId,
    string State,
    string Stage,
    string Message,
    double ProgressFraction,
    int? CurrentCellCount,
    double ElapsedSeconds,
    double? EstimatedRemainingSeconds,
    DateTimeOffset CreatedUtc,
    DateTimeOffset? StartedUtc,
    DateTimeOffset? CompletedUtc,
    ReviewBundleDescriptor? Result,
    string? Error,
    bool CancellationRequested);

public sealed class ReviewGenerationJobStore
{
    private readonly ConcurrentDictionary<string, ReviewGenerationJob> jobs = new(StringComparer.Ordinal);

    public ReviewGenerationJobSnapshot StartJob(
        Func<IProgress<ReviewGenerationProgress>, CancellationToken, Task<ReviewBundleDescriptor>> runner)
    {
        ArgumentNullException.ThrowIfNull(runner);

        var job = new ReviewGenerationJob(Guid.NewGuid().ToString("N"));
        if (!jobs.TryAdd(job.JobId, job))
        {
            throw new InvalidOperationException("Failed to register the review-generation job.");
        }

        _ = Task.Run(async () =>
        {
            job.MarkRunning("Queued", "Waiting for the worker to start.");
            var progress = new Progress<ReviewGenerationProgress>(job.ReportProgress);
            try
            {
                var result = await runner(progress, job.CancellationTokenSource.Token);
                job.MarkCompleted(result);
            }
            catch (OperationCanceledException)
            {
                job.MarkCancelled("Generation was cancelled.");
            }
            catch (Exception exception)
            {
                job.MarkFailed(exception.Message);
            }
        });

        return job.CreateSnapshot();
    }

    public bool TryGetSnapshot(string jobId, out ReviewGenerationJobSnapshot snapshot)
    {
        if (jobs.TryGetValue(jobId, out var job))
        {
            snapshot = job.CreateSnapshot();
            return true;
        }

        snapshot = default!;
        return false;
    }

    public bool TryRequestCancellation(string jobId, out ReviewGenerationJobSnapshot snapshot)
    {
        if (jobs.TryGetValue(jobId, out var job))
        {
            job.RequestCancellation();
            snapshot = job.CreateSnapshot();
            return true;
        }

        snapshot = default!;
        return false;
    }

    private sealed class ReviewGenerationJob
    {
        private readonly object gate = new();
        private string state = "Queued";
        private string stage = "Queued";
        private string message = "Waiting to start.";
        private double progressFraction;
        private int? currentCellCount;
        private DateTimeOffset? startedUtc;
        private DateTimeOffset? completedUtc;
        private ReviewBundleDescriptor? result;
        private string? error;
        private bool cancellationRequested;

        public ReviewGenerationJob(string jobId)
        {
            JobId = jobId;
            CreatedUtc = DateTimeOffset.UtcNow;
            CancellationTokenSource = new CancellationTokenSource();
        }

        public string JobId { get; }

        public DateTimeOffset CreatedUtc { get; }

        public CancellationTokenSource CancellationTokenSource { get; }

        public void MarkRunning(string nextStage, string nextMessage)
        {
            lock (gate)
            {
                startedUtc ??= DateTimeOffset.UtcNow;
                state = "Running";
                stage = nextStage;
                message = nextMessage;
            }
        }

        public void ReportProgress(ReviewGenerationProgress progress)
        {
            lock (gate)
            {
                startedUtc ??= DateTimeOffset.UtcNow;
                state = "Running";
                stage = progress.Stage;
                message = progress.Message;
                progressFraction = Math.Max(progressFraction, progress.FractionComplete);
                currentCellCount = progress.CurrentCellCount ?? currentCellCount;
            }
        }

        public void MarkCompleted(ReviewBundleDescriptor descriptor)
        {
            lock (gate)
            {
                startedUtc ??= DateTimeOffset.UtcNow;
                completedUtc = DateTimeOffset.UtcNow;
                state = "Completed";
                stage = "Complete";
                message = $"Generated {descriptor.DisplayName}.";
                progressFraction = 1.0;
                result = descriptor;
                error = null;
                cancellationRequested = false;
            }
        }

        public void MarkFailed(string failureMessage)
        {
            lock (gate)
            {
                startedUtc ??= DateTimeOffset.UtcNow;
                completedUtc = DateTimeOffset.UtcNow;
                state = "Failed";
                stage = "Failed";
                message = failureMessage;
                error = failureMessage;
            }
        }

        public void MarkCancelled(string cancellationMessage)
        {
            lock (gate)
            {
                startedUtc ??= DateTimeOffset.UtcNow;
                completedUtc = DateTimeOffset.UtcNow;
                state = "Cancelled";
                stage = "Cancelled";
                message = cancellationMessage;
                error = null;
                cancellationRequested = true;
            }
        }

        public void RequestCancellation()
        {
            lock (gate)
            {
                if (state is "Completed" or "Failed" or "Cancelled")
                {
                    return;
                }

                cancellationRequested = true;
                state = "Cancelling";
                stage = "Cancelling";
                message = "Stopping after the current meshing step reaches a cancellation check.";
                CancellationTokenSource.Cancel();
            }
        }

        public ReviewGenerationJobSnapshot CreateSnapshot()
        {
            lock (gate)
            {
                var referenceEnd = completedUtc ?? DateTimeOffset.UtcNow;
                var effectiveStart = startedUtc ?? CreatedUtc;
                var elapsedSeconds = Math.Max(0.0, (referenceEnd - effectiveStart).TotalSeconds);
                double? estimatedRemainingSeconds = state == "Running" && progressFraction > 0.02
                    ? Math.Max(0.0, (elapsedSeconds / progressFraction) - elapsedSeconds)
                    : null;

                return new ReviewGenerationJobSnapshot(
                    JobId,
                    state,
                    stage,
                    message,
                    progressFraction,
                    currentCellCount,
                    elapsedSeconds,
                    estimatedRemainingSeconds,
                    CreatedUtc,
                    startedUtc,
                    completedUtc,
                    result,
                    error,
                    cancellationRequested);
            }
        }
    }
}
