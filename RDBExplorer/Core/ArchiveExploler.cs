using RDBExplorer.Core.Formats;
using RDBExplorer.Core.Formats.ObjectDatabaseFile;
using RDBExplorer.Core.Models;
using RDBExplorer.Services;
using RDBExplorer.Utils;
using System.Text;

namespace RDBExplorer.Core
{
    public class ArchiveExploler
    {

        public struct WorkerStatus
        {
            public bool IsSuccessed { get; set; }
            public string ErrorMessage { get; set; }

            public WorkerStatus(bool status)
            {
                IsSuccessed = status;
            }

            public WorkerStatus(bool status, string message)
            {
                IsSuccessed = status;
                ErrorMessage = message;
            }
        }

        public List<RDBEntry> RDBEntries { get; private set; }
        private Dictionary<uint, RDBEntry> _ktidCache = new();

        private string _workDir;

        public void Browse(string rdbFilePath)
        {
            if (!File.Exists(rdbFilePath))
            {
                return;
            }
            _workDir = Path.GetDirectoryName(rdbFilePath);
            var rdb = new RDBReader();
            RDBEntries = rdb.Read(rdbFilePath);
            _ktidCache = RDBEntries.GroupBy(e => e.FileKtid).ToDictionary(g => g.Key, g => g.First());
        }

        public byte[]? GetEntryData(RDBEntry entry)
        {
            string countainerPath = Path.Combine(_workDir, entry.Location.ContainerPath);
            if (!File.Exists(countainerPath))
            {
                return null;
                //throw new FileNotFoundException($"Container not found: {countainerPath}");
            }

            using (var fsInput = new FileStream(countainerPath, FileMode.Open, FileAccess.Read))
            using (var reader = new BinaryReader(fsInput))
            {
                fsInput.Position = entry.IsExternal ? 0L : (long)entry.Location.Offset;

                KRDIEntry kRDIEntry = ReadKRDIContainer(reader);
                return CompressUtils.DecompressRdbResource(reader, kRDIEntry.Header.Flags.StorageType, kRDIEntry.Header.UncompressedSize);
            }
        }

        private KRDIEntry ReadKRDIContainer(BinaryReader reader)
        {
            KRDIEntry kRDIEntry = new KRDIEntry();

            KRDIHeader kRDIHeader = new KRDIHeader();
            string magic = Encoding.ASCII.GetString(reader.ReadBytes(4));
            if (magic != "IDRK")
            {
                throw new Exception($"Expected IDRK magic, got {magic}");
            }

            kRDIHeader.Magic = magic;
            kRDIHeader.Version = Encoding.ASCII.GetString(reader.ReadBytes(4));
            kRDIHeader.AllBlockSize = reader.ReadInt64();
            kRDIHeader.CompressedSize = reader.ReadInt64();
            kRDIHeader.UncompressedSize = reader.ReadInt64();
            kRDIHeader.PropertySize = reader.ReadInt32();
            kRDIHeader.HashName = reader.ReadInt32();
            kRDIHeader.HashType = reader.ReadInt32();
            kRDIHeader.Flags = new RDBResourceInfo { RawValue = reader.ReadUInt32() };
            kRDIHeader.ResourceId = reader.ReadUInt32();
            kRDIHeader.PropertiesCount = reader.ReadInt32();

            kRDIEntry.Header = kRDIHeader;

            if (kRDIHeader.PropertiesCount > 0)
            {
                kRDIEntry.Properties = new KidsOdbColumn[kRDIHeader.PropertiesCount];

                for (int c = 0; c < kRDIHeader.PropertiesCount; c++)
                {
                    kRDIEntry.Properties[c] = new KidsOdbColumn
                    {
                        Type = (OBJDBPropertyType)reader.ReadInt32(),
                        RowCount = reader.ReadUInt32(),
                        PropertyKTID = reader.ReadUInt32()
                    };
                }

                foreach (var col in kRDIEntry.Properties)
                {
                    for (int r = 0; r < col.RowCount; r++)
                    {
                        col.Values.Add(KidsObjDbParser.ReadValue(reader, col.Type));
                    }
                }
            }
            return kRDIEntry;
        }

        public WorkerStatus Extract(RDBEntry entry, string outputFolder, bool withName)
        {
            try
            {
                byte[]? data = GetEntryData(entry);

                if (data == null)
                {
                    return new WorkerStatus(false, "Failed to get entry data");
                }

                string fileName = string.Empty;
                if (withName)
                {
                    fileName = entry.Name ?? $"0x{entry.FileKtid:X8}{TypeIDHelper.GetExtension(entry.TypeInfoKtid)}";
                }
                else
                {
                    fileName = $"0x{entry.FileKtid:X8}{TypeIDHelper.GetExtension(entry.TypeInfoKtid)}";
                }
                string outPath = Path.Combine(outputFolder, fileName);
                string directory = Path.GetDirectoryName(outPath);

                if (!Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllBytes(outPath, data);

                Console.WriteLine($"[Done] Extracted: {fileName}");
                return new WorkerStatus(true);
            }
            catch (Exception ex)
            {
                return new WorkerStatus(false, ex.Message);
            }
        }

        public WorkerStatus InjectData(RDBEntry entry, byte[] modData, string rdbFilePath)
        {
            try
            {
                string containerPath = Path.Combine(_workDir, entry.Location.ContainerPath);
                if (!File.Exists(containerPath))
                {
                    return new WorkerStatus(false, "Container not found");
                }

                KRDIEntry originalContainer;

                using (var fsRead = new FileStream(containerPath, FileMode.Open, FileAccess.Read))
                using (var reader = new BinaryReader(fsRead))
                {
                    fsRead.Position = (long)entry.Location.Offset;
                    originalContainer = ReadKRDIContainer(reader);
                }

                byte[] fullModdedBlock = CreateModifiedIDRK(originalContainer, modData);

                long newOffset;
                using (var fsAppend = new FileStream(containerPath, FileMode.Append, FileAccess.Write))
                {
                    long padding = (16 - (fsAppend.Position % 16)) % 16;
                    for (int i = 0; i < padding; i++)
                    {
                        fsAppend.WriteByte(0);
                    }

                    newOffset = fsAppend.Position;
                    fsAppend.Write(fullModdedBlock, 0, fullModdedBlock.Length);
                }

                entry.Location.Offset = (ulong)newOffset;
                entry.Location.SizeInContainer = (uint)fullModdedBlock.Length;
                entry.FileSize = modData.Length;

                UpdateRDBFile(rdbFilePath, entry);

                Console.WriteLine($"[Success] Injected 0x{entry.FileKtid:X8} with original metadata.");
                // update rdb enrty in gloal list

                return new WorkerStatus(true);
            }
            catch (Exception ex)
            {
                return new WorkerStatus(false, ex.Message);
            }
        }

        private byte[] CreateModifiedIDRK(KRDIEntry original, byte[] modData)
        {
            using (var ms = new MemoryStream())
            using (var writer = new BinaryWriter(ms))
            {
                RDBResourceInfo updatedFlags = original.Header.Flags;
                updatedFlags.StorageType = RDBStorageFlags.CompressionNone;

                int propertiesCount = original.Properties?.Length ?? 0;
                byte[] propertyValuesData = Array.Empty<byte>();

                if (propertiesCount > 0 && original.Properties != null)
                {
                    using (var valuesMs = new MemoryStream())
                    using (var valuesWriter = new BinaryWriter(valuesMs))
                    {
                        foreach (var col in original.Properties)
                        {
                            for (int r = 0; r < col.RowCount; r++)
                            {
                                KidsObjDbParser.WriteValue(valuesWriter, col.Type, col.Values[r]);
                            }
                        }
                        propertyValuesData = valuesMs.ToArray();
                    }
                }

                int paramsSize = propertiesCount * 12;
                int propertySize = propertyValuesData.Length;
                long totalBlockSize = 56 + paramsSize + propertySize + modData.Length;

                writer.Write(Encoding.ASCII.GetBytes("IDRK"));
                writer.Write(Encoding.ASCII.GetBytes(original.Header.Version));
                writer.Write(totalBlockSize);
                writer.Write((long)modData.Length);
                writer.Write((long)modData.Length);
                writer.Write(propertySize);
                writer.Write(original.Header.HashName);
                writer.Write(original.Header.HashType);
                writer.Write(updatedFlags.RawValue);
                writer.Write(original.Header.ResourceId);
                writer.Write(propertiesCount);

                if (propertiesCount > 0 && original.Properties != null)
                {
                    foreach (var col in original.Properties)
                    {
                        writer.Write((int)col.Type);
                        writer.Write(col.RowCount);
                        writer.Write(col.PropertyKTID);
                    }
                    writer.Write(propertyValuesData);
                }

                writer.Write(modData);

                return ms.ToArray();
            }
        }

        private void UpdateRDBFile(string rdbPath, RDBEntry entry)
        {
            using (var fsRdb = new FileStream(rdbPath, FileMode.Open, FileAccess.ReadWrite))
            using (var writer = new BinaryWriter(fsRdb))
            {
                // goto file entry position (12 KTGLHeader + 4 SystemId + 8 LinkParamSize = 24)
                long fileSizePos = entry.EntryOffsetInRDB + 24;
                fsRdb.Position = fileSizePos;
                writer.Write((long)entry.FileSize);

               

                // goto metadata location (56-byte fixed header + column headers + column values)
                long metadataPos = entry.LocationOffsetInRDB;
              /*  if (metadataPos <= 0)
                {
                    int propsValuesSize = 0;
                    if (entry.PropertiesCount > 0 && entry.Properties != null)
                    {
                        using (var valuesMs = new MemoryStream())
                        using (var valuesWriter = new BinaryWriter(valuesMs))
                        {
                            foreach (var col in entry.Properties)
                            {
                                for (int r = 0; r < col.RowCount; r++)
                                {
                                    KidsObjDbParser.WriteValue(valuesWriter, col.Type, col.Values[r]);
                                }
                            }
                            propsValuesSize = (int)valuesMs.Length;
                        }
                    }

                    metadataPos = entry.EntryOffsetInRDB + 56 + (entry.PropertiesCount * 12) + propsValuesSize;
                }
*/
                fsRdb.Position = metadataPos;

                int metadataSize = (int)entry.LinkParamSize;
                if (metadataSize >= 5)
                {
                    int addressSize = metadataSize - 5;
                    int addressBytes = addressSize >> 1;

                    writer.Write((byte)0x01);
                    writer.Write((byte)entry.Location.IndexFlags);
                    writer.WriteVariableUInt(entry.Location.Offset, addressBytes);
                    writer.WriteVariableUInt(entry.Location.SizeInContainer, addressBytes);
                    writer.Write((ushort)entry.Location.FDataId);
                    writer.Write(entry.Location.IndexUnknown);
                }
            }
        }

        public RDBEntry? FindEntryByKtId(uint ktid)
        {
            if (_ktidCache.TryGetValue(ktid, out var entry))
            {
                return entry;
            }
            return null;
        }

        public static string MakeName(RDBEntry entry)
        {
            bool withName = SettingsService.Instance.Config.ExportWithNames;
            string fileName = string.Empty;
            if (withName)
            {
                fileName = entry.Name ?? $"0x{entry.FileKtid:X8}{TypeIDHelper.GetExtension(entry.TypeInfoKtid)}";
            }
            else
            {
                fileName = $"0x{entry.FileKtid:X8}{TypeIDHelper.GetExtension(entry.TypeInfoKtid)}";
            }
            return fileName;
        }
    }
}
