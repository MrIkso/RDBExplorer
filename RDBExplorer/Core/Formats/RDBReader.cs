using RDBExplorer.Core.Formats.ObjectDatabaseFile;
using RDBExplorer.Core.Models;
using RDBExplorer.Utils;
using System.Text;

namespace RDBExplorer.Core.Formats
{
    public class RDBReader
    {
        private RDBHeader _RDBHeader;
        private List<RdxEntry> rdxEntries;

        public List<RDBEntry> Read(string filePath)
        {
            string workDir = Path.GetDirectoryName(filePath);
            string fileName = Path.GetFileNameWithoutExtension(filePath);
            string rdxFile = Path.Combine(workDir, string.Format("{0}.rdx", fileName));
            Console.WriteLine(rdxFile);

            RDXReader rDXReader = new RDXReader(rdxFile);
            rdxEntries = rDXReader.RdxEntries;

            var entries = new List<RDBEntry>();

            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read))
            using (var reader = new BinaryReader(fs))
            {
                var headerMagic = Encoding.ASCII.GetString(reader.ReadBytes(4));
                if (headerMagic != "_DRK")
                    throw new Exception("Not a valid RDB file");

                int version = reader.ReadInt32();
                int headerSize = reader.ReadInt32();
                int systemId = reader.ReadInt32();
                int fileCount = reader.ReadInt32();
                uint databaseId = reader.ReadUInt32();
                int pathLen = Math.Max(0, headerSize - 24);
                string folderPath = pathLen > 0
                    ? Encoding.ASCII.GetString(reader.ReadBytes(pathLen)).TrimEnd('\0')
                    : string.Empty;

                _RDBHeader = new RDBHeader
                {
                    KTGLHeader = new KTGLHeader
                    {
                        Magic = headerMagic,
                        Version = version,
                        HeaderSize = headerSize
                    },

                    SystemId = (KoeiPlatform)systemId,
                    FileCount = fileCount,
                    DatabaseId = databaseId,
                    FolderPath = folderPath
                };

                fs.Position = _RDBHeader.KTGLHeader.HeaderSize;

                for (int i = 0; i < _RDBHeader.FileCount; i++)
                {


                    long entryStartPos = fs.Position;
                    // Console.WriteLine($"RDBEntry start pos 0x{entryStartPos:X}");
                    var entry = new RDBEntry
                    {
                        EntryOffsetInRDB = entryStartPos,
                        KTGLHeader = new KTGLHeader
                        {
                            Magic = Encoding.ASCII.GetString(reader.ReadBytes(4)),
                            Version = reader.ReadInt32(),
                            HeaderSize = reader.ReadInt32()
                        },
                        SystemId = reader.ReadUInt32(),
                        LinkParamSize = reader.ReadInt64(),
                        FileSize = reader.ReadInt64(),
                        PropertySize = reader.ReadUInt32(),
                        FileKtid = reader.ReadUInt32(),
                        TypeInfoKtid = reader.ReadUInt32(),
                        Flags = new RDBResourceInfo { RawValue = reader.ReadUInt32() },
                        ResourceId = reader.ReadInt32(),
                        PropertiesCount = reader.ReadInt32(),
                    };

                    entry.Properties = new KidsOdbColumn[entry.PropertiesCount];

                    for (int c = 0; c < entry.PropertiesCount; c++)
                    {
                        entry.Properties[c] = new KidsOdbColumn
                        {
                            Type = (OBJDBPropertyType)(reader.ReadInt32() & 0x0F),
                            RowCount = reader.ReadUInt32() & 0xFFFFFFu,
                            PropertyKTID = reader.ReadUInt32()
                        };
                    }

                    foreach (var col in entry.Properties)
                    {
                        for (int r = 0; r < col.RowCount; r++)
                        {
                            col.Values.Add(KidsObjDbParser.ReadValue(reader, col.Type));
                        }
                    }

                   // Console.WriteLine($"Curretn position: 0x{fs.Position:X}");
                    entry.LocationOffsetInRDB = fs.Position;
                    int metadataSize = (int)entry.LinkParamSize;
                    ParseLocation(reader, entry, metadataSize);

                    entries.Add(entry);


                    // allign by 4 byte
                    while (fs.Position % 4 != 0)
                    {
                        fs.ReadByte();
                    }
                }
            }
            return entries;
        }

        private void ParseLocation(BinaryReader reader, RDBEntry entry, int metadataSize)
        {
            if (metadataSize == 0)
            {
                Console.WriteLine("skip parse location");
                return;
            }

            if (metadataSize < 5)
            {
                reader.ReadBytes(metadataSize);
                return;
            }

            byte firstByte = reader.ReadByte();

            // Binary RDX address format
            if (firstByte == 0x01)
            {
                int addressSize = metadataSize - 5;
                int addressBytes = addressSize >> 1;

                entry.Location.IndexFlags = (RDXFlags)reader.ReadByte();
                entry.Location.Offset = reader.ReadVariableUInt(addressBytes);
                entry.Location.SizeInContainer = reader.ReadVariableUInt(addressBytes);
                entry.Location.FDataId = reader.ReadUInt16();
                entry.Location.IndexUnknown = reader.ReadByte();
           
                ResolveContainerPath(entry);
            }
            else
            {
                // Text address format fallback (offset@length#bin&sub?path)
                byte[] rest = reader.ReadBytes(metadataSize - 1);
                byte[] full = new byte[metadataSize];
                full[0] = firstByte;
                Buffer.BlockCopy(rest, 0, full, 1, rest.Length);
                entry.Location.ContainerPath = Encoding.UTF8.GetString(full).TrimEnd('\0');
            }
        }

        private void ResolveContainerPath(RDBEntry entry)
        {
            // G1S - shader file type
           /* if (entry.TypeInfoKtid == 0x7BCD279F)
            {
                if (ShaderPathResolver.TryFormatShaderPath(_RDBHeader, entry, out var shaderPath))
                {
                    entry.Location.ContainerPath = shaderPath;
                    return;
                }
            }*/

            string hexId = entry.FileKtid.ToString("X8").ToLower();

            if (entry.IsExternal)
            {
                string folderPrefix = (entry.FileKtid & 0xFF).ToString("X2").ToLower();
                entry.Location.ContainerPath = $"{_RDBHeader.FolderPath}{folderPrefix}/0x{hexId}.file";
                return;
            }

            if (entry.Location.HasValidRdxIndex)
            {
                var rdxMatch = rdxEntries.FirstOrDefault(x => x.Index == entry.Location.FDataId);
                string containerHash = rdxMatch.FileId.ToString("X8").ToLower();
                entry.Location.ContainerPath = $"0x{containerHash}.fdata";
            }
        }
    }
}
