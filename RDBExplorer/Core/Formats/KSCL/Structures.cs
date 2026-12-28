using System.Runtime.InteropServices;

namespace RDBExplorer.Core.Formats.KSCL
{
    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 76)]
    public struct KSCLHeader
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)]
        public char[] Magic;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)]
        public char[] Version;
        public uint FileSize;
        public uint SectionCount;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 12)]
        public ushort[] MemoryFlags;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)]
        public uint[] PoolSizes;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)]
        public uint[] UnkPoolSizes;
        public uint Padding;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 28)]
    public struct SectionHeader
    {
        public SectionType TypeId;
        public uint TotalSize;
        public uint DictionarySize;
        public uint SecionTableSize;
        public ushort Flags;
        public ushort ItemCount;
        public uint Unk;
        public uint SecionTablePointer;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 12)]
    public struct SubTableHeader
    {
        public uint TypeId;
        public uint ItemCount;
        public uint TotalSize;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 8)]
    public struct TextureDictEntry
    {
        public ushort Id;
        public ushort NameIndex;
        public uint Unknown;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 60)]
    public struct PaneBaseHeader
    {
        public ushort Id;
        public ushort NameIndex;
        public uint Type;
        public float PosX;
        public float PosY;
        public float PosZ;
        public float RotX;
        public float RotY;
        public float RotZ;
        public float ScaleX;
        public float ScaleY;
        public float ScaleZ;
        public ushort Width;
        public ushort Height;
        public ushort Flags;
        public short ParentIndex;
        public ushort KindFlags;
        public ushort ChildCount;
        public ushort DrawableType;
        public short Unknown3A;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 12)]
    public struct AnimBindingDictEntry
    {
        public uint CurveIndex;
        public ushort PaneIndex;
        public ushort PropertyId;
        public uint Unknown;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 4)]
    public struct GroupDictEntry
    {
        public ushort Id;
        public ushort NameIndex;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 44)]
    public struct AnimTagDictEntry
    {
        public ushort Id;
        public ushort NameIndex;
        public uint Unknown04;
        public ushort StartFrame;
        public ushort EndFrame;
        public uint Unknown0C;
        public ushort Index;
        public ushort LoopFlag;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 24)]
        public byte[] Reserved;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 32)]
    public struct FCurveDictEntry
    {
        public double Scale;
        public double MinValue;
        public double MaxValue;
        public ushort Index;
        public ushort Flags;
        public uint Reserved;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 64)]
    public struct FCurveKeyRaw
    {
        public double Time;
        public double Value;
        public double InTangent;
        public double OutTangent;
        public double Param4;
        public double Param5;
        public double Param6;
        public double Param7;
    }
}
