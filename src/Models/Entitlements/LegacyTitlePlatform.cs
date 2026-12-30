using System;

namespace PSNav.Models.Entitlements;

internal static class LegacyTitlePlatform
{
    public static string? Infer(string? titleId)
    {
        // Check the narrower numeric ranges before the four-letter title families.
        ReadOnlySpan<char> id = titleId.AsSpan();
        for (int length = Math.Min(6, id.Length); length >= 4; length--)
        {
            if (MatchPrefix(id[..length]) is { } platform)
                return platform;
        }

        return null;
    }

    private static string? MatchPrefix(ReadOnlySpan<char> prefix) => prefix switch
    {
        // PS1 Classics
        "NPEE" or
        "NPEF" or
        "NPHI" or
        "NPHJ" or
        "NPJI" or
        "NPUI" or
        "NPUJ" => "PS1",

        // PS2 Classics
        "NPEC" or
        "NPED" or
        "NPHC" or
        "NPHD" or
        "NPJC" or
        "NPJD" or
        "NPUC" or
        "NPUD" => "PS2",

        // PS3
        "BCAS" or
        "BCES" or
        "BCET" or
        "BCJB" or
        "BCJS" or
        "BCUS" or
        "BLAS" or
        "BLES" or 
        "BLET" or
        "BLJM" or
        "BLJS" or
        "BLKS" or
        "BLUS" or
        "NPEA" or
        "NPEB" or
        "NPEJ" or
        "NPEL" or
        "NPEO" or
        "NPEP" or
        "NPHA" or
        "NPHB" or
        "NPHL" or
        "NPHO" or
        "NPHP" or
        "NPJA" or
        "NPKA" or
        "NPUA" or
        "NPUB" or
        "NPUK" or
        "NPUO" or
        "NPUP" => "PS3",

        // PS3 ranges within families also used by other platforms
        "NPJB60" or
        "NPJB70" or
        "NPJB90" or
        "NPJQ8" or
        "NPJQ9" or
        "NPJR8" or
        "NPJR9" => "PS3",

        // PSP
        "NPEG" or
        "NPEH" or
        "NPEW" or
        "NPEX" or
        "NPEZ" or
        "NPHG" or
        "NPHH" or
        "NPHY" or
        "NPHZ" or
        "NPJG" or
        "NPJW" or
        "NPJY" or
        "NPUG" or
        "NPUH" or
        "NPUW" or
        "NPUX" or
        "NPUY" or
        "NPUZ" or
        "NPXP" or
        "UCAS" or
        "UCED" or
        "UCES" or
        "UCJS" or
        "UCUS" or
        "ULAS" or
        "ULED" or
        "ULES" or
        "ULJM" or
        "ULJS" or
        "ULUS" => "PSP",

        // PSP ranges in the NPJH family
        "NPJH00" or
        "NPJH50" or
        "NPJH55" or
        "NPJH60" or
        "NPJH70" or
        "NPJH90" => "PSP",

        // PS Vita
        "PCSA" or
        "PCSB" or
        "PCSC" or
        "PCSD" or
        "PCSE" or
        "PCSF" or
        "PCSG" or
        "PCSH" or
        "PCSI" => "PSV",

        // PlayStation Mobile
        "NPNA" or
        "NPOA" or
        "NPPA" or
        "NPQA" => "PSM",

        // Everything else
        _ => null
    };
}
