using System.Globalization;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal static class DiscordSyncStatusText
{
    public static string FormatError(string? rawError)
    {
        if (string.IsNullOrWhiteSpace(rawError))
            return Loc.Text("DiscordSyncErrorUnknown");

        var pipe = rawError.IndexOf('|');
        var code = pipe >= 0 ? rawError[..pipe] : rawError;
        var detail = pipe >= 0 ? rawError[(pipe + 1)..] : null;
        string summary;

        if (code.StartsWith("ERR:AUTOPAUSE:", StringComparison.Ordinal))
        {
            var status = code["ERR:AUTOPAUSE:".Length..];
            summary = int.TryParse(status, NumberStyles.Integer, CultureInfo.InvariantCulture, out var httpCode)
                ? Loc.Format("DiscordSyncErrorAutoPaused", httpCode)
                : Loc.Text("DiscordSyncErrorUnknown");
        }
        else if (code.StartsWith("ERR:HTTP:", StringComparison.Ordinal))
        {
            var status = code["ERR:HTTP:".Length..];
            summary = int.TryParse(status, NumberStyles.Integer, CultureInfo.InvariantCulture, out var httpCode)
                ? Loc.Format("DiscordSyncErrorHttp", httpCode)
                : Loc.Text("DiscordSyncErrorUnknown");
        }
        else if (code.StartsWith("ERR:REDIRECT:", StringComparison.Ordinal))
        {
            var status = code["ERR:REDIRECT:".Length..];
            summary = int.TryParse(status, NumberStyles.Integer, CultureInfo.InvariantCulture, out var httpCode)
                ? Loc.Format("DiscordSyncErrorRedirect", httpCode)
                : Loc.Text("DiscordSyncErrorUnknown");
        }
        else if (code.StartsWith("ERR:OVERFLOW:", StringComparison.Ordinal))
        {
            var count = code["ERR:OVERFLOW:".Length..];
            summary = int.TryParse(count, NumberStyles.Integer, CultureInfo.InvariantCulture, out var dropped)
                ? Loc.Format("DiscordSyncErrorOverflow", dropped)
                : Loc.Text("DiscordSyncErrorUnknown");
        }
        else if (code == "ERR:INVALID")
        {
            return detail is not null ? Loc.Reason(detail) : Loc.Text("DiscordWebhookUrlInvalid");
        }
        else
        {
            summary = code switch
            {
                "ERR:RATELIMIT" => Loc.Text("DiscordSyncErrorRateLimit"),
                "ERR:NETWORK" => Loc.Text("DiscordSyncErrorNetwork"),
                "ERR:TIMEOUT" => Loc.Text("DiscordSyncErrorTimeout"),
                "ERR:UNAVAILABLE" => Loc.Text("DiscordSyncErrorUnavailable"),
                _ => Loc.Text("DiscordSyncErrorUnknown"),
            };
        }

        return string.IsNullOrWhiteSpace(detail) ? summary : $"{summary} {detail}";
    }

    public static string? FormatBadgeTooltip(DiscordSyncStatusSnapshot status) =>
        status.VisualState switch
        {
            DiscordSyncVisualState.Error => Loc.Format(
                "DiscordSyncBadgeErrorTooltip",
                FormatError(status.ErrorSummary)
            ),
            DiscordSyncVisualState.Active => Loc.Text("DiscordSyncBadgeActiveTooltip"),
            _ => null,
        };

    public static string? FormatSubheaderTooltip(DiscordSyncStatusSnapshot status) =>
        status.VisualState switch
        {
            DiscordSyncVisualState.Active => Loc.Text("DiscordSyncSubheaderActiveTooltip"),
            DiscordSyncVisualState.Paused => Loc.Text("DiscordSyncSubheaderPausedTooltip"),
            DiscordSyncVisualState.Error => Loc.Format(
                "DiscordSyncSubheaderErrorTooltip",
                FormatError(status.ErrorSummary)
            ),
            _ => null,
        };
}
