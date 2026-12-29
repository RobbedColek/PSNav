using System;
using System.Buffers.Binary;

namespace PSNav.Services.Consoles;

internal static class RifLicense
{
    private const int RifaHeaderSize = 0x400;
    private const int RifStructureSize = 0x400;
    private const int AccountIdOffset = 0x008;

    public static ulong? TryReadAccountId(ReadOnlySpan<byte> file)
    {
        int start = file.Length >= RifaHeaderSize && file[..4].SequenceEqual("rifa"u8)
            ? RifaHeaderSize
            : file.Length >= 4 && file[..4].SequenceEqual("RIF\0"u8)
                ? 0
                : -1;

        if (start < 0)
            return null;

        for (int offset = start; offset + AccountIdOffset + sizeof(ulong) <= file.Length;
            offset += RifStructureSize)
        {
            ReadOnlySpan<byte> rif = file[offset..];
            if (!rif[..4].SequenceEqual("RIF\0"u8))
                continue;

            ulong accountId = BinaryPrimitives.ReadUInt64BigEndian(rif[AccountIdOffset..]);
            if (accountId != 0)
                return accountId;
        }

        return null;
    }
}
