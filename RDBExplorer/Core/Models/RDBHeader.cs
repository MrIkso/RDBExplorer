using RDBExplorer.Core.Formats.ObjectDatabaseFile;
using RDBExplorer.Utils;
using System.Runtime.InteropServices;

namespace RDBExplorer.Core.Models
{
    public class RDBHeader
    {
        public KTGLHeader KTGLHeader { get; set; }
        public KoeiPlatform SystemId { get; set; }
        public int FileCount { get; set; }
        public uint DatabaseId { get; set; }
        public string FolderPath { get; set; }
    }

    // RdbFlags structure (bit fields)
    public enum RDBStorageFlags : byte
    {
        CompressionNone = 0,
        CompressionZlib = 1,      // 0x00100000 >> 20
        CompressionLz4 = 2,       // 0x00200000 >> 20
        CompressionXorZlib = 3, // 0x00300000 >> 20
        CompressionChecksumZlib = 4,  // 0x00400000 >> 20
    }

    public enum RDBLocationType : byte
    {
        Virtual,
        External,
        Internal,
    }

    [Flags]
    public enum RDXFlags : byte
    {
        Unknown1 = 1,
        Unknown2 = 2,
        RDXReference = 4,
        ExternalFile = 8,
        Unknown16 = 0x10,
        Unknown32 = 0x20,
        Unknown64 = 0x40,
        Unknown128 = 0x80,
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 4)]
    public struct RDBResourceInfo
    {
        private uint _value;

        public uint RawValue
        {
            readonly get => _value;
            set => _value = value;
        }

        public ushort Unknown1
        {
            readonly get => (ushort)(_value & 0xFFFF);
            set => _value = (_value & 0xFFFF0000) | value;
        }

        public RDBLocationType Location
        {
            readonly get => (RDBLocationType)((_value >> 16) & 0x0F);
            set => _value = (_value & ~0x000F0000u) | (((uint)value & 0x0F) << 16);
        }

        public RDBStorageFlags StorageType
        {
            readonly get => (RDBStorageFlags)((_value >> 20) & 0x0F);
            set => _value = (_value & ~0x00F00000u) | (((uint)value & 0x0F) << 20);
        }

        public byte Unknown2
        {
            readonly get => (byte)((_value >> 24) & 0x0F);
            set => _value = (_value & ~0x0F000000u) | (((uint)value & 0x0F) << 24);
        }

        public byte Unknown3
        {
            readonly get => (byte)((_value >> 28) & 0x03);
            set => _value = (_value & ~0x30000000u) | (((uint)value & 0x03) << 28);
        }

        public byte Unknown4
        {
            readonly get => (byte)((_value >> 30) & 0x03);
            set => _value = (_value & ~0xC0000000u) | (((uint)value & 0x03) << 30);
        }

        public readonly bool IsVirtual => _value == uint.MaxValue;

        public static RDBResourceInfo Virtual => new() { RawValue = uint.MaxValue };

        public override readonly string ToString() =>
            $"0x{_value:X8} [Unknown1=0x{Unknown1:X4}, Location={Location}, StorageType={StorageType}, Unknown2=0x{Unknown2:X}, Unknown3=0x{Unknown3:X}, Unknown4=0x{Unknown4:X}]";
    }

    [Flags]
    public enum RDBLinkFlags : byte
    {
        Virtual,
        External,
        Internal,
    }

    public class EntryLocation
    {
        public RDXFlags IndexFlags { get; set; }
        public byte IndexUnknown { get; set; }
        public RDBResourceInfo RDBResourceInfo { get; set; }
        public string ContainerPath { get; set; }
        public ulong Offset { get; set; }
        public ulong SizeInContainer { get; set; }
        public int FDataId { get; set; } = ushort.MaxValue;

        public bool HasValidRdxIndex => FDataId >= 0 && FDataId < ushort.MaxValue;
        public bool IsRdxExternal => HasValidRdxIndex && IndexFlags.HasFlag(RDXFlags.ExternalFile);

        public override string ToString()
        {
            return ContainerPath;
        }
    }

    public class RDBEntry
    {
        public KTGLHeader KTGLHeader { get; set; }
        public KoeiPlatform SystemId { get; set; }
        public long LinkParamSize { get; set; }
        public long FileSize { get; set; }
        public uint PropertySize { get; set; }
        public uint FileKtid { get; set; }
        public uint TypeInfoKtid { get; set; }
        public RDBResourceInfo Flags { get; set; }
        public int ResourceId  { get; set; }
        public int PropertiesCount { get; set; }
        public KidsOdbColumn[] Properties { get; set; }
        public long EntryOffsetInRDB { get; set; }
        public long LocationOffsetInRDB { get; set; }
        public EntryLocation Location { get; set; } = new();

        public bool IsExternal => Location.HasValidRdxIndex
            ? Location.IsRdxExternal
            : Flags.Location == RDBLocationType.External;

        private string _name;
        public string Name
        {
            get => _name ?? TypeIDHelper.Instance.GetFileName(FileKtid, TypeInfoKtid);
            set => _name = value;
        }
        public string TypeName => TypeIDHelper.GetTypeName(TypeInfoKtid);
    }
}
