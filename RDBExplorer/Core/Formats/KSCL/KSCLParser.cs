using RDBExplorer.Utils;
using System.Runtime.InteropServices;
using System.Text;
using static RDBExplorer.Core.Formats.KSCL.KSCLFile;

namespace RDBExplorer.Core.Formats.KSCL
{
    public class KSCLParser
    {
        private static readonly int HeaderSize = Marshal.SizeOf<KSCLHeader>();
        private static readonly int SectionHeaderSize = Marshal.SizeOf<SectionHeader>();
        private static readonly int SubTableHeaderSize = Marshal.SizeOf<SubTableHeader>();
        private static readonly int TextureDictEntrySize = Marshal.SizeOf<TextureDictEntry>();
        private static readonly int PaneBaseHeaderSize = Marshal.SizeOf<PaneBaseHeader>();
        private static readonly int AnimBindingDictEntrySize = Marshal.SizeOf<AnimBindingDictEntry>();
        private static readonly int GroupDictEntrySize = Marshal.SizeOf<GroupDictEntry>();
        private static readonly int AnimTagDictEntrySize = Marshal.SizeOf<AnimTagDictEntry>();
        private static readonly int FCurveDictEntrySize = Marshal.SizeOf<FCurveDictEntry>();
        private static readonly int FCurveKeyRawSize = Marshal.SizeOf<FCurveKeyRaw>();

        public KSCLFile GetKSCLFile { get; set; } = new KSCLFile();

        public void Parse(byte[] data)
        {
            if (data == null || data.Length < HeaderSize)
                throw new InvalidDataException($"KSCL data is too short ({data?.Length ?? 0} bytes).");

            using var ms = new MemoryStream(data);
            using var reader = new BinaryReader(ms);

            var kscl = new KSCLFile();
            kscl.Header = reader.ReadStruct<KSCLHeader>();

            char[] magicArray = kscl.Header.Magic.Reverse().ToArray();
            string magicStr = new string(magicArray);
            if (magicStr != "KSCL")
                throw new InvalidDataException($"Not a KSCL file. Found: {magicStr}");

            kscl.Version = new string(kscl.Header.Version).TrimEnd('\0');

            for (int i = 0; i < kscl.Header.SectionCount; i++)
            {
                long sectionStart = ms.Position;
                if (sectionStart + SectionHeaderSize > ms.Length)
                    break;

                var secHeader = reader.ReadStruct<SectionHeader>();
                var section = new Section
                {
                    Info = secHeader,
                    Offset = sectionStart
                };

                if (secHeader.DictionarySize > 0 && ms.Position + secHeader.DictionarySize <= ms.Length)
                    section.DictionaryData = reader.ReadBytes((int)secHeader.DictionarySize);

                if (secHeader.SecionTableSize > 0 && ms.Position + secHeader.SecionTableSize <= ms.Length)
                    section.SectionData = reader.ReadBytes((int)secHeader.SecionTableSize);

                if (section.SectionData.Length > 0)
                    section.SubTables = ParseSubTables(section.SectionData);

                ParseSectionContent(kscl, section);
                kscl.Sections.Add(section);

                long nextSectionPos = sectionStart + secHeader.TotalSize;
                if (secHeader.TotalSize >= SectionHeaderSize && nextSectionPos <= ms.Length)
                    ms.Position = nextSectionPos;
            }

            ResolveCrossReferences(kscl);
            GetKSCLFile = kscl;
        }

        private static List<SubTable> ParseSubTables(byte[] tableData)
        {
            var result = new List<SubTable>();
            using var ms = new MemoryStream(tableData);
            using var reader = new BinaryReader(ms);

            while (ms.Position + SubTableHeaderSize <= ms.Length)
            {
                long tableStart = ms.Position;
                var header = reader.ReadStruct<SubTableHeader>();

                if (header.TotalSize < SubTableHeaderSize || tableStart + header.TotalSize > ms.Length)
                    break;

                long tableEnd = tableStart + header.TotalSize;
                long offsetsEnd = tableStart + SubTableHeaderSize + (long)header.ItemCount * sizeof(uint);
                if (offsetsEnd > tableEnd)
                    break;

                var subTable = new SubTable
                {
                    TypeId = header.TypeId,
                    ItemCount = header.ItemCount,
                    TotalSize = header.TotalSize
                };

                uint[] relOffsets = new uint[header.ItemCount];
                for (int i = 0; i < header.ItemCount; i++)
                {
                    relOffsets[i] = reader.ReadUInt32();
                }

                long dataBase = ms.Position;
                bool allStrings = header.ItemCount > 0;
                var strings = new List<string>((int)header.ItemCount);

                for (int i = 0; i < header.ItemCount; i++)
                {
                    long absStart = dataBase + relOffsets[i];
                    long absEnd = (i + 1 < header.ItemCount)
                        ? dataBase + relOffsets[i + 1]
                        : tableEnd;

                    if (absStart < dataBase || absEnd < absStart || absEnd > tableEnd)
                    {
                        allStrings = false;
                        break;
                    }

                    ms.Position = absStart;
                    byte[] itemBytes = reader.ReadBytes((int)(absEnd - absStart));
                    subTable.RawItems.Add(itemBytes);

                    if (allStrings)
                    {
                        if (TryReadLengthPrefixedAscii(itemBytes, out string? s))
                            strings.Add(s!);
                        else
                            allStrings = false;
                    }
                }

                if (allStrings && strings.Count == header.ItemCount)
                    subTable.Strings = strings;

                result.Add(subTable);
                ms.Position = tableEnd;
            }

            return result;
        }

        private static bool TryReadLengthPrefixedAscii(byte[] item, out string? value)
        {
            value = null;
            if (item.Length < sizeof(uint))
                return false;

            using var ms = new MemoryStream(item);
            using var reader = new BinaryReader(ms);

            uint len = reader.ReadUInt32();
            if (len == 0 || sizeof(uint) + len != item.Length)
                return false;

            byte[] textBytes = reader.ReadBytes((int)len);
            for (int i = 0; i < textBytes.Length; i++)
            {
                if (textBytes[i] < 0x20 || textBytes[i] > 0x7E)
                    return false;
            }

            value = Encoding.ASCII.GetString(textBytes);
            return true;
        }

        private static SubTable? FindSubTable(Section section, uint typeId)
        {
            return section.SubTables.FirstOrDefault(t => t.TypeId == typeId);
        }

        private static string GetString(SubTable? table, int index)
        {
            if (table?.Strings == null || index < 0 || index >= table.Strings.Count)
                return string.Empty;
            return table.Strings[index];
        }

        private static void ParseSectionContent(KSCLFile kscl, Section section)
        {
            switch (section.Info.TypeId)
            {
                case SectionType.TextureStage:
                    ParseTextures(kscl, section);
                    break;
                case SectionType.Pane:
                    ParsePanes(kscl, section);
                    break;
                case SectionType.Group:
                    ParseAnimBindings(kscl, section);
                    break;
                case SectionType.ViewInfo:
                    ParseGroups(kscl, section);
                    break;
                case SectionType.TextureStageDict:
                    ParseAnimTags(kscl, section);
                    break;
                case SectionType.Canvas:
                    ParseCanvas(kscl, section);
                    break;
                case SectionType.AnimTag:
                    ParseFCurves(kscl, section);
                    break;
            }
        }

        private static void ParseTextures(KSCLFile kscl, Section section)
        {
            int count = section.Info.ItemCount;
            if (count <= 0 || section.DictionaryData.Length < count * TextureDictEntrySize)
                return;

            var nameTable = FindSubTable(section, 0);
            using var ms = new MemoryStream(section.DictionaryData);
            using var reader = new BinaryReader(ms);

            for (int i = 0; i < count; i++)
            {
                var entry = reader.ReadStruct<TextureDictEntry>();
                kscl.Textures.Add(new TextureEntry
                {
                    Id = entry.Id,
                    NameIndex = entry.NameIndex,
                    Unknown = entry.Unknown,
                    Name = GetString(nameTable, entry.NameIndex)
                });
            }
        }

        private static void ParsePanes(KSCLFile kscl, Section section)
        {
            int count = section.Info.ItemCount;
            if (count <= 0 || section.DictionaryData.Length == 0)
                return;

            var nameTable = FindSubTable(section, 1);
            var texRefTable = FindSubTable(section, 4);
            var extraTable = FindSubTable(section, 5);

            using var ms = new MemoryStream(section.DictionaryData);
            using var reader = new BinaryReader(ms);

            for (int i = 0; i < count; i++)
            {
                long recordStart = ms.Position;
                if (recordStart + PaneBaseHeaderSize > ms.Length)
                    break;

                var h = reader.ReadStruct<PaneBaseHeader>();
                int recordSize = h.DrawableType switch
                {
                    0 => 88,
                    1 => 160,
                    2 => 268,
                    _ => -1
                };
                if (recordSize < 0 || recordStart + recordSize > ms.Length)
                    break;

                bool isDrawable = h.DrawableType == 1;

                var pane = new PaneEntry
                {
                    Id = h.Id,
                    NameIndex = h.NameIndex,
                    Name = GetString(nameTable, h.NameIndex),
                    Type = h.Type,
                    Position = new Vec3(h.PosX, h.PosY, h.PosZ),
                    Rotation = new Vec3(h.RotX, h.RotY, h.RotZ),
                    Scale = new Vec3(h.ScaleX, h.ScaleY, h.ScaleZ),
                    Width = h.Width,
                    Height = h.Height,
                    Flags = h.Flags,
                    ParentIndex = h.ParentIndex,
                    KindFlags = h.KindFlags,
                    ChildCount = h.ChildCount,
                    DrawableType = h.DrawableType,
                    Unknown3A = h.Unknown3A,
                    IsDrawable = isDrawable
                };

                if (h.DrawableType == 1)
                {
                    ms.Position = recordStart + 0x54;
                    pane.NodeFlags = reader.ReadUInt32();
                    pane.Alpha = reader.ReadSingle();
                    pane.UnknownTail = reader.ReadUInt32();

                    ms.Position = recordStart + 0x70;
                    ushort shapeIndex = reader.ReadUInt16();
                    pane.ShapeIndex = shapeIndex;

                    if (texRefTable != null && shapeIndex < texRefTable.RawItems.Count)
                    {
                        byte[] texItem = texRefTable.RawItems[shapeIndex];
                        if (texItem.Length >= 12)
                        {
                            using var texMs = new MemoryStream(texItem);
                            using var texReader = new BinaryReader(texMs);
                            texMs.Position = 8;
                            pane.TextureIndex = texReader.ReadUInt32();
                        }
                    }

                    if (extraTable != null && shapeIndex < extraTable.RawItems.Count)
                    {
                        byte[] extraItem = extraTable.RawItems[shapeIndex];
                        if (extraItem.Length >= sizeof(uint))
                        {
                            using var extraMs = new MemoryStream(extraItem);
                            using var extraReader = new BinaryReader(extraMs);
                            uint len = extraReader.ReadUInt32();
                            int floatCount = (int)Math.Min(len / sizeof(float), (extraItem.Length - sizeof(uint)) / sizeof(float));
                            pane.ExtraFloats = new float[floatCount];
                            for (int f = 0; f < floatCount; f++)
                                pane.ExtraFloats[f] = extraReader.ReadSingle();
                        }
                    }
                }
                else
                {
                    ms.Position = recordStart + 0x44;
                    pane.NodeFlags = reader.ReadUInt32();
                    pane.Alpha = reader.ReadSingle();
                    pane.UnknownTail = reader.ReadUInt32();
                }

                kscl.Panes.Add(pane);
                ms.Position = recordStart + recordSize;
            }
        }

        private static void ParseAnimBindings(KSCLFile kscl, Section section)
        {
            int count = section.Info.ItemCount;
            if (count <= 0 || section.DictionaryData.Length < count * AnimBindingDictEntrySize)
                return;

            using var ms = new MemoryStream(section.DictionaryData);
            using var reader = new BinaryReader(ms);

            for (int i = 0; i < count; i++)
            {
                var entry = reader.ReadStruct<AnimBindingDictEntry>();
                kscl.AnimBindings.Add(new AnimBindingEntry
                {
                    CurveIndex = entry.CurveIndex,
                    PaneIndex = entry.PaneIndex,
                    PropertyId = entry.PropertyId,
                    Unknown = entry.Unknown
                });
            }
        }

        private static void ParseGroups(KSCLFile kscl, Section section)
        {
            int count = section.Info.ItemCount;
            if (count <= 0 || section.DictionaryData.Length < count * GroupDictEntrySize)
                return;

            var nameTable = FindSubTable(section, 7);
            var membersTable = FindSubTable(section, 8);

            using var ms = new MemoryStream(section.DictionaryData);
            using var reader = new BinaryReader(ms);

            for (int i = 0; i < count; i++)
            {
                var entry = reader.ReadStruct<GroupDictEntry>();
                var group = new GroupEntry
                {
                    Id = entry.Id,
                    NameIndex = entry.NameIndex,
                    Name = GetString(nameTable, entry.NameIndex)
                };

                if (membersTable != null && i < membersTable.RawItems.Count)
                {
                    byte[] raw = membersTable.RawItems[i];
                    if (raw.Length >= sizeof(uint))
                    {
                        using var memMs = new MemoryStream(raw);
                        using var memReader = new BinaryReader(memMs);
                        uint byteLen = memReader.ReadUInt32();
                        int entryCount = (int)Math.Min(byteLen / sizeof(ushort), (raw.Length - sizeof(uint)) / sizeof(ushort));
                        for (int m = 0; m < entryCount; m++)
                            group.PaneIndices.Add(memReader.ReadUInt16());
                    }
                }

                kscl.Groups.Add(group);
            }
        }

        private static void ParseAnimTags(KSCLFile kscl, Section section)
        {
            int count = section.Info.ItemCount;
            if (count <= 0 || section.DictionaryData.Length < count * AnimTagDictEntrySize)
                return;

            var nameTable = FindSubTable(section, 9);
            var subFlagTable = FindSubTable(section, 10);

            using var ms = new MemoryStream(section.DictionaryData);
            using var reader = new BinaryReader(ms);

            for (int i = 0; i < count; i++)
            {
                var entry = reader.ReadStruct<AnimTagDictEntry>();

                ushort? subFlag = null;
                if (subFlagTable != null && i < subFlagTable.RawItems.Count)
                {
                    byte[] raw = subFlagTable.RawItems[i];
                    if (raw.Length >= 6)
                    {
                        using var flagMs = new MemoryStream(raw);
                        using var flagReader = new BinaryReader(flagMs);
                        flagMs.Position = 4;
                        subFlag = flagReader.ReadUInt16();
                    }
                }

                kscl.AnimTags.Add(new AnimTagEntry
                {
                    Id = entry.Id,
                    NameIndex = entry.NameIndex,
                    Name = GetString(nameTable, entry.NameIndex),
                    Unknown04 = entry.Unknown04,
                    StartFrame = entry.StartFrame,
                    EndFrame = entry.EndFrame,
                    Unknown0C = entry.Unknown0C,
                    Index = entry.Index,
                    LoopFlag = entry.LoopFlag,
                    SubFlag = subFlag
                });
            }
        }

        private static void ParseCanvas(KSCLFile kscl, Section section)
        {
            if (section.DictionaryData.Length < 0x40)
                return;

            using var ms = new MemoryStream(section.DictionaryData);
            using var reader = new BinaryReader(ms);
            ms.Position = 0x38;

            kscl.Canvas = new CanvasInfo
            {
                Width = reader.ReadUInt32(),
                Height = reader.ReadUInt32()
            };
        }

        private static void ParseFCurves(KSCLFile kscl, Section section)
        {
            int count = section.Info.ItemCount;
            if (count <= 0 || section.DictionaryData.Length < count * FCurveDictEntrySize)
                return;

            var keyTable = FindSubTable(section, 3);

            using var ms = new MemoryStream(section.DictionaryData);
            using var reader = new BinaryReader(ms);

            for (int i = 0; i < count; i++)
            {
                var entry = reader.ReadStruct<FCurveDictEntry>();
                var curve = new FCurveEntry
                {
                    Index = entry.Index,
                    Flags = entry.Flags,
                    Scale = entry.Scale,
                    MinValue = entry.MinValue,
                    MaxValue = entry.MaxValue
                };

                if (keyTable != null && i < keyTable.RawItems.Count)
                {
                    byte[] raw = keyTable.RawItems[i];
                    if (raw.Length >= sizeof(uint))
                    {
                        using var keyMs = new MemoryStream(raw);
                        using var keyReader = new BinaryReader(keyMs);
                        uint byteLen = keyReader.ReadUInt32();
                        int keyCount = (int)Math.Min(byteLen / FCurveKeyRawSize, (raw.Length - sizeof(uint)) / FCurveKeyRawSize);

                        for (int k = 0; k < keyCount; k++)
                        {
                            var rawKey = keyReader.ReadStruct<FCurveKeyRaw>();
                            curve.Keys.Add(new FCurveKey
                            {
                                Time = rawKey.Time,
                                Value = rawKey.Value,
                                InTangent = rawKey.InTangent,
                                OutTangent = rawKey.OutTangent,
                                Param4 = rawKey.Param4,
                                Param5 = rawKey.Param5,
                                Param6 = rawKey.Param6,
                                Param7 = rawKey.Param7
                            });
                        }
                    }
                }

                kscl.FCurves.Add(curve);
            }
        }

        private static void ResolveCrossReferences(KSCLFile kscl)
        {
            foreach (var pane in kscl.Panes)
            {
                if (pane.TextureIndex.HasValue && pane.TextureIndex.Value < kscl.Textures.Count)
                    pane.TextureName = kscl.Textures[(int)pane.TextureIndex.Value].Name;
            }

            foreach (var binding in kscl.AnimBindings)
            {
                if (binding.PaneIndex < kscl.Panes.Count)
                    binding.PaneName = kscl.Panes[binding.PaneIndex].Name;
            }
        }
    }
}
