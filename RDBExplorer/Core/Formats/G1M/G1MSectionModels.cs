using OpenTK.Mathematics;

namespace RDBExplorer.Core.Formats.G1M;

public class G1MSectionInfo
{
    public int Index { get; set; }
    public G1MSectionMagic RawMagic { get; set; }
    public string Magic { get; set; } = string.Empty;
    public uint RawVersion { get; set; }
    public string Version { get; set; } = string.Empty;
    public int VersionNumber { get; set; }
    public long Offset { get; set; }
    public uint Size { get; set; }
    public bool KnownByEngine { get; set; }
}

public struct G1MSocketEndpoint
{
    public short BoneId;
    public short Unknown;
    public float Weight;
    public Vector3 Scale;
    public Vector3 Position;
}

public class G1MSocketGroup
{
    public int Index { get; set; }
    public G1MSocketEndpoint Start { get; set; }
    public G1MSocketEndpoint End { get; set; }
}

public struct G1MBoneBind
{
    public uint MatrixId;
    public ushort SignatureHigh;
    public ushort ReferenceBoneId;
    public ushort ReservedHigh;
    public ushort BoneId;
    public bool IsExternalBone;

    public uint JointMapSignature => (uint)((SignatureHigh << 16) | ReferenceBoneId);
}

public class G1MBoneBindSet
{
    public int Index { get; set; }
    public List<G1MBoneBind> Binds { get; set; } = new();
}

public class G1MCollisionSubsection
{
    public uint SubsectionType { get; set; }
    public uint EntryCount { get; set; }
    public uint Size { get; set; }
    public byte[] RawPayload { get; set; } = Array.Empty<byte>();
}

public class G1MHairSubsection
{
    public uint SubsectionType { get; set; }
    public uint EntryCount { get; set; }
    public uint Size { get; set; }
    public byte[] RawPayload { get; set; } = Array.Empty<byte>();
}

public struct G1MSoftNodeInfluence
{
    public uint NodeId;
    public float Weight;
}

public class G1MSoftNode
{
    public uint NodeId { get; set; }
    public Vector3 Position { get; set; }
    public Vector3 Rotation { get; set; }
    public (byte, byte, byte, byte) InfluenceFlags { get; set; }
    public List<G1MSoftNodeInfluence> Influences { get; set; } = new();
}

public class G1MSoftEntry
{
    public int EntryIndex { get; set; }
    public uint EntryId { get; set; }
    public uint RootBoneId { get; set; }
    public List<G1MSoftNode> Nodes { get; set; } = new();
}

public class G1MSoftSubsection
{
    public G1MSoftSubsectionType SubsectionType { get; set; }
    public uint Size { get; set; }
    public List<G1MSoftEntry> Entries { get; set; } = new();
    public byte[] RawPayload { get; set; } = Array.Empty<byte>();
}

public struct G1MQuantizationBounds
{
    public Vector3 SphereCenter;
    public float SphereRadius;
    public Vector3 MinBounds;
    public Vector3 MaxBounds;
    public uint Flags;

    public Vector3 Size => MaxBounds - MinBounds;

    public Vector3 Dequantize(Vector3 normalized01)
    {
        if (SphereRadius > 0f)
            return SphereCenter + (normalized01 * 2.0f - Vector3.One) * SphereRadius;
        return MinBounds + normalized01 * Size;
    }
}

public struct G1MMeshletDescriptor
{
    public uint PrimOffset;
    public uint PrimCount;
    public uint VertOffset;
    public uint VertCount;
}

public struct G1MMeshletMeta
{
    public uint Unknown0;
    public uint Unknown1;
    public uint SubmeshPacked;
    public int SubmeshIndex => (int)(SubmeshPacked & 0xFFFF);
}

