using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RDBExplorer.Core.Models
{
    // 56 bytes size
    public struct KRDIHeader
    {
        public string Magic;
        public string Version;
        public long AllBlockSize;
        public long CompressedSize;
        public long UncompressedSize;
        public int PropertySize;
        public uint HashName;
        public uint HashType;
        public RDBResourceInfo Flags;
        public uint ResourceId;
        public int PropertiesCount;

    }
}
