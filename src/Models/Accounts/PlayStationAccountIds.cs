using System.Globalization;

namespace PSNav.Models.Accounts;

internal static class PlayStationAccountIds
{
    public static string ToHex(ulong accountId) =>
        accountId.ToString("X", CultureInfo.InvariantCulture);
}
