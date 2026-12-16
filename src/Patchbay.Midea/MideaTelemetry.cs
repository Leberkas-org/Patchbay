namespace Patchbay.Midea;

using System.Diagnostics;
using System.Diagnostics.Metrics;

/// <summary>
/// OpenTelemetry ActivitySource and metrics for Patchbay.Midea.
/// Consumers register these with their OTel SDK (e.g. AddSource("Patchbay.Midea")).
/// </summary>
internal static class MideaTelemetry
{
    public static readonly ActivitySource Source = new("Patchbay.Midea", "0.1.0");
    public static readonly Meter Meter = new("Patchbay.Midea", "0.1.0");

    public static readonly Counter<long> CommandsSent =
        Meter.CreateCounter<long>("midea.commands.sent", description: "Number of commands sent to the device");

    public static readonly Counter<long> ResponsesReceived =
        Meter.CreateCounter<long>("midea.responses.received", description: "Number of responses received from the device");

    public static readonly Histogram<double> HandshakeDuration =
        Meter.CreateHistogram<double>("midea.handshake.duration", "ms", "Duration of the 8370 handshake");
}
