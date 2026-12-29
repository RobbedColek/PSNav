using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FluentFTP;
using FluentFTP.Exceptions;
using PSNav.Models.Common;
using PSNav.Models.Consoles;

namespace PSNav.Services.Consoles;

public sealed class ConsoleUserService : IConsoleUserService
{
    private const string HomeDirectory = "/user/home";
    private const string LicenseDirectory = "license";
    private const string UserNameFile = "username.dat";
    private const string RifExtension = ".rif";

    public async Task<IReadOnlyList<ConsoleUserInfo>> ReadUsersAsync(string ipAddress, int port,
        IProgress<ProgressReport>? progress = null)
    {
        if (!IPAddress.TryParse(ipAddress, out IPAddress? address))
            throw new ArgumentException("Enter a valid console IP address.", nameof(ipAddress));

        if (port is < 1 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(port), "The FTP port must be between 1 and 65535.");

        string endpoint = $"{address}:{port}";
        string stage = "Connecting";
        await using UsersFtpClient client = new(address.ToString(), port);

        try
        {
            progress?.Report(new ProgressReport(stage));
            await client.Connect();

            stage = "Finding users";
            progress?.Report(new ProgressReport(stage));
            List<string> userIds = (await client.ListDirectoryAsync(HomeDirectory))
                .Where(entry => entry.Type == FtpObjectType.Directory && IsUserId(entry.Name))
                .Select(entry => entry.Name)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToList();

            var users = new List<ConsoleUserInfo>(userIds.Count);
            for (int i = 0; i < userIds.Count; i++)
            {
                string userId = userIds[i];
                stage = $"Reading user {userId}";
                progress?.Report(new ProgressReport($"Reading console users... {i + 1}/{userIds.Count}",
                    (double)(i + 1) / userIds.Count * 100));

                string userDirectory = $"{HomeDirectory}/{userId}";
                users.Add(new ConsoleUserInfo(
                    ParseUserId(userId),
                    await TryReadUserNameAsync(client, userDirectory),
                    await TryReadAccountIdAsync(client, $"{userDirectory}/{LicenseDirectory}")));
            }

            return users;
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(
                $"Console FTP {endpoint} — {stage}: {exception.Message}", exception);
        }
    }

    private static bool IsUserId(string name) =>
        name.Length is > 0 and <= 8 && name.All(Uri.IsHexDigit);

    private static uint ParseUserId(string name) =>
        uint.Parse(name, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private static async Task<List<FtpListItem>> TryListUserDirectoryAsync(UsersFtpClient client, string directory)
    {
        try
        {
            return await client.ListDirectoryAsync(directory);
        }
        catch (Exception exception) when (exception is FtpException or IOException)
        {
            Trace.TraceWarning($"Could not list console directory {directory}: {exception.Message}");
            return [];
        }
    }

    private static async Task<string?> TryReadUserNameAsync(UsersFtpClient client, string userDirectory)
    {
        List<FtpListItem> entries = await TryListUserDirectoryAsync(client, userDirectory);
        string? remoteName = entries
            .Where(entry => entry.Type == FtpObjectType.File)
            .Select(entry => entry.Name)
            .FirstOrDefault(name => name.Equals(UserNameFile, StringComparison.OrdinalIgnoreCase));

        if (remoteName is null)
            return null;

        byte[]? data = await client.TryDownloadBytesAsync($"{userDirectory}/{remoteName}");
        if (data is null)
            return null;

        int end = Array.IndexOf(data, (byte)0);
        string name = Encoding.UTF8.GetString(data, 0, end < 0 ? data.Length : end).Trim();
        return name.Length == 0 ? null : name;
    }

    private static async Task<ulong?> TryReadAccountIdAsync(UsersFtpClient client, string licenseDirectory)
    {
        List<FtpListItem> entries = await TryListUserDirectoryAsync(client, licenseDirectory);
        foreach (string remoteName in entries
                     .Where(entry => entry.Type == FtpObjectType.File &&
                                     entry.Name.EndsWith(RifExtension, StringComparison.OrdinalIgnoreCase))
                     .Select(entry => entry.Name)
                     .OrderBy(name => name, StringComparer.Ordinal))
        {
            byte[]? data = await client.TryDownloadBytesAsync($"{licenseDirectory}/{remoteName}");
            if (data is not null && RifLicense.TryReadAccountId(data) is ulong accountId)
                return accountId;
        }

        return null;
    }

    private sealed class UsersFtpClient : AsyncFtpClient
    {
        public UsersFtpClient(string host, int port) : base(host, "anonymous", "anonymous", port)
        {
            Config.EncryptionMode = FtpEncryptionMode.None;
            Config.DataConnectionEncryption = false;
            Config.DataConnectionType = FtpDataConnectionType.PASV;
            Config.DownloadDataType = FtpDataType.Binary;
            Config.ListingDataType = FtpDataType.Binary;
            Config.ConnectTimeout = 5000;
            Config.ReadTimeout = 15000;
            Config.DataConnectionConnectTimeout = 15000;
            Config.DataConnectionReadTimeout = 15000;
            Config.RetryAttempts = 1;
            Config.SelfConnectMode = FtpSelfConnectMode.Never;
            Config.DisconnectWithQuit = false;
        }

        public async Task<List<FtpListItem>> ListDirectoryAsync(string directory)
        {
            await SetWorkingDirectory(directory);

            const string command = "LIST";
            List<string> rawListing = await GetListingInternal(command,
                FtpListOption.ForceList | FtpListOption.NoPath, false, CancellationToken.None);

            if (LastReply.Type != FtpResponseType.PositiveCompletion)
                throw new FtpCommandException(LastReply);

            string path = directory;
            FtpListItem item = null!;
            List<FtpListItem> listing = [];
            for (int i = 0; i < rawListing.Count; i++)
                LoadBasicListingInfo(ref path, ref item, listing, rawListing, ref i, command,
                    rawListing[i], false, false, false);

            return listing;
        }

        public async Task<byte[]?> TryDownloadBytesAsync(string path)
        {
            try
            {
                return await DownloadBytes(path, CancellationToken.None);
            }
            catch (Exception exception) when (exception is FtpException or IOException)
            {
                return null;
            }
        }

        public override Task<Stream> OpenReadInternal(string path, FtpDataType type, long fileLen,
            long restart, bool ignoreStaleData, CancellationToken token = default)
        {
            if (restart != 0)
                throw new IOException("The transfer was interrupted, automatic FTP resume is disabled.");

            return base.OpenReadInternal(path, type, fileLen, restart, ignoreStaleData, token);
        }
    }
}