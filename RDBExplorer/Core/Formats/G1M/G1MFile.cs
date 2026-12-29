using OpenTK.Mathematics;
using RDBExplorer.Utils;
using System.Text;

namespace RDBExplorer.Core.Formats.G1M
{
    public class G1MData
    {
        private static readonly HashSet<string> EngineKnownSections = new(StringComparer.Ordinal)
        {
            "G1MF", "G1MS", "G1MG", "G1MM", "COLL", "EXTR", "NUNO", "NUNV", "NUNS", "HAIR", "SOFT"
        };

        // Header & diagnostics
        public string FileVersion { get; private set; } = string.Empty;
        public int FileVersionNumber { get; private set; }
        public List<G1MSectionInfo> Sections { get; } = new();
        public List<string> ParseWarnings { get; } = new();

        // G1MS – Skeleton
        public List<G1MBoneInternal> Skeleton = new();
        public ushort[] BoneIDList = Array.Empty<ushort>();
        public Dictionary<int, int> LocalToGlobalBone = new();
        public Dictionary<int, int> GlobalToLocalBone = new();
        public uint UsesInternalBoneset { get; private set; }
        public uint BoneSetCount { get; private set; }
        public bool? IsInternalSkeleton { get; private set; }
        public bool IsUnorderedSkeleton { get; private set; }

        // G1MM – Bind Matrices
        public List<Matrix4> BindMatrices = new();

        // G1MG – Geometry
        public G1MGHeader? GeometryHeader { get; private set; }
        public List<G1MSocketGroup> SocketGroups = new();
        public List<uint> SocketTail = new();
        public List<G1MVertexBufferInternal> VertexBuffers = new();
        public List<G1MIndexBufferInternal> IndexBuffers = new();
        public List<G1MLayoutInternal> Layouts = new();
        public List<G1MSubmeshInternal> Submeshes = new();
        public List<G1MBoneBindSet> BoneBindSets = new();
        public List<List<uint>> BonePalettes = new();
        public List<List<uint>> ResolvedPalettes = new();
        public List<List<uint>> PhysicsPalettes = new();
        public List<G1MMaterialInternal> Materials = new();
        public List<G1MMeshGroupInternal> MeshGroups = new();
        public List<G1MGPropertySet> G1MGProperties = new();
        public Dictionary<G1MGSectionType, byte[]> ExtendedGeometryData = new();

        public Vector3 PositionScale { get; private set; } = Vector3.One;
        public Vector3 PositionBias { get; private set; } = Vector3.Zero;
        public bool IsQuantized = false;

        // Meshlet / quantized geometry (G1MG v0045+, submesh flag 0x4000)
        public List<G1MQuantizationBounds> QuantizationBounds = new();
        public List<uint> MeshletTriangles = new();
        public List<G1MMeshletDescriptor> Meshlets = new();
        public List<uint> MeshletLodOffsets = new();
        public List<G1MMeshletMeta> MeshletMeta = new();
        public bool HasMeshlets => Meshlets.Count > 0 && MeshletTriangles.Count > 0;

        // Cloth sections
        public List<INunoEntry> NunoEntries = new();
        public Dictionary<G1MClothSubsectionType, List<INunoEntry>> NunoEntriesByType = new();
        public Dictionary<G1MClothSubsectionType, List<INunoEntry>> NunvEntriesByType = new();
        public Dictionary<G1MClothSubsectionType, List<INunoEntry>> NunsEntriesByType = new();

        // Auxiliary sections
        public List<G1MCollisionSubsection> CollisionSubsections = new();
        public List<G1MSoftSubsection> SoftSubsections = new();
        public List<G1MHairSubsection> HairSubsections = new();
        public List<byte[]> ExtraSections = new();

        public static G1MData FromFile(string path) => FromBytes(File.ReadAllBytes(path));

        public static G1MData FromBytes(byte[] data)
        {
            var g1m = new G1MData();
            using var reader = new BinaryReader(new MemoryStream(data));
            g1m.Parse(reader);
            return g1m;
        }

        public void Parse(BinaryReader r)
        {
            long streamLen = r.BaseStream.Length;
            if (streamLen < 24)
                throw new InvalidDataException("G1M file is smaller than the minimum 24-byte header.");

            ResourceHeader mainHeader = r.ReadStruct<ResourceHeader>();
            if ((G1MSectionMagic)mainHeader.Magic != G1MSectionMagic.G1M_)
            {
                throw new InvalidDataException($"Invalid magic: 0x{mainHeader.Magic:X8}. Expected G1M_.");
            }

            FileVersion = DecodeVersion(mainHeader.Version);
            FileVersionNumber = ParseVersionNumber(FileVersion);

            uint headerOffset = r.ReadUInt32();
            r.ReadUInt32(); // reserved
            uint chunkCount = r.ReadUInt32();

            long cursor = headerOffset;
            for (int i = 0; i < chunkCount; i++)
            {
                if (cursor < 0 || cursor + 12 > streamLen)
                {
                    ParseWarnings.Add($"Section {i} header extends past end of file.");
                    break;
                }

                r.BaseStream.Position = cursor;
                ResourceHeader secHeader = r.ReadStruct<ResourceHeader>();
                if (secHeader.SectionSize < 12 || cursor + secHeader.SectionSize > streamLen)
                {
                    ParseWarnings.Add($"Section {i} reports invalid size {secHeader.SectionSize}.");
                    break;
                }

                G1MSectionMagic normalizedMagic = (G1MSectionMagic)secHeader.Magic;
                if (normalizedMagic == G1MSectionMagic.NUNO_Reversed)
                    normalizedMagic = G1MSectionMagic.NUNO;

                string magicStr = DecodeMagic(secHeader.Magic);
                if (magicStr == "ONUN")
                    magicStr = "NUNO";

                string versionStr = DecodeVersion(secHeader.Version);
                int versionNum = ParseVersionNumber(versionStr);

                var secInfo = new G1MSectionInfo
                {
                    Index = i,
                    RawMagic = normalizedMagic,
                    Magic = magicStr,
                    RawVersion = secHeader.Version,
                    Version = versionStr,
                    VersionNumber = versionNum,
                    Offset = cursor,
                    Size = secHeader.SectionSize,
                    KnownByEngine = EngineKnownSections.Contains(magicStr)
                };
                Sections.Add(secInfo);

                try
                {
                    long secEnd = cursor + secHeader.SectionSize;
                    switch (normalizedMagic)
                    {
                        case G1MSectionMagic.G1MS:
                            ParseG1MS(r, cursor, secEnd, versionNum);
                            break;
                        case G1MSectionMagic.G1MM:
                            ParseG1MM(r, cursor, secEnd);
                            break;
                        case G1MSectionMagic.G1MG:
                            ParseG1MG(r, cursor, secEnd, secHeader.Version, versionNum);
                            break;
                        case G1MSectionMagic.NUNO:
                            ParseNuno(r, cursor, secEnd, versionNum);
                            break;
                        case G1MSectionMagic.NUNV:
                            ParseNunv(r, cursor, secEnd, versionNum);
                            break;
                        case G1MSectionMagic.NUNS:
                            ParseNuns(r, cursor, secEnd);
                            break;
                        case G1MSectionMagic.COLL:
                            ParseColl(r, cursor, secEnd);
                            break;
                        case G1MSectionMagic.SOFT:
                            ParseSoft(r, cursor, secEnd);
                            break;
                        case G1MSectionMagic.HAIR:
                            ParseHair(r, cursor, secEnd);
                            break;
                        case G1MSectionMagic.EXTR:
                            r.BaseStream.Position = cursor + 12;
                            ExtraSections.Add(r.ReadBytes((int)(secHeader.SectionSize - 12)));
                            break;
                    }
                }
                catch (Exception ex)
                {
                    ParseWarnings.Add($"{magicStr} v{versionStr}: {ex.Message}");
                }

                cursor += secHeader.SectionSize;
            }
        }

        public struct ResourceHeader
        {
            public uint Magic;
            public uint Version;
            public uint SectionSize;
        }

        private static string DecodeMagic(uint raw)
        {
            byte[] b = BitConverter.GetBytes(raw);
            Array.Reverse(b);
            return Encoding.ASCII.GetString(b);
        }

        private static string DecodeVersion(uint raw)
        {
            byte[] b = BitConverter.GetBytes(raw);
            Array.Reverse(b);
            string rev = Encoding.ASCII.GetString(b);
            if (rev.Length == 4 && rev.All(char.IsDigit))
                return rev;
            Array.Reverse(b);
            return Encoding.ASCII.GetString(b);
        }

        private static int ParseVersionNumber(string version)
            => int.TryParse(version, out int v) ? v : 0;

        // ============================================================
        // G1MS – Skeleton
        // ============================================================

        private void ParseG1MS(BinaryReader r, long start, long end, int version)
        {
            if (start + 12 + 16 > end)
                throw new InvalidDataException("G1MS header truncated.");

            r.BaseStream.Position = start + 12;
            uint jointDataOffset = r.ReadUInt32();
            UsesInternalBoneset = r.ReadUInt32();
            ushort boneCount = r.ReadUInt16();
            ushort jointIndicesCount = r.ReadUInt16();
            BoneSetCount = r.ReadUInt32();

            if (r.BaseStream.Position + jointIndicesCount * 2L > end)
                throw new InvalidDataException("G1MS bone table truncated.");

            BoneIDList = new ushort[jointIndicesCount];
            LocalToGlobalBone.Clear();
            GlobalToLocalBone.Clear();

            for (int globalId = 0; globalId < jointIndicesCount; globalId++)
            {
                ushort localId = r.ReadUInt16();
                BoneIDList[globalId] = localId;
                if (localId != 0xFFFF)
                {
                    LocalToGlobalBone[localId] = globalId;
                    GlobalToLocalBone[globalId] = localId;
                }
            }

            IsUnorderedSkeleton = version < 32;
            if (IsUnorderedSkeleton || LocalToGlobalBone.Count == 0)
            {
                LocalToGlobalBone.Clear();
                GlobalToLocalBone.Clear();
                for (int i = 0; i < boneCount; i++)
                {
                    LocalToGlobalBone[i] = i;
                    GlobalToLocalBone[i] = i;
                }
            }

            long bonesOffset = start + jointDataOffset;
            if (bonesOffset + boneCount * 48L > end)
                throw new InvalidDataException("G1MS bone data truncated.");

            if (boneCount > 0)
            {
                r.BaseStream.Position = bonesOffset + 12;
                uint firstParentRaw = r.ReadUInt32();
                IsInternalSkeleton = firstParentRaw != 0x80000000;
            }

            r.BaseStream.Position = bonesOffset;
            for (int i = 0; i < boneCount; i++)
            {
                long boneOffset = r.BaseStream.Position;

                float sx = r.ReadSingle();
                float sy = r.ReadSingle();
                float sz = r.ReadSingle();

                int parentIndex = r.ReadInt32();

                float qx = r.ReadSingle();
                float qy = r.ReadSingle();
                float qz = r.ReadSingle();
                float qw = r.ReadSingle();

                float px = r.ReadSingle();
                float py = r.ReadSingle();
                float pz = r.ReadSingle();
                float length = r.ReadSingle();

                Skeleton.Add(new G1MBoneInternal
                {
                    Name = $"Bone_{i}",
                    Scale = new Vector3(sx, sy, sz),
                    ParentIndex = parentIndex,
                    Rotation = new Quaternion(qx, qy, qz, qw),
                    Position = new Vector3(px, py, pz),
                    Length = length,
                    FileOffset = boneOffset
                });
            }
        }

        // ============================================================
        // G1MM – Bind Matrices
        // ============================================================

        private void ParseG1MM(BinaryReader r, long start, long end)
        {
            if (start + 16 > end)
                throw new InvalidDataException("G1MM header truncated.");

            r.BaseStream.Position = start + 12;
            int matrixCount = r.ReadInt32();
            if (matrixCount < 0 || start + 16 + matrixCount * 64L > end)
                throw new InvalidDataException($"G1MM invalid matrix count: {matrixCount}.");

            BindMatrices.Clear();
            for (int i = 0; i < matrixCount; i++)
            {
                float m11 = r.ReadSingle(), m12 = r.ReadSingle(), m13 = r.ReadSingle(), m14 = r.ReadSingle();
                float m21 = r.ReadSingle(), m22 = r.ReadSingle(), m23 = r.ReadSingle(), m24 = r.ReadSingle();
                float m31 = r.ReadSingle(), m32 = r.ReadSingle(), m33 = r.ReadSingle(), m34 = r.ReadSingle();
                float m41 = r.ReadSingle(), m42 = r.ReadSingle(), m43 = r.ReadSingle(), m44 = r.ReadSingle();
                BindMatrices.Add(new Matrix4(
                    m11, m12, m13, m14,
                    m21, m22, m23, m24,
                    m31, m32, m33, m34,
                    m41, m42, m43, m44));
            }
        }

        // ============================================================
        // G1MG – Geometry
        // ============================================================

        public class G1MGHeader
        {
            public string Platform { get; set; } = string.Empty;
            public uint Reserved { get; set; }
            public Vector3 Min { get; set; }
            public Vector3 Max { get; set; }
            public uint SectionCount { get; set; }
        }

        public struct GeometrySection
        {
            public G1MGSectionType Type { get; set; }
            public ushort Version { get; set; }
            public uint Size { get; set; }
            public uint Count { get; set; }
        }

        private void ParseG1MG(BinaryReader r, long start, long end, uint rawVersion, int versionNum)
        {
            if (start + 12 + 36 > end)
                throw new InvalidDataException("G1MG header truncated.");

            r.BaseStream.Position = start + 12;
            var header = new G1MGHeader
            {
                Platform = r.ReadEncodedString(4),
                Reserved = r.ReadUInt32(),
                Min = r.ReadStruct<Vector3>(),
                Max = r.ReadStruct<Vector3>(),
                SectionCount = r.ReadUInt32()
            };
            GeometryHeader = header;

            var indexBufferCounts = new List<int>();
            var rawSubmeshRecords = new List<(int[] Header, List<G1MDrawWindow> Windows)>();

            long secPos = r.BaseStream.Position;
            for (int i = 0; i < header.SectionCount; i++)
            {
                if (secPos + 12 > end)
                {
                    ParseWarnings.Add($"G1MG subsection {i} header extends past section end.");
                    break;
                }

                r.BaseStream.Position = secPos;
                GeometrySection sec = r.ReadStruct<GeometrySection>();
                if (sec.Size < 8 || secPos + sec.Size > end)
                {
                    ParseWarnings.Add($"G1MG subsection {i} (type {(ushort)sec.Type}) has invalid size {sec.Size}.");
                    break;
                }

                long secEnd = secPos + sec.Size;
                switch (sec.Type)
                {
                    case G1MGSectionType.GeometrySockets:
                        ParseGeometrySockets(r, sec.Count, secEnd);
                        break;
                    case G1MGSectionType.Materials:
                        ParseMaterials(r, sec.Count, secEnd);
                        break;
                    case G1MGSectionType.ShaderParams:
                        ParsePropertySetPallete(r, sec.Count, secEnd);
                        break;
                    case G1MGSectionType.VertexBuffers:
                        ParseVertexBuffers(r, sec.Count, rawVersion, versionNum, secEnd);
                        break;
                    case G1MGSectionType.VertexAttributes:
                        ParseVertexAttributes(r, sec.Count, secEnd);
                        break;
                    case G1MGSectionType.JointPalettes:
                        ParseJointPalettes(r, sec.Count, secEnd);
                        break;
                    case G1MGSectionType.IndexBuffers:
                        indexBufferCounts = ParseIndexBuffers(r, sec.Count, versionNum, secEnd);
                        break;
                    case G1MGSectionType.Submeshes:
                        rawSubmeshRecords = ParseRawSubmeshes(r, sec.Count, secEnd);
                        break;
                    case G1MGSectionType.MeshGroups:
                        ParseMeshGroups(r, sec.Count, versionNum, secEnd, rawSubmeshRecords.Count);
                        break;
                    case G1MGSectionType.NunoSimulationVertices:
                        ParseQuantizationBounds(r, secEnd);
                        break;
                    case G1MGSectionType.PhysicsVertexIndices:
                        ParseMeshletTriangles(r, secEnd);
                        break;
                    case G1MGSectionType.PhysicsConstraints:
                        ParseMeshletDescriptors(r, secEnd);
                        break;
                    case G1MGSectionType.PhysicsBoneMap:
                        ParseMeshletLodOffsets(r, secEnd);
                        break;
                    case G1MGSectionType.WindInfluence:
                        ParseMeshletMeta(r, secEnd);
                        break;
                    default:
                        StoreExtendedData(r, sec.Type, secEnd);
                        break;
                }

                secPos = secEnd;
            }

            if (rawSubmeshRecords.Count > 0)
            {
                int ibFieldIndex = ChooseSubmeshIbField(rawSubmeshRecords, indexBufferCounts);
                for (int i = 0; i < rawSubmeshRecords.Count; i++)
                {
                    var (h, windows) = rawSubmeshRecords[i];
                    var first = windows.Count > 0 ? windows[0] : default;
                    int ibIndex = h[ibFieldIndex];

                    Submeshes.Add(new G1MSubmeshInternal
                    {
                        ID = i,
                        Flags = (uint)h[0],
                        VBRef = h[1],
                        BoneMapIndex = h[2],
                        BoneIndex = h[3],
                        ShaderParamIndex = h[5],
                        MaterialIndex = h[6],
                        TextureIndex = h[6],
                        IBRef = ibIndex,
                        PrimType = first.PrimType,
                        VBStart = first.VBStart,
                        VertexCount = first.VertexCount,
                        IBStart = first.IBStart,
                        IndexCount = first.IndexCount,
                        DrawWindows = windows
                    });
                }
            }
        }

        private void StoreExtendedData(BinaryReader r, G1MGSectionType type, long secEnd)
        {
            long remain = secEnd - r.BaseStream.Position;
            if (remain > 0)
                ExtendedGeometryData[type] = r.ReadBytes((int)remain);
        }

        // G1MG:10 – Quantization Bounds (per-submesh min/max for UShort_x4 POSITION)
        private void ParseQuantizationBounds(BinaryReader r, long secEnd)
        {
            long start = r.BaseStream.Position;
            if (start + 8 <= secEnd)
            {
                uint count = r.ReadUInt32();
                uint stride = r.ReadUInt32();
                if (stride == 44 && r.BaseStream.Position + count * 44L <= secEnd)
                {
                    for (int i = 0; i < count; i++)
                    {
                        var bounds = new G1MQuantizationBounds
                        {
                            SphereCenter = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                            SphereRadius = r.ReadSingle(),
                            MinBounds = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                            MaxBounds = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                            Flags = r.ReadUInt32()
                        };
                        QuantizationBounds.Add(bounds);
                    }

                    if (QuantizationBounds.Count > 0)
                    {
                        PositionScale = QuantizationBounds[0].Size;
                        PositionBias = QuantizationBounds[0].MinBounds;
                        IsQuantized = true;
                    }
                }
            }
            r.BaseStream.Position = start;
            StoreExtendedData(r, G1MGSectionType.NunoSimulationVertices, secEnd);
        }

        // G1MG:11 – Packed Meshlet Triangles (uint32 = 3 × 10-bit local indices)
        private void ParseMeshletTriangles(BinaryReader r, long secEnd)
        {
            long start = r.BaseStream.Position;
            if (start + 8 <= secEnd)
            {
                uint count = r.ReadUInt32();
                uint stride = r.ReadUInt32();
                if (stride == 4 && r.BaseStream.Position + count * 4L <= secEnd)
                {
                    MeshletTriangles.Capacity = (int)count;
                    for (int i = 0; i < count; i++)
                        MeshletTriangles.Add(r.ReadUInt32());
                }
            }
            r.BaseStream.Position = start;
            StoreExtendedData(r, G1MGSectionType.PhysicsVertexIndices, secEnd);
        }

        // G1MG:12 – Meshlet Descriptors (primOffset, primCount, vertOffset, vertCount)
        private void ParseMeshletDescriptors(BinaryReader r, long secEnd)
        {
            long start = r.BaseStream.Position;
            if (start + 8 <= secEnd)
            {
                uint count = r.ReadUInt32();
                uint stride = r.ReadUInt32();
                if (stride == 16 && r.BaseStream.Position + count * 16L <= secEnd)
                {
                    Meshlets.Capacity = (int)count;
                    for (int i = 0; i < count; i++)
                    {
                        Meshlets.Add(new G1MMeshletDescriptor
                        {
                            PrimOffset = r.ReadUInt32(),
                            PrimCount = r.ReadUInt32(),
                            VertOffset = r.ReadUInt32(),
                            VertCount = r.ReadUInt32()
                        });
                    }
                }
            }
            r.BaseStream.Position = start;
            StoreExtendedData(r, G1MGSectionType.PhysicsConstraints, secEnd);
        }

        // G1MG:15 – Meshlet LOD start offsets
        private void ParseMeshletLodOffsets(BinaryReader r, long secEnd)
        {
            long start = r.BaseStream.Position;
            if (start + 4 <= secEnd)
            {
                uint count = r.ReadUInt32();
                if (r.BaseStream.Position + count * 4L <= secEnd)
                {
                    MeshletLodOffsets.Capacity = (int)count;
                    for (int i = 0; i < count; i++)
                        MeshletLodOffsets.Add(r.ReadUInt32());
                }
            }
            r.BaseStream.Position = start;
            StoreExtendedData(r, G1MGSectionType.PhysicsBoneMap, secEnd);
        }

        // G1MG:16 – Meshlet metadata (submesh ownership)
        private void ParseMeshletMeta(BinaryReader r, long secEnd)
        {
            long start = r.BaseStream.Position;
            if (start + 8 <= secEnd)
            {
                uint count = r.ReadUInt32();
                uint stride = r.ReadUInt32();
                if (stride == 12 && r.BaseStream.Position + count * 12L <= secEnd)
                {
                    MeshletMeta.Capacity = (int)count;
                    for (int i = 0; i < count; i++)
                    {
                        MeshletMeta.Add(new G1MMeshletMeta
                        {
                            Unknown0 = r.ReadUInt32(),
                            Unknown1 = r.ReadUInt32(),
                            SubmeshPacked = r.ReadUInt32()
                        });
                    }
                }
            }
            r.BaseStream.Position = start;
            StoreExtendedData(r, G1MGSectionType.WindInfluence, secEnd);
        }

        // G1MG:1 – Geometry Sockets
        private void ParseGeometrySockets(BinaryReader r, uint count, long secEnd)
        {
            for (int j = 0; j < (int)count; j++)
            {
                if (r.BaseStream.Position + 64 > secEnd)
                    break;

                static G1MSocketEndpoint ReadEndpoint(BinaryReader br) => new()
                {
                    BoneId = br.ReadInt16(),
                    Unknown = br.ReadInt16(),
                    Weight = br.ReadSingle(),
                    Scale = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                    Position = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle())
                };

                SocketGroups.Add(new G1MSocketGroup
                {
                    Index = j,
                    Start = ReadEndpoint(r),
                    End = ReadEndpoint(r)
                });
            }

            while (r.BaseStream.Position + 4 <= secEnd)
                SocketTail.Add(r.ReadUInt32());
        }

        private void ParseMaterials(BinaryReader r, uint count, long secEnd)
        {
            for (int j = 0; j < (int)count; j++)
            {
                if (r.BaseStream.Position + 16 > secEnd)
                    break;

                uint unk1 = r.ReadUInt32();
                uint texCount = r.ReadUInt32();
                uint unk2 = r.ReadUInt32();
                uint unk3 = r.ReadUInt32();

                var mat = new G1MMaterialInternal
                {
                    Unknown1 = unk1,
                    Unknown2 = unk2,
                    Unknown3 = unk3
                };
                for (int k = 0; k < (int)texCount; k++)
                {
                    if (r.BaseStream.Position + 12 > secEnd)
                        break;

                    mat.Textures.Add(new G1MTextureRef
                    {
                        Index = r.ReadUInt16(),
                        Layer = r.ReadUInt16(),
                        TextureType = r.ReadUInt16(),
                        Subtype = r.ReadUInt16(),
                        TileModeX = r.ReadUInt16(),
                        TileModeY = r.ReadUInt16()
                    });
                }
                Materials.Add(mat);
            }
        }

        // G1MG:3 – Shader Params / Property Sets (gust_stuff SHADER_PARAMS)
        private void ParsePropertySetPallete(BinaryReader r, uint count, long secEnd)
        {
            for (int i = 0; i < (int)count; i++)
            {
                if (r.BaseStream.Position + 4 > secEnd)
                    break;

                var propertySet = new G1MGPropertySet();
                uint propsInSet = r.ReadUInt32();

                for (int j = 0; j < (int)propsInSet; j++)
                {
                    long propStartPos = r.BaseStream.Position;
                    if (propStartPos + 16 > secEnd)
                        break;

                    uint totalSize = r.ReadUInt32();
                    uint nameLength = r.ReadUInt32();
                    uint unk1 = r.ReadUInt32();
                    G1MShaderParamType bufferType = (G1MShaderParamType)r.ReadUInt16();
                    ushort bufferCount = r.ReadUInt16();

                    var prop = new G1MGProperty
                    {
                        Unk1 = unk1,
                        BufferType = bufferType,
                        BufferCount = bufferCount,
                        UnkFlag1 = (ushort)(unk1 & 0xFFFF),
                        UnkFlag2 = (ushort)bufferType,
                        UnkFlag3 = bufferCount
                    };

                    if (nameLength > 0 && r.BaseStream.Position + nameLength <= secEnd)
                        prop.Name = r.ReadEncodedString((int)nameLength).Trim('\0');

                    long dataStart = r.BaseStream.Position;
                    int dataSize = (int)(totalSize - 16 - nameLength);
                    if (dataSize > 0 && dataStart + dataSize <= secEnd)
                    {
                        prop.Data = r.ReadBytes(dataSize);
                        r.BaseStream.Position = dataStart;

                        for (int l = 0; l < bufferCount; l++)
                        {
                            switch (bufferType)
                            {
                                case G1MShaderParamType.Float when r.BaseStream.Position + 4 <= secEnd:
                                    prop.Values.Add(r.ReadSingle());
                                    break;
                                case G1MShaderParamType.Float2 when r.BaseStream.Position + 8 <= secEnd:
                                    prop.Values.Add(new Vector2(r.ReadSingle(), r.ReadSingle()));
                                    break;
                                case G1MShaderParamType.Float3 when r.BaseStream.Position + 12 <= secEnd:
                                    prop.Values.Add(new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));
                                    break;
                                case G1MShaderParamType.Float4 when r.BaseStream.Position + 16 <= secEnd:
                                    prop.Values.Add(new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));
                                    break;
                                case G1MShaderParamType.Int when r.BaseStream.Position + 4 <= secEnd:
                                    prop.Values.Add(r.ReadInt32());
                                    break;
                            }
                        }
                    }

                    propertySet.Properties.Add(prop);

                    long nextPos = propStartPos + totalSize;
                    if (nextPos >= propStartPos && nextPos <= secEnd)
                        r.BaseStream.Position = nextPos;
                }

                G1MGProperties.Add(propertySet);
            }
        }

        // G1MG:4 – Vertex Buffers (supports version > 0040 header & segmented sub-buffers)
        private void ParseVertexBuffers(BinaryReader r, uint count, uint rawVersion, int versionNum, long secEnd)
        {
            bool hasExtraHeaderField = versionNum > 40 || rawVersion > 0x30303430;
            int total = 0;

            while (total < (int)count)
            {
                int headerSize = hasExtraHeaderField ? 16 : 12;
                if (r.BaseStream.Position + headerSize > secEnd)
                    break;

                uint unk0 = r.ReadUInt32();
                int stride = r.ReadInt32();
                int vCount = r.ReadInt32();
                uint unk1 = hasExtraHeaderField ? r.ReadUInt32() : 0;

                if (stride < 0 || vCount < 0)
                    break;

                int dataSize = (stride == 1) ? vCount : stride * vCount;
                if (r.BaseStream.Position + dataSize > secEnd)
                    dataSize = (int)Math.Max(0, secEnd - r.BaseStream.Position);

                byte[] physData = r.ReadBytes(dataSize);
                int physStride = (stride == 1) ? 1 : stride;

                var vb = new G1MVertexBufferInternal(physData, physStride)
                {
                    Unknown0 = unk0,
                    Unknown1 = unk1,
                    VertexCount = (stride == 1) ? vCount : (physStride > 0 ? physData.Length / physStride : 0)
                };
                VertexBuffers.Add(vb);
                total++;

                // Segmented sub-buffers flagged by unk0 == 0x80000000
                int accOffset = 0;
                while (total < (int)count && r.BaseStream.Position + 4 <= secEnd)
                {
                    long peekPos = r.BaseStream.Position;
                    uint flag = r.ReadUInt32();
                    if (flag != 0x80000000 || r.BaseStream.Position + (hasExtraHeaderField ? 12 : 8) > secEnd)
                    {
                        r.BaseStream.Position = peekPos;
                        break;
                    }

                    int subStride = r.ReadInt32();
                    int subCount = r.ReadInt32();
                    uint subUnk1 = hasExtraHeaderField ? r.ReadUInt32() : 0;

                    int subBytes = Math.Max(0, subStride * subCount);
                    byte[] sub = new byte[subBytes];
                    int avail = Math.Max(0, physData.Length - accOffset);
                    if (avail > 0 && subBytes > 0)
                        Array.Copy(physData, accOffset, sub, 0, Math.Min(subBytes, avail));
                    accOffset += subBytes;

                    VertexBuffers.Add(new G1MVertexBufferInternal(sub, subStride)
                    {
                        Unknown0 = flag,
                        Unknown1 = subUnk1,
                        VertexCount = subCount
                    });
                    total++;
                }
            }
        }

        // G1MG:5 – Vertex Attributes (Layouts)
        private void ParseVertexAttributes(BinaryReader r, uint count, long secEnd)
        {
            for (int j = 0; j < (int)count; j++)
            {
                if (r.BaseStream.Position + 4 > secEnd)
                    break;

                var layout = new G1MLayoutInternal();
                uint numRefs = r.ReadUInt32();
                for (int k = 0; k < (int)numRefs; k++)
                {
                    if (r.BaseStream.Position + 4 > secEnd)
                        break;
                    layout.BufferIndices.Add(r.ReadUInt32());
                }

                if (r.BaseStream.Position + 4 > secEnd)
                    break;

                uint numSemantics = r.ReadUInt32();
                for (int k = 0; k < (int)numSemantics; k++)
                {
                    if (r.BaseStream.Position + 8 > secEnd)
                        break;

                    ushort bufIdx = r.ReadUInt16();
                    ushort offset = r.ReadUInt16();
                    EG1MGVADatatype dataType = (EG1MGVADatatype)r.ReadByte();
                    r.ReadByte(); // dummy_var
                    G1MSemanticType semantic = (G1MSemanticType)r.ReadByte();
                    byte layer = r.ReadByte();

                    layout.Semantics.Add(new G1MSemanticInternal
                    {
                        BufIdx = bufIdx,
                        Offset = offset,
                        Format = dataType,
                        Type = semantic,
                        Layer = layer
                    });
                }

                Layouts.Add(layout);
            }
        }

        // G1MG:6 – Joint Palettes (BoneBindSets)
        private void ParseJointPalettes(BinaryReader r, uint count, long secEnd)
        {
            for (int i = 0; i < count; i++)
            {
                if (r.BaseStream.Position + 4 > secEnd)
                    break;

                uint pCount = r.ReadUInt32();
                var bindSet = new G1MBoneBindSet { Index = BoneBindSets.Count };
                var palette = new List<uint>();
                var physPalette = new List<uint>();

                for (int j = 0; j < pCount; j++)
                {
                    if (r.BaseStream.Position + 12 > secEnd)
                        break;

                    uint matrixId = r.ReadUInt32();
                    uint packedSig = r.ReadUInt32();
                    uint packedMap = r.ReadUInt32();

                    bool isExternal = (packedMap & 0x80000000) != 0;
                    if (isExternal)
                    {
                        packedSig ^= 0x80000000;
                        packedMap ^= 0x80000000;
                    }

                    ushort sigHigh = (ushort)((packedSig >> 16) & 0xFFFF);
                    ushort refBoneId = (ushort)(packedSig & 0xFFFF);
                    ushort resHigh = (ushort)((packedMap >> 16) & 0xFFFF);
                    ushort boneId = (ushort)(packedMap & 0xFFFF);

                    bindSet.Binds.Add(new G1MBoneBind
                    {
                        MatrixId = matrixId,
                        SignatureHigh = sigHigh,
                        ReferenceBoneId = refBoneId,
                        ReservedHigh = resHigh,
                        BoneId = boneId,
                        IsExternalBone = isExternal
                    });

                    if (LocalToGlobalBone.TryGetValue(boneId, out int globalID))
                        palette.Add((uint)globalID);
                    else
                        palette.Add(boneId);

                    physPalette.Add(refBoneId);
                }

                BoneBindSets.Add(bindSet);
                BonePalettes.Add(palette);
                PhysicsPalettes.Add(physPalette);
            }
        }

        // G1MG:7 – Index Buffers (supports 8/12/16-byte headers and 8/16/32-bit indices)
        private List<int> ParseIndexBuffers(BinaryReader r, uint count, int versionNum, long secEnd)
        {
            long payloadStart = r.BaseStream.Position;
            int[] headerOrder = versionNum > 40 ? [12, 8, 16] : [8, 12, 16];

            foreach (int headerSize in headerOrder)
            {
                var buffers = TryParseIndexBuffersWithHeader(r, payloadStart, count, headerSize, secEnd);
                if (buffers != null)
                {
                    IndexBuffers.AddRange(buffers);
                    return buffers.Select(b => (int)b.Count).ToList();
                }
            }

            // Fallback: read greedily with expected header size
            int fallbackHeader = versionNum > 40 ? 12 : 8;
            r.BaseStream.Position = payloadStart;
            var fallbackCounts = new List<int>();
            for (int j = 0; j < (int)count; j++)
            {
                if (r.BaseStream.Position + fallbackHeader > secEnd)
                    break;
                uint iCount = r.ReadUInt32();
                uint iType = r.ReadUInt32();
                if (fallbackHeader >= 12)
                    r.ReadUInt32();

                int byteWidth = (iType == 8 || iType == 16 || iType == 32) ? (int)(iType / 8) : 2;
                int byteLen = (int)Math.Min((long)iCount * byteWidth, secEnd - r.BaseStream.Position);
                byte[] data = r.ReadBytes(Math.Max(0, byteLen));
                var ib = new G1MIndexBufferInternal(data, byteWidth);
                IndexBuffers.Add(ib);
                fallbackCounts.Add((int)ib.Count);

                long mod = r.BaseStream.Position % 4;
                if (mod != 0)
                    r.BaseStream.Position = Math.Min(secEnd, r.BaseStream.Position + (4 - mod));
            }
            return fallbackCounts;
        }

        private static List<G1MIndexBufferInternal>? TryParseIndexBuffersWithHeader(
            BinaryReader r, long payloadStart, uint count, int headerSize, long secEnd)
        {
            r.BaseStream.Position = payloadStart;
            var list = new List<G1MIndexBufferInternal>((int)count);

            for (int j = 0; j < (int)count; j++)
            {
                if (r.BaseStream.Position + headerSize > secEnd)
                    return null;

                uint iCount, iType;
                if (headerSize == 8)
                {
                    iCount = r.ReadUInt32();
                    iType = r.ReadUInt32();
                }
                else if (headerSize == 12)
                {
                    iCount = r.ReadUInt32();
                    iType = r.ReadUInt32();
                    r.ReadUInt32(); // pad
                }
                else
                {
                    r.ReadUInt32(); // flags
                    iCount = r.ReadUInt32();
                    iType = r.ReadUInt32();
                    r.ReadUInt32(); // pad
                }

                if (iType != 8 && iType != 16 && iType != 32)
                    return null;

                int byteWidth = (int)(iType / 8);
                long dataBytes = (long)iCount * byteWidth;
                if (r.BaseStream.Position + dataBytes > secEnd)
                    return null;

                byte[] data = r.ReadBytes((int)dataBytes);
                list.Add(new G1MIndexBufferInternal(data, byteWidth));

                long mod = r.BaseStream.Position % 4;
                if (mod != 0)
                {
                    long aligned = r.BaseStream.Position + (4 - mod);
                    if (aligned > secEnd)
                        return null;
                    r.BaseStream.Position = aligned;
                }
            }

            return r.BaseStream.Position == secEnd ? list : null;
        }

        // G1MG:8 – Submeshes (0x24 header + N * 0x14 draw windows)
        private static List<(int[] Header, List<G1MDrawWindow> Windows)> ParseRawSubmeshes(
            BinaryReader r, uint count, long secEnd)
        {
            var results = new List<(int[], List<G1MDrawWindow>)>((int)count);

            for (int i = 0; i < count; i++)
            {
                if (r.BaseStream.Position + 0x24 > secEnd)
                    break;

                int[] header = new int[9];
                for (int f = 0; f < 9; f++)
                    header[f] = r.ReadInt32();

                int drawWindowCount = Math.Max(0, header[8]);
                var windows = new List<G1MDrawWindow>(drawWindowCount);

                for (int w = 0; w < drawWindowCount; w++)
                {
                    if (r.BaseStream.Position + 0x14 > secEnd)
                        break;

                    windows.Add(new G1MDrawWindow
                    {
                        PrimType = (G1MPrimitiveType)r.ReadUInt32(),
                        VBStart = r.ReadUInt32(),
                        VertexCount = r.ReadUInt32(),
                        IBStart = r.ReadUInt32(),
                        IndexCount = r.ReadUInt32()
                    });
                }

                results.Add((header, windows));
            }

            return results;
        }

        private static int ChooseSubmeshIbField(
            List<(int[] Header, List<G1MDrawWindow> Windows)> records,
            List<int> indexBufferCounts)
        {
            if (records.Count == 0 || indexBufferCounts.Count == 0)
                return 7;

            int CountValid(int fieldIndex)
            {
                int valid = 0;
                foreach (var (h, windows) in records)
                {
                    int ibIdx = h[fieldIndex];
                    var first = windows.Count > 0 ? windows[0] : default;
                    if (ibIdx >= 0 && ibIdx < indexBufferCounts.Count)
                    {
                        long ibCount = indexBufferCounts[ibIdx];
                        if (first.IBStart <= ibCount && first.IBStart + first.IndexCount <= ibCount)
                            valid++;
                    }
                }
                return valid;
            }

            int field7Valid = CountValid(7);
            int field5Valid = CountValid(5);
            if (field7Valid > 0) return 7;
            if (field5Valid > 0) return 5;
            return 7;
        }

        // G1MG:9 – Mesh Groups (version-aware 36 / 20 / 12-byte header selection)
        private void ParseMeshGroups(BinaryReader r, uint count, int versionNum, long secEnd, int submeshLimit)
        {
            long payloadStart = r.BaseStream.Position;
            string[] layoutOrder = versionNum <= 30
                ? ["old12", "legacy20", "new36"]
                : (versionNum > 41 ? ["new36", "legacy20", "old12"] : ["legacy20", "new36", "old12"]);

            foreach (string layout in layoutOrder)
            {
                var groups = TryParseMeshGroupsWithLayout(r, payloadStart, count, layout, secEnd, submeshLimit);
                if (groups != null)
                {
                    MeshGroups.AddRange(groups);
                    return;
                }
            }

            ParseWarnings.Add("G1MG:9 mesh groups did not match 36, 20, or 12 byte headers cleanly.");
        }

        private static List<G1MMeshGroupInternal>? TryParseMeshGroupsWithLayout(
            BinaryReader r, long payloadStart, uint groupCount, string layout, long secEnd, int submeshLimit)
        {
            if (layout == "old12" && groupCount != 1)
                return null;

            r.BaseStream.Position = payloadStart;
            var groups = new List<G1MMeshGroupInternal>((int)groupCount);

            for (int g = 0; g < groupCount; g++)
            {
                uint lod, group;
                int? entryCount;

                if (layout == "new36")
                {
                    if (r.BaseStream.Position + 36 > secEnd) return null;
                    lod = r.ReadUInt32();
                    group = r.ReadUInt32();
                    r.ReadUInt32(); // unk1
                    uint sm1 = r.ReadUInt32();
                    uint sm2 = r.ReadUInt32();
                    r.ReadUInt32(); // lodStart
                    r.ReadUInt32(); // lodEnd
                    r.ReadUInt32(); // unk3
                    r.ReadUInt32(); // unk4
                    entryCount = (int)(sm1 + sm2);
                }
                else if (layout == "legacy20")
                {
                    if (r.BaseStream.Position + 20 > secEnd) return null;
                    lod = r.ReadUInt32();
                    group = r.ReadUInt32();
                    r.ReadUInt32(); // unk1
                    uint sm1 = r.ReadUInt32();
                    uint sm2 = r.ReadUInt32();
                    entryCount = (int)(sm1 + sm2);
                }
                else
                {
                    if (r.BaseStream.Position + 12 > secEnd) return null;
                    lod = r.ReadUInt32();
                    group = r.ReadUInt32();
                    r.ReadUInt32(); // oldCount
                    entryCount = null;
                }

                if (entryCount is < 0 or > 100000)
                    return null;

                var grp = new G1MMeshGroupInternal { LOD = lod, Group = group };
                int entryNum = 0;
                while (entryCount == null || entryNum < entryCount.Value)
                {
                    if (entryCount == null && r.BaseStream.Position >= secEnd)
                        break;
                    if (r.BaseStream.Position + 28 > secEnd)
                        return null;

                    string name = r.ReadEncodedString(16).Trim('\0', ' ');
                    int clothTypeId = r.ReadInt32();
                    int nunSectionId = r.ReadInt32();
                    int indexCount = r.ReadInt32();

                    if (indexCount < 0 || r.BaseStream.Position + indexCount * 4L > secEnd)
                        return null;

                    var mesh = new G1MMeshInternal
                    {
                        Name = string.IsNullOrEmpty(name) ? $"mesh_{entryNum}" : name,
                        GroupIndex = g,
                        LOD = lod,
                        Group = group,
                        ClothID = (G1MClothType)(clothTypeId & 0xFFFF),
                        ExternalID = unchecked((uint)nunSectionId)
                    };

                    for (int k = 0; k < indexCount; k++)
                    {
                        int smIdx = r.ReadInt32();
                        if (submeshLimit > 0 && (smIdx < 0 || smIdx >= submeshLimit))
                            return null;
                        mesh.SubmeshIndices.Add((uint)smIdx);
                    }

                    grp.Meshes.Add(mesh);
                    entryNum++;
                }

                groups.Add(grp);
            }

            return r.BaseStream.Position == secEnd ? groups : null;
        }

        // ============================================================
        // Cloth resolution
        // ============================================================

        public INunoEntry? ResolveClothEntry(G1MClothType clothType, uint nunSectionId)
        {
            int idx = unchecked((int)nunSectionId);
            if (idx < 0)
                return null;

            G1MClothType kind = (G1MClothType)((ushort)clothType & 0xF);
            static INunoEntry? Get(Dictionary<G1MClothSubsectionType, List<INunoEntry>> dict, G1MClothSubsectionType key, int i)
                => dict.TryGetValue(key, out var list) && i >= 0 && i < list.Count ? list[i] : null;

            return kind switch
            {
                G1MClothType.Nuno1 => Get(NunoEntriesByType, G1MClothSubsectionType.Nuno1, idx)
                     ?? (idx >= 10000 ? Get(NunvEntriesByType, G1MClothSubsectionType.Nunv1, idx - 10000) : null)
                     ?? (idx >= 20000 ? Get(NunoEntriesByType, G1MClothSubsectionType.Nuno3, idx - 20000) ?? Get(NunoEntriesByType, G1MClothSubsectionType.Nuno5, idx - 20000) : null)
                     ?? Get(NunoEntriesByType, G1MClothSubsectionType.Nuno3, idx)
                     ?? Get(NunoEntriesByType, G1MClothSubsectionType.Nuno5, idx),
                G1MClothType.Nuno2 => Get(NunoEntriesByType, G1MClothSubsectionType.Nuno2, idx),
                G1MClothType.Nuno3 => Get(NunoEntriesByType, G1MClothSubsectionType.Nuno3, idx) ?? Get(NunoEntriesByType, G1MClothSubsectionType.Nuno5, idx),
                G1MClothType.Nuno4 => Get(NunoEntriesByType, G1MClothSubsectionType.Nuno4, idx),
                G1MClothType.Nuno5 => Get(NunoEntriesByType, G1MClothSubsectionType.Nuno5, idx) ?? Get(NunoEntriesByType, G1MClothSubsectionType.Nuno3, idx),
                G1MClothType.Nuns => Get(NunsEntriesByType, G1MClothSubsectionType.Nuns1, idx),
                _ => null
            };
        }

        // ============================================================
        // NUNO
        // ============================================================

        private void ParseNuno(BinaryReader r, long start, long end, int version)
        {
            if (start + 16 > end)
                return;

            r.BaseStream.Position = start + 12;
            uint sectionCount = r.ReadUInt32();

            for (int i = 0; i < sectionCount; i++)
            {
                long sectionStart = r.BaseStream.Position;
                if (sectionStart + 12 > end)
                    break;

                G1MClothSubsectionType magic = (G1MClothSubsectionType)r.ReadUInt32();
                uint chunkSize = r.ReadUInt32();
                uint entryCount = r.ReadUInt32();
                if (chunkSize < 12 || sectionStart + chunkSize > end)
                    break;

                long chunkEnd = sectionStart + chunkSize;
                var entryIDToNunoID = new Dictionary<uint, int>();
                var tempEntries = new List<INunoEntry>();

                if (version >= 35 && magic == G1MClothSubsectionType.Nuno5 && r.BaseStream.Position + 4 <= chunkEnd)
                    r.ReadUInt32();

                for (int j = 0; j < entryCount; j++)
                {
                    if (r.BaseStream.Position >= chunkEnd)
                        break;

                    INunoEntry? entry = magic switch
                    {
                        G1MClothSubsectionType.Nuno1 => ParseNuno1Entry(r, version, j, chunkEnd),
                        G1MClothSubsectionType.Nuno2 => ParseNuno2Entry(r, version, j, chunkEnd),
                        G1MClothSubsectionType.Nuno3 => ParseNuno3Entry(r, version, j, chunkEnd),
                        G1MClothSubsectionType.Nuno5 => ParseNuno5Entry(r, version, j, entryIDToNunoID, chunkEnd),
                        _ => null
                    };

                    if (entry != null)
                    {
                        if (entry is Nuno5Data n5 && !entryIDToNunoID.ContainsKey(n5.EntryID))
                            entryIDToNunoID[n5.EntryID] = j;
                        tempEntries.Add(entry);
                    }
                    else
                    {
                        break;
                    }
                }

                if (magic == G1MClothSubsectionType.Nuno5)
                {
                    var baseById = new Dictionary<uint, int>();
                    for (int k = 0; k < tempEntries.Count; k++)
                    {
                        if (tempEntries[k] is Nuno5Data b && b.EntryIdFlag == 0)
                            baseById.TryAdd(b.EntryID, k);
                    }

                    foreach (var entry in tempEntries)
                    {
                        if (entry is not Nuno5Data n5)
                            continue;

                        // Primary: reconstruct subset map via exact run-length copy records (gust_stuff)
                        if (n5.EntryIdFlag != 0 && n5.SubsetRuns.Count > 0 &&
                            baseById.TryGetValue(n5.SubsetRuns[0].SourceEntryId, out int baseIdx))
                        {
                            n5.ParentSetID = baseIdx;
                            var newIndices = new int[n5.ControlPoints.Count];
                            foreach (var run in n5.SubsetRuns)
                            {
                                for (uint c = 0; c < run.Count; c++)
                                {
                                    uint dst = run.DstStart + c;
                                    if (dst < newIndices.Length)
                                        newIndices[dst] = (int)(run.SrcStart + c);
                                }
                            }
                            n5.SubsetControlPointMap = newIndices;
                            for (int k = 0; k < n5.Influences.Count && k < newIndices.Length; k++)
                            {
                                var infl = n5.Influences[k];
                                infl.P1 = newIndices[k];
                                n5.Influences[k] = infl;
                            }
                        }
                        else if (n5.ParentSetID >= 0 && n5.ParentSetID < tempEntries.Count &&
                                 tempEntries[n5.ParentSetID] is Nuno5Data parentNuno)
                        {
                            n5.SubsetControlPointMap = BuildNuno5SubsetMap(parentNuno.ControlPoints, n5.ControlPoints);
                            for (int k = 0; k < n5.ControlPoints.Count && k < n5.SubsetControlPointMap.Length; k++)
                            {
                                int parentIdx = n5.SubsetControlPointMap[k];
                                if (parentIdx >= 0 && k < n5.Influences.Count)
                                {
                                    var infl = n5.Influences[k];
                                    infl.P1 = parentIdx;
                                    n5.Influences[k] = infl;
                                }
                            }
                        }
                    }
                }

                if (tempEntries.Count > 0)
                {
                    if (!NunoEntriesByType.TryGetValue(magic, out var list))
                    {
                        list = new List<INunoEntry>();
                        NunoEntriesByType[magic] = list;
                    }
                    list.AddRange(tempEntries);
                    NunoEntries.AddRange(tempEntries);
                }

                r.BaseStream.Position = chunkEnd;
            }
        }

        private static int[] BuildNuno5SubsetMap(List<Vector4> parentCps, List<Vector4> childCps)
        {
            var exact = new Dictionary<(float, float, float), int>(parentCps.Count);
            var summed = new Dictionary<float, int>(parentCps.Count);

            for (int i = 0; i < parentCps.Count; i++)
            {
                var p = parentCps[i];
                exact.TryAdd((p.X, p.Y, p.Z), i);
                summed.TryAdd(p.X + p.X + p.Y + p.Z, i);
            }

            var map = new int[childCps.Count];
            for (int i = 0; i < childCps.Count; i++)
            {
                var c = childCps[i];
                if (exact.TryGetValue((c.X, c.Y, c.Z), out int idx))
                    map[i] = idx;
                else if (summed.TryGetValue(c.X + c.X + c.Y + c.Z, out idx))
                    map[i] = idx;
                else
                    map[i] = -1;
            }
            return map;
        }

        private static INunoEntry ParseNuno1Entry(BinaryReader r, int version, int entryIndex, long chunkEnd)
        {
            long entryStart = r.BaseStream.Position;
            if (entryStart + 36 > chunkEnd)
                throw new InvalidDataException("NUNO1 entry header truncated.");

            uint signature = r.ReadUInt32();
            uint cpCount = r.ReadUInt32();
            uint unknownSectionCount = r.ReadUInt32();
            uint skip1 = r.ReadUInt32();
            uint skip2 = r.ReadUInt32();
            uint skip3 = r.ReadUInt32();
            r.BaseStream.Position = entryStart + 32;
            uint jointMapIndex = r.ReadUInt32();

            long dataOffset = entryStart + 24 + 0x4C;
            if (version >= 25)
                dataOffset += 0x10;
            r.BaseStream.Position = dataOffset;

            var entry = new Nuno1Data
            {
                EntryIndex = entryIndex,
                ParentID = signature & 0xFFFF,
                AssociationSignature = signature,
                JointMapIndex = jointMapIndex
            };

            ReadControlPoints(r, entry.ControlPoints, cpCount, chunkEnd);
            ReadClothInfluences(r, entry.Influences, cpCount, chunkEnd);

            long next = r.BaseStream.Position + unknownSectionCount * 0x30L + (skip1 + skip2 + skip3) * 4L;
            r.BaseStream.Position = Math.Min(next, chunkEnd);
            return entry;
        }

        private static INunoEntry ParseNuno2Entry(BinaryReader r, int version, int entryIndex, long chunkEnd)
        {
            long entryStart = r.BaseStream.Position;
            if (entryStart + 16 > chunkEnd)
                throw new InvalidDataException("NUNO2 entry header truncated.");

            uint parentBoneId = r.ReadUInt32();
            r.ReadUInt32(); // unk1
            uint physicsBoneCount = r.ReadUInt32();
            uint skip1 = r.ReadUInt32();

            long dataOffset = entryStart + 16 + (9 * 4) + 4 + (6 * 4);
            if (version >= 29)
                dataOffset += 3 * 4;
            r.BaseStream.Position = dataOffset;

            var entry = new Nuno2Data
            {
                EntryIndex = entryIndex,
                ParentID = parentBoneId
            };

            for (int k = 0; k < physicsBoneCount; k++)
            {
                if (r.BaseStream.Position + 32 > chunkEnd)
                    break;
                ushort boneId = r.ReadUInt16();
                r.ReadUInt16(); // padding
                r.ReadUInt32(); r.ReadUInt32(); r.ReadUInt32(); // r0, r1, r2
                float x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle();
                r.ReadUInt32(); // padding2
                entry.PhysicsBones.Add(new ClothPhysicsBone { BoneId = boneId, Position = new Vector3(x, y, z) });
            }

            long next = r.BaseStream.Position + skip1 * 4L;
            r.BaseStream.Position = Math.Min(next, chunkEnd);
            return entry;
        }

        private static INunoEntry ParseNuno3Entry(BinaryReader r, int version, int entryIndex, long chunkEnd)
        {
            long entryStart = r.BaseStream.Position;
            if (entryStart + 36 > chunkEnd)
                throw new InvalidDataException("NUNO3 entry header truncated.");

            uint parentBoneId = r.ReadUInt32();
            uint cpCount = r.ReadUInt32();
            uint unknownSectionCount = r.ReadUInt32();
            uint skip1 = r.ReadUInt32();
            r.ReadUInt32(); // unk1
            uint skip2 = r.ReadUInt32();
            uint skip3 = r.ReadUInt32();
            uint skip4 = r.ReadUInt32();
            r.ReadUInt32(); // unk2

            long dataOffset = entryStart + 36;
            if (version < 30)
            {
                dataOffset += 0xA8;
                if (version >= 25)
                    dataOffset += 0x10;
            }
            else
            {
                dataOffset += 0x8;
                r.BaseStream.Position = dataOffset;
                uint offsetValue = r.ReadUInt32();
                if (offsetValue < 4)
                    throw new InvalidDataException($"NUNO3 invalid offset: {offsetValue}.");
                dataOffset += offsetValue;
            }

            r.BaseStream.Position = dataOffset;
            var entry = new Nuno3Data
            {
                EntryIndex = entryIndex,
                ParentID = parentBoneId
            };

            ReadControlPoints(r, entry.ControlPoints, cpCount, chunkEnd);
            ReadClothInfluences(r, entry.Influences, cpCount, chunkEnd);

            long next = r.BaseStream.Position
                + unknownSectionCount * 0x30L
                + skip1 * 4L + skip2 * 8L + skip3 * 12L + skip4 * 8L;
            r.BaseStream.Position = Math.Min(next, chunkEnd);
            return entry;
        }

        private static INunoEntry ParseNuno5Entry(
            BinaryReader r, int version, int entryIndex, Dictionary<uint, int> entryIDToNunoID, long chunkEnd)
        {
            long entryStart = r.BaseStream.Position;
            if (entryStart + 0x24 > chunkEnd)
                throw new InvalidDataException("NUNO5 entry header truncated.");

            uint parentId = r.ReadUInt32();
            r.ReadUInt32(); // unk0
            uint lodCount = r.ReadUInt32();
            r.ReadUInt32(); // unk1
            r.ReadUInt32(); // unk2
            ushort entryId = r.ReadUInt16();
            ushort subsetFlag = r.ReadUInt16();

            var nuno5 = new Nuno5Data
            {
                EntryIndex = entryIndex,
                ParentID = parentId,
                EntryID = entryId,
                EntryIdFlag = subsetFlag
            };

            if ((subsetFlag & 0x7FF) != 0 && entryIDToNunoID.TryGetValue(entryId, out int parentSetId))
                nuno5.ParentSetID = parentSetId;

            r.BaseStream.Position = entryStart + 0x24;

            for (int l = 0; l < lodCount; l++)
            {
                if (r.BaseStream.Position + 0x30 > chunkEnd)
                    break;

                uint cpCount = r.ReadUInt32();
                uint flags = r.ReadUInt32();
                uint[] skips = new uint[9];
                for (int s = 0; s < 9; s++)
                    skips[s] = r.ReadUInt32();
                bool useSkip10 = r.ReadUInt32() != 0;

                long skip10Size = 0;
                if (useSkip10 && r.BaseStream.Position + 4 <= chunkEnd)
                {
                    long skip10Start = r.BaseStream.Position;
                    uint skip10BlockSize = r.ReadUInt32();
                    int readCount = (int)Math.Min(Math.Max((long)skip10BlockSize - 4, 0), 20);
                    byte[] raw = new byte[20];
                    if (readCount > 0 && r.BaseStream.Position + readCount <= chunkEnd)
                        r.Read(raw, 0, readCount);
                    uint c0 = BitConverter.ToUInt32(raw, 0);
                    uint c3 = BitConverter.ToUInt32(raw, 12);
                    skip10Size = c0 * 8L + c3 * 4L;
                    r.BaseStream.Position = Math.Min(chunkEnd, skip10Start + skip10BlockSize);
                }

                long cpOffsetFieldPos = r.BaseStream.Position;
                if (cpOffsetFieldPos + 4 > chunkEnd)
                    break;
                uint cpOffset = r.ReadUInt32();
                if (cpOffset < 4)
                    throw new InvalidDataException($"NUNO5 invalid control point offset: {cpOffset}.");

                r.BaseStream.Position = cpOffsetFieldPos + cpOffset;

                if (l == 0)
                {
                    for (int k = 0; k < cpCount; k++)
                    {
                        if (r.BaseStream.Position + 0x2C > chunkEnd)
                            break;
                        float x = r.ReadSingle();
                        float y = r.ReadSingle();
                        float z = r.ReadSingle();
                        r.BaseStream.Seek(12, SeekOrigin.Current); // ux, uy, uz
                        Nuno5Influence n5Infl = r.ReadStruct<Nuno5Influence>();
                        nuno5.ControlPoints.Add(new Vector4(x, y, z, 1.0f));
                        nuno5.Influences.Add(new NunInfluence(n5Infl));
                    }
                }
                else
                {
                    r.BaseStream.Position = Math.Min(chunkEnd, r.BaseStream.Position + cpCount * 0x2CL);
                }

                long nextPos = r.BaseStream.Position;
                if ((flags & 1) != 0) nextPos += 0x20L * cpCount;
                if ((flags & 2) != 0) nextPos += 0x18L * cpCount;
                nextPos += skips[0] * 4L + skips[1] * 12L + skips[2] * 16L + skips[3] * 12L + skips[4] * 8L;
                r.BaseStream.Position = Math.Min(chunkEnd, nextPos);

                // skip[5]: variable-sized blocks where ushort[3] is total block size
                for (int s = 0; s < skips[5]; s++)
                {
                    if (r.BaseStream.Position + 8 > chunkEnd)
                        break;
                    r.ReadUInt16(); r.ReadUInt16(); r.ReadUInt16();
                    ushort blkSize = r.ReadUInt16();
                    if (blkSize >= 8)
                        r.BaseStream.Position = Math.Min(chunkEnd, r.BaseStream.Position + (blkSize - 8));
                }

                // skip[6]: stride 0x48 for v >= 33, else 0x24
                long skip6Stride = version >= 33 ? 0x48L : 0x24L;
                r.BaseStream.Position = Math.Min(chunkEnd, r.BaseStream.Position + skips[6] * skip6Stride);

                // skip[7]: subset run-length copy records (8 * uint32 = 32 bytes each)
                for (int s = 0; s < skips[7]; s++)
                {
                    if (r.BaseStream.Position + 32 > chunkEnd)
                        break;
                    uint srcEntryId = r.ReadUInt32();
                    uint unk = r.ReadUInt32();
                    uint cnt = r.ReadUInt32();
                    uint srcStart = r.ReadUInt32();
                    uint dstStart = r.ReadUInt32();
                    r.ReadUInt32(); 
                    r.ReadUInt32(); 
                    r.ReadUInt32();
                    if (l == 0)
                    {
                        nuno5.SubsetRuns.Add(new Nuno5SubsetRun
                        {
                            SourceEntryId = srcEntryId,
                            Unknown = unk,
                            Count = cnt,
                            SrcStart = srcStart,
                            DstStart = dstStart
                        });
                    }
                }

                if ((flags & 4) != 0 && version >= 33)
                    r.BaseStream.Position = Math.Min(chunkEnd, r.BaseStream.Position + 4L * cpCount);

                if (skips[8] > 0 && version >= 33)
                {
                    for (int s = 0; s < skips[8]; s++)
                    {
                        long tempStart = r.BaseStream.Position;
                        if (tempStart + 16 > chunkEnd)
                            break;
                        uint tempCount = r.ReadUInt32();
                        r.BaseStream.Position = Math.Min(chunkEnd, tempStart + tempCount * 4L + 16);
                    }
                }

                r.BaseStream.Position = Math.Min(chunkEnd, r.BaseStream.Position + skip10Size);
            }

            return nuno5;
        }

        // ============================================================
        // NUNV
        // ============================================================

        private void ParseNunv(BinaryReader r, long start, long end, int version)
        {
            if (start + 16 > end)
                return;

            r.BaseStream.Position = start + 12;
            uint sectionCount = r.ReadUInt32();

            for (int i = 0; i < sectionCount; i++)
            {
                long sectionStart = r.BaseStream.Position;
                if (sectionStart + 12 > end)
                    break;

                G1MClothSubsectionType magic = (G1MClothSubsectionType)r.ReadUInt32();
                uint chunkSize = r.ReadUInt32();
                uint entryCount = r.ReadUInt32();
                if (chunkSize < 12 || sectionStart + chunkSize > end)
                    break;

                long chunkEnd = sectionStart + chunkSize;
                if (magic == G1MClothSubsectionType.Nunv1)
                {
                    var list = new List<INunoEntry>();
                    for (int j = 0; j < entryCount; j++)
                    {
                        long entryStart = r.BaseStream.Position;
                        if (entryStart + 20 > chunkEnd)
                            break;

                        uint signature = r.ReadUInt32();
                        uint cpCount = r.ReadUInt32();
                        uint unknownSectionCount = r.ReadUInt32();
                        uint skip1 = r.ReadUInt32();
                        uint jointMapIndex = r.ReadUInt32();

                        long dataOffset = entryStart + 16 + 0x54;
                        if (version > 10)
                            dataOffset += 0x10;
                        r.BaseStream.Position = dataOffset;

                        var entry = new Nunv1Data
                        {
                            EntryIndex = j,
                            ParentID = signature & 0xFFFF,
                            AssociationSignature = signature,
                            JointMapIndex = jointMapIndex
                        };

                        ReadControlPoints(r, entry.ControlPoints, cpCount, chunkEnd);
                        ReadClothInfluences(r, entry.Influences, cpCount, chunkEnd);

                        long next = r.BaseStream.Position + unknownSectionCount * 0x30L + skip1 * 4L;
                        r.BaseStream.Position = Math.Min(next, chunkEnd);
                        list.Add(entry);
                    }

                    if (list.Count > 0)
                        NunvEntriesByType[magic] = list;
                }

                r.BaseStream.Position = chunkEnd;
            }
        }

        // ============================================================
        // NUNS
        // ============================================================

        private void ParseNuns(BinaryReader r, long start, long end)
        {
            if (start + 16 > end)
                return;

            r.BaseStream.Position = start + 12;
            uint sectionCount = r.ReadUInt32();

            for (int i = 0; i < sectionCount; i++)
            {
                long sectionStart = r.BaseStream.Position;
                if (sectionStart + 12 > end)
                    break;

                G1MClothSubsectionType magic = (G1MClothSubsectionType)r.ReadUInt32();
                uint chunkSize = r.ReadUInt32();
                uint entryCount = r.ReadUInt32();
                if (chunkSize < 12 || sectionStart + chunkSize > end)
                    break;

                long chunkEnd = sectionStart + chunkSize;
                if (magic == G1MClothSubsectionType.Nuns1)
                {
                    var list = new List<INunoEntry>();
                    for (int j = 0; j < entryCount; j++)
                    {
                        long entryStart = r.BaseStream.Position;
                        if (entryStart + 28 > chunkEnd)
                            break;

                        ushort parentBoneLe = r.ReadUInt16();
                        r.ReadUInt16(); // parentBoneBe
                        uint cpCount = r.ReadUInt32();
                        uint[] counts = new uint[6];
                        for (int c = 0; c < 6; c++)
                            counts[c] = r.ReadUInt32();

                        r.BaseStream.Position = entryStart + 32 + 0xA0;

                        var entry = new Nuns1Data
                        {
                            EntryIndex = j,
                            ParentID = parentBoneLe
                        };

                        ReadControlPoints(r, entry.ControlPoints, cpCount, chunkEnd);
                        for (int k = 0; k < cpCount; k++)
                        {
                            if (r.BaseStream.Position + 32 > chunkEnd)
                                break;
                            entry.Influences.Add(new NunInfluence
                            {
                                P1 = r.ReadInt32(),
                                P2 = r.ReadInt32(),
                                P3 = r.ReadInt32(),
                                P4 = r.ReadInt32(),
                                P5 = r.ReadSingle(),
                                P6 = r.ReadSingle()
                            });
                            r.ReadInt32(); // P7
                            r.ReadInt32(); // P8
                        }

                        long skipNuns = cpCount * 4L
                                      + counts[1] * 4L
                                      + counts[2] * 0x30L
                                      + counts[3] * 0x10L
                                      + counts[4]
                                      + counts[5] * 8L;
                        r.BaseStream.Position = Math.Min(chunkEnd, r.BaseStream.Position + skipNuns);

                        list.Add(entry);
                    }

                    if (list.Count > 0)
                        NunsEntriesByType[magic] = list;
                }

                r.BaseStream.Position = chunkEnd;
            }
        }

        private static void ReadControlPoints(BinaryReader r, List<Vector4> dest, uint count, long chunkEnd)
        {
            for (int k = 0; k < count; k++)
            {
                if (r.BaseStream.Position + 16 > chunkEnd)
                    break;
                dest.Add(new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));
            }
        }

        private static void ReadClothInfluences(BinaryReader r, List<NunInfluence> dest, uint count, long chunkEnd)
        {
            for (int k = 0; k < count; k++)
            {
                if (r.BaseStream.Position + 24 > chunkEnd)
                    break;
                dest.Add(r.ReadStruct<NunInfluence>());
            }
        }

        // ============================================================
        // COLL / SOFT / HAIR
        // ============================================================

        private void ParseColl(BinaryReader r, long start, long end)
        {
            if (start + 16 > end)
                return;

            r.BaseStream.Position = start + 12;
            uint subsectionCount = r.ReadUInt32();
            for (int i = 0; i < subsectionCount; i++)
            {
                long subStart = r.BaseStream.Position;
                if (subStart + 12 > end)
                    break;
                uint type = r.ReadUInt32();
                uint size = r.ReadUInt32();
                uint count = r.ReadUInt32();
                if (size < 12 || subStart + size > end)
                    break;
                CollisionSubsections.Add(new G1MCollisionSubsection
                {
                    SubsectionType = type,
                    EntryCount = count,
                    Size = size,
                    RawPayload = r.ReadBytes((int)(size - 12))
                });
            }
        }

        private void ParseHair(BinaryReader r, long start, long end)
        {
            if (start + 16 > end)
                return;

            r.BaseStream.Position = start + 12;
            uint subsectionCount = r.ReadUInt32();
            for (int i = 0; i < subsectionCount; i++)
            {
                long subStart = r.BaseStream.Position;
                if (subStart + 12 > end)
                    break;
                uint type = r.ReadUInt32();
                uint size = r.ReadUInt32();
                uint count = r.ReadUInt32();
                if (size < 12 || subStart + size > end)
                    break;
                HairSubsections.Add(new G1MHairSubsection
                {
                    SubsectionType = type,
                    EntryCount = count,
                    Size = size,
                    RawPayload = r.ReadBytes((int)(size - 12))
                });
            }
        }

        private void ParseSoft(BinaryReader r, long start, long end)
        {
            if (start + 16 > end)
                return;

            r.BaseStream.Position = start + 12;
            uint subsectionCount = r.ReadUInt32();
            for (int i = 0; i < subsectionCount; i++)
            {
                long subStart = r.BaseStream.Position;
                if (subStart + 8 > end)
                    break;

                G1MSoftSubsectionType type = (G1MSoftSubsectionType)r.ReadUInt32();
                uint size = r.ReadUInt32();
                if (size < 8 || subStart + size > end)
                    break;

                long subEnd = subStart + size;
                long payloadStart = subStart + 8;
                var sub = new G1MSoftSubsection
                {
                    SubsectionType = type,
                    Size = size
                };

                if (type == G1MSoftSubsectionType.NodeEntries && r.BaseStream.Position + 4 <= subEnd)
                {
                    uint entryCount = r.ReadUInt32();
                    for (int e = 0; e < entryCount; e++)
                    {
                        if (r.BaseStream.Position + 52 + 96 > subEnd)
                            break;

                        uint entryId = r.ReadUInt32();
                        uint len1 = r.ReadUInt32();
                        r.ReadUInt32(); // z2
                        r.ReadUInt32(); // z3
                        uint u4 = r.ReadUInt32();
                        r.ReadUInt32(); // len2
                        uint len3 = r.ReadUInt32();
                        uint rootBoneId = r.ReadUInt32();
                        uint u6 = r.ReadUInt32();
                        r.ReadUInt32(); // u7
                        r.ReadUInt32(); // z8
                        r.ReadUInt32(); // o9
                        r.ReadUInt32(); // len4

                        r.BaseStream.Seek(24 * 4, SeekOrigin.Current);

                        var softEntry = new G1MSoftEntry
                        {
                            EntryIndex = e,
                            EntryId = entryId,
                            RootBoneId = rootBoneId
                        };

                        for (int n = 0; n < len1; n++)
                        {
                            if (r.BaseStream.Position + 40 > subEnd)
                                break;
                            uint nodeId = r.ReadUInt32();
                            float px = r.ReadSingle(), py = r.ReadSingle(), pz = r.ReadSingle();
                            float rx = r.ReadSingle(), ry = r.ReadSingle(), rz = r.ReadSingle();
                            r.ReadUInt32(); // unk
                            byte f0 = r.ReadByte(), f1 = r.ReadByte(), f2 = r.ReadByte(), f3 = r.ReadByte();
                            uint inflCount = r.ReadUInt32();

                            var node = new G1MSoftNode
                            {
                                NodeId = nodeId,
                                Position = new Vector3(px, py, pz),
                                Rotation = new Vector3(rx, ry, rz),
                                InfluenceFlags = (f0, f1, f2, f3)
                            };

                            for (int inf = 0; inf <= inflCount; inf++)
                            {
                                if (r.BaseStream.Position + 8 > subEnd)
                                    break;
                                node.Influences.Add(new G1MSoftNodeInfluence
                                {
                                    NodeId = r.ReadUInt32(),
                                    Weight = r.ReadSingle()
                                });
                            }

                            r.BaseStream.Position = Math.Min(subEnd, r.BaseStream.Position + 24); // node data (3I3f)
                            softEntry.Nodes.Add(node);
                        }

                        long skipLists = u4 * 4L + len1 * 4L + u6 * 4L + len3 * 12L;
                        r.BaseStream.Position = Math.Min(subEnd, r.BaseStream.Position + skipLists);

                        if (r.BaseStream.Position + 8 <= subEnd)
                        {
                            r.ReadUInt32(); // unk2
                            uint len5 = r.ReadUInt32();
                            if (len5 >= 8)
                                r.BaseStream.Position = Math.Min(subEnd, r.BaseStream.Position + (len5 - 8));
                        }

                        sub.Entries.Add(softEntry);
                    }
                }

                r.BaseStream.Position = payloadStart;
                sub.RawPayload = r.ReadBytes((int)(size - 8));
                SoftSubsections.Add(sub);
                r.BaseStream.Position = subEnd;
            }
        }
    }
}
