using ProjectPulse.Processor.Options;

namespace ProjectPulse.Processor.Services;

internal static class RtaApiKeyHeader
{
    public static string? GetConfiguredKey(ClaimProcessorOptions options)
    {
        // Read the exact lowercase environment variable directly as well as through configuration binding.
        var apiKey = Environment.GetEnvironmentVariable("x-api-key");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            apiKey = options.XApiKey;
        }

        return string.IsNullOrWhiteSpace(apiKey) ? null : apiKey;
    }

    public static void Apply(HttpRequestMessage request, ClaimProcessorOptions options)
    {
        var apiKey = GetConfiguredKey(options);
        if (apiKey is not null)
            request.Headers.TryAddWithoutValidation("x-api-key", apiKey);
    }
}
