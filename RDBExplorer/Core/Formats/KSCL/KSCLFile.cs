using System.Text.Json.Serialization;

namespace RDBExplorer.Core.Formats.KSCL
{
    public class KSCLFile
    {
        public KSCLHeader Header { get; set; }
        public string Version { get; set; } = string.Empty;

        public List<TextureEntry> Textures { get; set; } = new List<TextureEntry>();
        public List<PaneEntry> Panes { get; set; } = new List<PaneEntry>();
        public List<GroupEntry> Groups { get; set; } = new List<GroupEntry>();
        public List<AnimTagEntry> AnimTags { get; set; } = new List<AnimTagEntry>();
        public CanvasInfo? Canvas { get; set; }
        public List<FCurveEntry> FCurves { get; set; } = new List<FCurveEntry>();
        public List<AnimBindingEntry> AnimBindings { get; set; } = new List<AnimBindingEntry>();

        public List<Section> Sections { get; set; } = new List<Section>();

        public class Section
        {
            public SectionHeader Info { get; set; }
            public long Offset { get; set; }

            [JsonIgnore]
            public byte[] DictionaryData { get; set; } = Array.Empty<byte>();

            [JsonIgnore]
            public byte[] SectionData { get; set; } = Array.Empty<byte>();

            public List<SubTable> SubTables { get; set; } = new List<SubTable>();
        }

        public class SubTable
        {
            public uint TypeId { get; set; }
            public uint ItemCount { get; set; }
            public uint TotalSize { get; set; }

            [JsonIgnore]
            public List<byte[]> RawItems { get; set; } = new List<byte[]>();

            public List<string>? Strings { get; set; }
        }

        public class TextureEntry
        {
            public ushort Id { get; set; }
            public ushort NameIndex { get; set; }
            public uint Unknown { get; set; }
            public string Name { get; set; } = string.Empty;
        }

        public class Vec3
        {
            public float X { get; set; }
            public float Y { get; set; }
            public float Z { get; set; }

            public Vec3() { }
            public Vec3(float x, float y, float z)
            {
                X = x;
                Y = y;
                Z = z;
            }
        }

        public class PaneEntry
        {
            public ushort Id { get; set; }
            public ushort NameIndex { get; set; }
            public string Name { get; set; } = string.Empty;
            public uint Type { get; set; }
            public Vec3 Position { get; set; } = new Vec3();
            public Vec3 Rotation { get; set; } = new Vec3();
            public Vec3 Scale { get; set; } = new Vec3();
            public ushort Width { get; set; }
            public ushort Height { get; set; }
            public ushort Flags { get; set; }
            public short ParentIndex { get; set; }
            public ushort KindFlags { get; set; }
            public ushort ChildCount { get; set; }
            public ushort DrawableType { get; set; }
            public short Unknown3A { get; set; }
            public uint NodeFlags { get; set; }
            public float Alpha { get; set; }
            public uint UnknownTail { get; set; }
            public bool IsDrawable { get; set; }
            public ushort? ShapeIndex { get; set; }
            public uint? TextureIndex { get; set; }
            public string? TextureName { get; set; }
            public float[]? ExtraFloats { get; set; }
        }

        public class GroupEntry
        {
            public ushort Id { get; set; }
            public ushort NameIndex { get; set; }
            public string Name { get; set; } = string.Empty;
            public List<ushort> PaneIndices { get; set; } = new List<ushort>();
        }

        public class AnimTagEntry
        {
            public ushort Id { get; set; }
            public ushort NameIndex { get; set; }
            public string Name { get; set; } = string.Empty;
            public uint Unknown04 { get; set; }
            public ushort StartFrame { get; set; }
            public ushort EndFrame { get; set; }
            public uint Unknown0C { get; set; }
            public ushort Index { get; set; }
            public ushort LoopFlag { get; set; }
            public ushort? SubFlag { get; set; }
        }

        public class CanvasInfo
        {
            public uint Width { get; set; }
            public uint Height { get; set; }
        }

        public class FCurveEntry
        {
            public uint Index { get; set; }
            public uint Flags { get; set; }
            public double Scale { get; set; }
            public double MinValue { get; set; }
            public double MaxValue { get; set; }
            public List<FCurveKey> Keys { get; set; } = new List<FCurveKey>();
        }

        public class FCurveKey
        {
            public double Time { get; set; }
            public double Value { get; set; }
            public double InTangent { get; set; }
            public double OutTangent { get; set; }
            public double Param4 { get; set; }
            public double Param5 { get; set; }
            public double Param6 { get; set; }
            public double Param7 { get; set; }
        }

        public class AnimBindingEntry
        {
            public uint CurveIndex { get; set; }
            public ushort PaneIndex { get; set; }
            public string? PaneName { get; set; }
            public ushort PropertyId { get; set; }
            public uint Unknown { get; set; }
        }
    }
}
