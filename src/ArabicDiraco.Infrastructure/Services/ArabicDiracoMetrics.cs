using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace ArabicDiraco.Infrastructure.Services;

public static class ArabicDiracoTelemetry
{
    public const string ServiceName = "Arabic Diraco.Platform";
    public const string ServiceVersion = "1.0.0";

    // OpenTelemetry Tracing ActivitySource
    public static readonly ActivitySource ActivitySource = new(ServiceName, ServiceVersion);

    // OpenTelemetry Metrics Meter
    public static readonly Meter Meter = new(ServiceName, ServiceVersion);

    // Metric Instruments
    public static readonly Counter<long> RequestCount =
        Meter.CreateCounter<long>("arabicdiraco.requests.total", description: "Total HTTP requests received");

    public static readonly Histogram<double> RequestDurationMs =
        Meter.CreateHistogram<double>("arabicdiraco.requests.duration_ms", unit: "ms", description: "HTTP request latency in milliseconds");

    public static readonly Counter<long> ErrorCount =
        Meter.CreateCounter<long>("arabicdiraco.errors.total", description: "Total unhandled or 5xx application errors");

    public static readonly Counter<long> AuthFailures =
        Meter.CreateCounter<long>("arabicdiraco.auth.failures.total", description: "Total authentication failures or suspicious login attempts");

    public static readonly Counter<long> UploadFailures =
        Meter.CreateCounter<long>("arabicdiraco.uploads.failures.total", description: "Total failed media uploads");

    public static readonly Counter<long> MediaProcessingFailures =
        Meter.CreateCounter<long>("arabicdiraco.media.processing_failures.total", description: "Total media transcoding or processing failures");

    public static readonly Counter<long> PaymentFailures =
        Meter.CreateCounter<long>("arabicdiraco.payments.failures.total", description: "Total failed payment transactions or webhook errors");

    public static readonly Counter<long> OutboxEventsProcessed =
        Meter.CreateCounter<long>("arabicdiraco.outbox.processed.total", description: "Total outbox messages successfully delivered");

    public static readonly Counter<long> OutboxEventsFailed =
        Meter.CreateCounter<long>("arabicdiraco.outbox.failed.total", description: "Total outbox message processing failures");

    public static Activity? StartActivity(string operationName, ActivityKind kind = ActivityKind.Internal)
    {
        return ActivitySource.StartActivity(operationName, kind);
    }
}
