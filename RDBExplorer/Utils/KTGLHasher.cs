using System.Text;

namespace RDBExplorer.Utils;

public static class KTGLHasher
{

    /// <summary>
    /// Uses for hashing database propety values
    /// </summary>
    /// <param name="propertyName"></param>
    /// <returns></returns>
    public static uint Hash(string propertyName) => HashBytes(Encoding.UTF8.GetBytes(propertyName));

    /// <summary>
    /// Worked on "ktid", "mtl", "grp", "oid", "oidex", "swg", "rigbin", "texinfo", "g1t" file types.
    /// "KAS_COS_006.g1m" → 0x0957FBEC
    /// </summary>
    /// <param name="nameWithExt"></param>
    /// <returns></returns>
    public static uint HashFile(string nameWithExt) => HashBytes(BuildFileName(nameWithExt));

    private static readonly char OpenChar = '\uFF3B'; //［
    private static readonly char CloseChar = '\uFF3D'; // ］

    public static byte[] BuildFileName(string nameWithExt)
    {
        string baseName = Path.GetFileNameWithoutExtension(nameWithExt);
        string extUpper = Path.GetExtension(nameWithExt).TrimStart('.').ToUpperInvariant();
        if (extUpper.Length == 0)
            throw new ArgumentException($"no extension in '{nameWithExt}'", nameof(nameWithExt));

        string text = $"R_{extUpper}{OpenChar}{baseName}{CloseChar}";
        return Encoding.UTF8.GetBytes(text);
    }

    // iv = Σ 31^(i+1)*(sbyte)data[i] (mod 2^32)
    public static uint HashBytes(ReadOnlySpan<byte> data)
    {
        unchecked
        {
            uint iv = 0;
            uint pow = 31;
            for (int i = 0; i < data.Length; i++)
            {
                iv += pow * (uint)(sbyte)data[i];
                pow *= 31;
            }
            return iv;
        }
    }
}
