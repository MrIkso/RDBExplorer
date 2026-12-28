using RDBExplorer.Core.Models;

namespace RDBExplorer.Core;

public static class ShaderPathResolver
{
    private const uint ShaderTypeId = 0x7BCD279F;
    private const uint ShaderPassthrough = 0x69B8CB0F;
    private const uint ShaderDefault = 0xF0608E3A;
    private const uint ShaderRejected = 0xEC7B0597;

    private static readonly HashSet<uint> PassthroughHashesA = new()
    {
        0x154DBB99, 0xC32701C9, 0x3DC29F92,
        0x22B4C449, 0x7DBD25CF, 0xE3C5D0A1,
    };

    private static readonly HashSet<uint> PassthroughHashesB = new()
    {
        0x7AB3A93C, 0x450A09C7,
    };

    private static readonly Dictionary<uint, uint> ShaderRemixMap = new()
    {
        [0x23625BF7] = 0xAC9ED13E,
        [0xAA99D41B] = 0x460B392A,
        [0x347300BE] = 0x9C481F79,
        [0x58C2D622] = 0xF0FFD1C1,
        [0xF72FA41A] = 0x8F6C9FB9,
    };

    private static readonly HashSet<uint> SubfolderHashes = new()
    {
        0x6C0B209D, 0xA54B3E4D,
    };

    public static bool TryFormatShaderPath(RDBHeader header, RDBEntry entry, out string path)
    {
        path = null;

        uint hash = entry.FileKtid;
        if (hash == ShaderPassthrough)
            hash = ShaderDefault;

        bool needSubfolder = false;

        if (PassthroughHashesA.Contains(hash))
        {
            hash = ShaderRejected;
        }
        else if (ShaderRemixMap.TryGetValue(hash, out var remixed))
        {
            hash = remixed;
        }
        else if (PassthroughHashesB.Contains(hash))
        {
            hash = ShaderRejected;
        }
        else if (SubfolderHashes.Contains(hash))
        {
            if (entry.Flags.Location == RDBLocationType.Virtual)
                return false;

            needSubfolder = true;
        }
        else
        {
            hash = ShaderRejected;
        }

        string baseFolder = header.FolderPath ?? string.Empty;
        if (baseFolder.Length > 0 && !baseFolder.EndsWith('/'))
            baseFolder += "/";

        string hexHash = hash.ToString("x8");

        if (needSubfolder)
        {
            string folderByte = (hash & 0xFF).ToString("x2");
            path = $"{baseFolder}{folderByte}/0x{hexHash}.file";
        }
        else
        {
            path = $"shader_dx12/0x{hexHash}.file";
        }

        return true;
    }
}
