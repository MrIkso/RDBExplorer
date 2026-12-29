using System;
using System.Collections.Generic;
using System.Text;

namespace RDBExplorer.Core.Formats.G1M
{
    public class G1MGPropertySet
    {
        public List<G1MGProperty> Properties = new();
    }

    public class G1MGProperty
    {
        public string Name { get; set; } = string.Empty;
        public uint Unk1 { get; set; }
        public G1MShaderParamType BufferType { get; set; }
        public ushort BufferCount { get; set; }
        public ushort UnkFlag1 { get; set; }
        public ushort UnkFlag2 { get; set; }
        public ushort UnkFlag3 { get; set; }
        public byte[] Data { get; set; } = Array.Empty<byte>();
        public List<object> Values { get; set; } = new();

        public ushort SpecialFlag { get; set; }
    }
}
