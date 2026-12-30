using System;
using System.Globalization;
using System.Text.Json;

namespace PSNav.Infrastructure.Database;

internal static class ConsoleEntitlementDates
{
    internal static bool TryReadAcquisition(JsonElement root, out DateTimeOffset? acquisition)
    {
        acquisition = null;
        if (root.ValueKind == JsonValueKind.Object &&
            (root.TryGetProperty("creation_date", out JsonElement date) ||
             root.TryGetProperty("creationDate", out date)) &&
            date.ValueKind == JsonValueKind.String && date.TryGetDateTimeOffset(out DateTimeOffset created))
        {
            acquisition = created;
            return true;
        }

        return false;
    }

    // Only an explicitly infinite license can clear a previously stored date during migration
    internal static bool TryReadExpiration(JsonElement root, out DateTimeOffset? expiration)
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
