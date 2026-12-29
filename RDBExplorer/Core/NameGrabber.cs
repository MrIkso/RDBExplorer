using RDBExplorer.Core.Formats.ObjectDatabaseFile;
using RDBExplorer.Core.Models;
using CsvHelper;
using CsvHelper.Configuration;
using RDBExplorer.Utils;
using System.Globalization;
using System.Text;

namespace RDBExplorer.Core
{
    internal class NameGrabber
    {
        private readonly HashSet<uint> _archiveFileHashes;

        public Dictionary<uint, string> GrabbedNames = new Dictionary<uint, string>();

        public NameGrabber(IEnumerable<uint> archiveFileHashes)
        {
            _archiveFileHashes = archiveFileHashes.ToHashSet();
        }

        public void Load(byte[] data, uint hashName, KTFileType fileType, bool isGrabMagic)
        {
            if (data == null || data.Length < 16)
                return;

            if (fileType == KTFileType.ObjectDatabaseFile && !isGrabMagic)
            {
                ParseDatabase(data);
            }
            else
            {
                using (var ms = new MemoryStream(data))
                {
                    Load(ms, hashName, isGrabMagic);
                }
            }
        }

        public void Load(Stream stream, uint hashName, bool isGrabMagic)
        {
            using (var br = new BinaryReader(stream, Encoding.ASCII, leaveOpen: true))
            {
                Read(br, hashName, isGrabMagic);
            }
        }

        private void ParseDatabase(byte[] databaseData)
        {
            KidsObjDbParser objDbParser = new KidsObjDbParser();
            objDbParser.Load(databaseData);

            KidsOdbObjectFile objectFile = objDbParser.KidsOdbObjectFile;

            foreach (var obj in objectFile.Objects)
            {
                foreach (var col in obj.Columns)
                {
                    if (string.IsNullOrEmpty(col.PropertyName) || !col.PropertyName.Contains("NameArray"))
                        continue;

                    if (col.Type == OBJDBPropertyType.Byte)
                    {
                        byte[] bytes = col.Values.Cast<byte>().ToArray();
                        if (bytes.Length > 0)
                        {
                            string raw = Encoding.UTF8.GetString(bytes).TrimEnd('\0');
                            string[] splitStrings = raw.Replace("\0", ",").Split(",");
                            for (int i = 0; i < splitStrings.Length; i++)
                            {
                                string name = splitStrings[i];
                                // Generate the hash by proprety type

                                // it screen layout bindings
                                if (col.PropertyName == "ScreenLayoutNameArray")
                                {
                                    string[] binds_ext = new string[] { ".g1t", ".texinfo", ".kscl" }; 
                                    for (int j = 0; j < binds_ext.Length; j++)
                                    {
                                        string newName = name + binds_ext[j];
                                        AddIfPresentInArchive(newName);
                                    }
                                    
                                }
                                // it model bindgs
                                else if (col.PropertyName == "CharacterNameArray")
                                {
                                    string[] binds_ext = new string[] { ".g1m", ".mtl", ".ktid", ".grp", ".oid", ".swg", ".rigbin", ".oidex", ".g1a", ".g1e", ".g1s"};
                                    for (int j = 0; j < binds_ext.Length; j++)
                                    {
                                        string newName = name + binds_ext[j];
                                        AddIfPresentInArchive(newName);
                                    }
                                }
                             
                            }
                        }
                    }
                }
            }
        }

        private void AddIfPresentInArchive(string fileName)
        {
            uint hash = KTGLHasher.HashFile(fileName);
            if (_archiveFileHashes.Contains(hash))
            {
                GrabbedNames.TryAdd(hash, fileName);
            }
        }

        private void Read(BinaryReader br, uint hashName, bool isGrabMagic)
        {
            long startPos = br.BaseStream.Position;
            uint magicNum = br.ReadUInt32();

            if (isGrabMagic)
            {
                string magicName = new string(new char[] {
                    (char)(magicNum & 0xFF),         // 'I' (0x49)
                    (char)((magicNum >> 8) & 0xFF),  // 'D' (0x44)
                    (char)((magicNum >> 16) & 0xFF), // 'R' (0x52)
                    (char)((magicNum >> 24) & 0xFF)  // 'K' (0x4B)
                });
                GrabbedNames[hashName] = magicName;
            }
            else
            {
                uint version = br.ReadUInt32();
                uint size = br.ReadUInt32();
                int stringLength = br.ReadInt32();

                if (stringLength > 0 && stringLength < 1024 && br.BaseStream.Position + stringLength <= br.BaseStream.Length)
                {
                    string internalPath = Encoding.ASCII.GetString(br.ReadBytes(stringLength)).TrimEnd('\0');

                    if (!string.IsNullOrWhiteSpace(internalPath))
                    {
                        GrabbedNames[hashName] = internalPath;
                    }
                }
            }
        }


        public void SaveToFile(string path)
        {
            var config = new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                ShouldQuote = _ => true
            };

            using (var writer = new StreamWriter(path, false, Encoding.UTF8))
            using (var csv = new CsvWriter(writer, config))
            {
                csv.WriteField("Hash");
                csv.WriteField("InternalName");
                csv.NextRecord();

                foreach (var kvp in GrabbedNames)
                {
                    csv.WriteField($"0x{kvp.Key:X8}");
                    csv.WriteField(kvp.Value);
                    csv.NextRecord();
                }
            }
        }
    }
}
