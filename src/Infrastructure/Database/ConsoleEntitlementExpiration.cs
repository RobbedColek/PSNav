using System;
using System.Globalization;
using System.Text.Json;

namespace PSNav.Infrastructure.Database;

internal static class ConsoleEntitlementExpiration
{
    internal static bool TryReadCached(string json, out DateTimeOffset? expiration)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            return TryRead(document.RootElement, out expiration);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            expiration = null;
            return false;
        }
    }

    // Only an explicitly infinite license can clear a previously stored date during migration
    internal static bool TryRead(JsonElement root, out DateTimeOffset? expiration)
    {
        expiration = null;
        if (root.ValueKind != JsonValueKind.Object)
            return false;

        if (root.TryGetProperty("license", out JsonElement license) && license.ValueKind == JsonValueKind.Object)
        {
            if (license.TryGetProperty("isInfiniteDuration", out JsonElement infinite) &&
                infinite.ValueKind == JsonValueKind.True)
                return true;

            if (license.TryGetProperty("expiration", out JsonElement date) &&
                date.ValueKind == JsonValueKind.String && date.TryGetDateTimeOffset(out DateTimeOffset end))
            {
                expiration = end;
                return true;
            }
        }

        if ((root.TryGetProperty("inactive_date", out JsonElement inactive) ||
             root.TryGetProperty("inactiveDate", out inactive)) &&
            inactive.ValueKind == JsonValueKind.String &&
            DateTimeOffset.TryParse(inactive.GetString(), CultureInfo.InvariantCulture, out DateTimeOffset fallback))
        {
            expiration = fallback;
            return true;
        }

        return false;
    }
}
