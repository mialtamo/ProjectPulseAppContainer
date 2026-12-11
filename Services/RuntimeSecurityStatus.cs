using System.Reflection;
using System.Net;
using Microsoft.AspNetCore.Hosting;

namespace ProjectPulse.Processor.Services;

public static class RuntimeSecurityStatus
{
    public static Version MinimumRequiredVersion { get; } = new(10, 0, 16);
    public static string DotNetVersion { get; } = Environment.Version.ToString();
    public static string AspNetCoreVersion { get; } =
        typeof(IWebHost).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion.Split('+')[0] ?? "unknown";

    public static bool IsSupported { get; } =
        MeetsMinimum(DotNetVersion) && MeetsMinimum(AspNetCoreVersion);

    public static bool MeetsMinimum(string? value) =>
        Version.TryParse(value, out var version) &&
        version.Major == MinimumRequiredVersion.Major &&
        version >= MinimumRequiredVersion;

    public static string Message =>
        $"Installed .NET: {DotNetVersion}; ASP.NET Core: {AspNetCoreVersion}. Minimum required: {MinimumRequiredVersion}. Rebuild and redeploy with patched base images.";

    public static string AddBanner(string html, bool isRta)
    {
        var state = IsSupported ? "Runtime security requirement met" : "Security update required";
        var detail = IsSupported
            ? "Runtime version check passed."
            : isRta ? "RTA polling suspended. " + Message
                    : "Service Bus role: upgrade required; existing retry behavior is unchanged. " + Message;
        var colors = IsSupported ? "#166534" : "#991b1b";
        var background = IsSupported ? "#f0fdf4" : "#fef2f2";
        var banner = $"<aside role=\"{(IsSupported ? "status" : "alert")}\" style=\"box-sizing:border-box;width:100%;padding:12px 20px;background:{background};color:{colors};border:1px solid {colors};font:14px system-ui,sans-serif\"><strong>{WebUtility.HtmlEncode(state)}</strong><div>{WebUtility.HtmlEncode(detail)}</div><div>Installed .NET: {WebUtility.HtmlEncode(DotNetVersion)} | ASP.NET Core: {WebUtility.HtmlEncode(AspNetCoreVersion)} | Minimum required: {MinimumRequiredVersion}</div></aside>";
        return html.Replace("<body>", "<body>" + banner, StringComparison.Ordinal);
    }
}
