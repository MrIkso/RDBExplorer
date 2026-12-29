using Metanoia.Modeling;
using OpenTK.Graphics.OpenGL;
using OpenTK.Mathematics;

namespace RDBExplorer.Core.Formats.G1M
{
    public class G1MImporter
    {
        private G1MData _data = new G1MData();
        private Vector3[] _boneWorldPositions = Array.Empty<Vector3>();
        private Quaternion[] _boneWorldRotations = Array.Empty<Quaternion>();
        private List<Vector3[]> _nunoWorldPoints = new List<Vector3[]>();

        public G1MData Data => _data;

        public static GenericModel Load(string path) => Load(File.ReadAllBytes(path));

        public static GenericModel Load(byte[] data)
        {
            var importer = new G1MImporter();
            importer.Open(data);
            return importer.ToGenericModel();
        }

        private void Log(string msg)
        {
#if DEBUG
            Console.WriteLine(msg);
#endif
        }

        public void Open(string path)
        {
            Log($"[Open] file = {path}");

            byte[] data = File.ReadAllBytes(path);
            Open(data);
        }

        public void Open(byte[] data)
        {

            using (var reader = new BinaryReader(new MemoryStream(data)))
                _data.Parse(reader);

            Log($"[Open] G1M version      : {_data.FileVersion}");
            Log($"[Open] Sections         : {string.Join(", ", _data.Sections.Select(s => $"{s.Magic} v{s.Version}"))}");
            Log($"[Open] Skeleton bones   : {_data.Skeleton.Count}");
            Log($"[Open] BindMatrices     : {_data.BindMatrices.Count}");
            Log($"[Open] SocketGroups     : {_data.SocketGroups.Count}");
            Log($"[Open] VertexBuffers    : {_data.VertexBuffers.Count}");
            Log($"[Open] IndexBuffers     : {_data.IndexBuffers.Count}");
            Log($"[Open] Layouts          : {_data.Layouts.Count}");
            Log($"[Open] BoneBindSets     : {_data.BoneBindSets.Count}");
            Log($"[Open] BonePalettes     : {_data.BonePalettes.Count}");
            Log($"[Open] Submeshes        : {_data.Submeshes.Count}");
            Log($"[Open] MeshGroups       : {_data.MeshGroups.Count}");
            Log($"[Open] Meshlets         : {_data.Meshlets.Count} (tris={_data.MeshletTriangles.Count}, lods={_data.MeshletLodOffsets.Count}, quantBounds={_data.QuantizationBounds.Count})");
            Log($"[Open] NUNO entries     : {_data.NunoEntries.Count}");
            Log($"[Open] NUNV types       : {_data.NunvEntriesByType.Count}");
            Log($"[Open] NUNS types       : {_data.NunsEntriesByType.Count}");
            Log($"[Open] COLL subsections : {_data.CollisionSubsections.Count}");
            Log($"[Open] SOFT subsections : {_data.SoftSubsections.Count}");
            Log($"[Open] HAIR subsections : {_data.HairSubsections.Count}");
            foreach (var warn in _data.ParseWarnings)
                Log($"[WARN] {warn}");

            for (int i = 0; i < _data.VertexBuffers.Count; i++)
                Log($"  VB[{i}] stride={_data.VertexBuffers[i].Stride}  bytes={_data.VertexBuffers[i].Data.Length}  " +
                    $"verts~{(_data.VertexBuffers[i].Stride > 0 ? _data.VertexBuffers[i].Data.Length / _data.VertexBuffers[i].Stride : 0)}");

            for (int i = 0; i < _data.IndexBuffers.Count; i++)
                Log($"  IB[{i}] step={_data.IndexBuffers[i].Step}  bytes={_data.IndexBuffers[i].Data.Length}  " +
                    $"indices={_data.IndexBuffers[i].Data.Length / Math.Max(_data.IndexBuffers[i].Step, 1)}");

            for (int i = 0; i < _data.Layouts.Count; i++)
            {
                Log($"  Layout[{i}] bufRefs=[{string.Join(",", _data.Layouts[i].BufferIndices)}]  semantics={_data.Layouts[i].Semantics.Count}");
                foreach (var s in _data.Layouts[i].Semantics)
                    Log($"    sem type={s.Type} layer={s.Layer} fmt={s.Format} bufIdx={s.BufIdx} offset={s.Offset}");
            }

            for (int i = 0; i < _data.Submeshes.Count; i++)
            {
                var sm = _data.Submeshes[i];
                Log($"  SM[{i}] VBRef={sm.VBRef} IBRef={sm.IBRef} BoneMap={sm.BoneMapIndex} " +
                    $"VBStart={sm.VBStart} VertCount={sm.VertexCount} IBStart={sm.IBStart} IdxCount={sm.IndexCount} Prim={sm.PrimType}");
            }
        }

        public GenericModel ToGenericModel()
        {
            var model = new GenericModel { Name = "G1M_Model" };

            if (_data.Skeleton.Count > 0)
            {
                model.Skeleton = new GenericSkeleton();
                for (int i = 0; i < _data.Skeleton.Count; i++)
                {
                    var b = _data.Skeleton[i];
                    int parentIdx = (b.ParentIndex >= 0 && b.ParentIndex < _data.Skeleton.Count) ? b.ParentIndex : -1;
                    model.Skeleton.Bones.Add(new GenericBone
                    {
                        ID = i,
                        Name = b.Name,
                        ParentIndex = parentIdx,
                        Position = b.Position,
                        Rotation = b.Rotation,
                        Scale = b.Scale
                    });
                }
            }

            ComputeBoneWorldTransforms();
            PrecomputeNunoBones();
            int meshesAdded = 0;

            var submeshClothId = new Dictionary<int, G1MClothType>();
            var submeshExternalId = new Dictionary<int, uint>();

            foreach (var matInternal in _data.Materials)
            {
                if (matInternal.Textures.Count > 0)
                {
                    foreach (var tex in matInternal.Textures)
                    {
                        var genMat = new GenericMaterial();
                        genMat.TextureDiffuse = $"Texture_{tex.Index}";
                        genMat.EnableBlend = true;
                        model.MaterialBank[$"Material_{tex.Index}"] = genMat;
                    }
                }
            }

            foreach (var group in _data.MeshGroups)
            {
                foreach (var m in group.Meshes)
                {
                    foreach (var subIdx in m.SubmeshIndices)
                    {
                        submeshClothId[(int)subIdx] = m.ClothID;
                        submeshExternalId[(int)subIdx] = m.ExternalID;
                    }
                }

            }

            foreach (var sm in _data.Submeshes)
            {
                if (sm.IBRef < 0 || sm.IBRef >= _data.IndexBuffers.Count)
                    continue;
                if (sm.VBRef < 0 || sm.VBRef >= _data.Layouts.Count)
                    continue;
                if (sm.VertexCount == 0 || sm.IndexCount == 0)
                    continue;

                var ib = _data.IndexBuffers[sm.IBRef];
                var layout = _data.Layouts[sm.VBRef];
                var palette = (sm.BoneMapIndex >= 0 && sm.BoneMapIndex < _data.BonePalettes.Count)
                    ? _data.BonePalettes[sm.BoneMapIndex]
                    : null;
                var bindSet = (sm.BoneMapIndex >= 0 && sm.BoneMapIndex < _data.BoneBindSets.Count)
                    ? _data.BoneBindSets[sm.BoneMapIndex]
                    : null;

                // G1MG v0045+ meshlet / quantized geometry (submesh flag 0x4000)
                if ((sm.Flags & 0x4000) != 0 && _data.HasMeshlets)
                {
                    var meshletMesh = BuildMeshletSubmesh(sm, ib, layout, bindSet, palette);
                    if (meshletMesh.Vertices.Count > 0 && meshletMesh.Triangles.Count > 0)
                    {
                        model.Meshes.Add(meshletMesh);
                        meshesAdded++;
                    }
                    continue;
                }

                var rawIndices = ib.GetIndices(sm.IBStart, sm.IndexCount);
                var mesh = new GenericMesh
                {
                    Name = $"Submesh_{sm.ID}",
                    MaterialName = $"Material_{sm.MaterialIndex}",
                    PrimitiveType = PrimitiveType.Triangles
                };

                uint restartIndex = ib.RestartIndex;
                if (sm.PrimType == G1MPrimitiveType.TriangleStrip)
                {
                    int winding = 0;
                    for (int i = 0; i < rawIndices.Length - 2; i++)
                    {
                        uint idx1 = rawIndices[i], idx2 = rawIndices[i + 1], idx3 = rawIndices[i + 2];
                        if (idx1 == restartIndex || idx2 == restartIndex || idx3 == restartIndex)
                        {
                            winding = 0;
                            continue;
                        }
                        if (idx1 != idx2 && idx2 != idx3 && idx1 != idx3)
                        {
                            uint r1 = (idx1 >= sm.VBStart) ? idx1 - sm.VBStart : idx1;
                            uint r2 = (idx2 >= sm.VBStart) ? idx2 - sm.VBStart : idx2;
                            uint r3 = (idx3 >= sm.VBStart) ? idx3 - sm.VBStart : idx3;
                            if (winding % 2 == 0)
                            {
                                mesh.Triangles.Add(r1);
                                mesh.Triangles.Add(r2);
                                mesh.Triangles.Add(r3);
                            }
                            else
                            {
                                mesh.Triangles.Add(r1);
                                mesh.Triangles.Add(r3);
                                mesh.Triangles.Add(r2);
                            }
                        }
                        winding++;
                    }
                }
                else if (sm.PrimType == G1MPrimitiveType.Quad)
                {
                    for (int i = 0; i + 3 < rawIndices.Length; i += 4)
                    {
                        uint a = rawIndices[i], b = rawIndices[i + 1], c = rawIndices[i + 2], d = rawIndices[i + 3];
                        if (a == restartIndex || b == restartIndex || c == restartIndex || d == restartIndex)
                            continue;
                        uint la = (a >= sm.VBStart) ? a - sm.VBStart : a;
                        uint lb = (b >= sm.VBStart) ? b - sm.VBStart : b;
                        uint lc = (c >= sm.VBStart) ? c - sm.VBStart : c;
                        uint ld = (d >= sm.VBStart) ? d - sm.VBStart : d;
                        mesh.Triangles.Add(la);
                        mesh.Triangles.Add(lb);
                        mesh.Triangles.Add(lc);
                        mesh.Triangles.Add(la);
                        mesh.Triangles.Add(lc);
                        mesh.Triangles.Add(ld);
                    }
                }
                else // Triangle list (3 or default)
                {
                    for (int i = 0; i + 2 < rawIndices.Length; i += 3)
                    {
                        uint idx1 = rawIndices[i], idx2 = rawIndices[i + 1], idx3 = rawIndices[i + 2];
                        if (idx1 == restartIndex || idx2 == restartIndex || idx3 == restartIndex)
                            continue;
                        mesh.Triangles.Add((idx1 >= sm.VBStart) ? idx1 - sm.VBStart : idx1);
                        mesh.Triangles.Add((idx2 >= sm.VBStart) ? idx2 - sm.VBStart : idx2);
                        mesh.Triangles.Add((idx3 >= sm.VBStart) ? idx3 - sm.VBStart : idx3);
                    }
                }

                G1MClothType clothId = submeshClothId.TryGetValue(sm.ID, out var cid) ? cid : G1MClothType.None;
                Vector3[]? cachedNunoWorldPts = null;
                if (clothId == G1MClothType.Nuno1 && submeshExternalId.TryGetValue(sm.ID, out uint extId))
                {
                    var clothEntry = _data.ResolveClothEntry(clothId, extId);
                    if (clothEntry != null && clothEntry.ControlPoints.Count > 0)
                    {
                        cachedNunoWorldPts = GetClothWorldPoints(clothEntry);
                    }
                    else
                    {
                        Log($"[WARN] Submesh {sm.ID} (Cloth 1) could not find cloth entry for ExtID {extId}.");
                    }
                }

                for (int i = 0; i < (int)sm.VertexCount; i++)
                {
                    int vGlobalIdx = (int)sm.VBStart + i;
                    var v = new GenericVertex { Clr = Vector4.One, Weights = new Vector4(1, 0, 0, 0) };

                    var vSem = new Dictionary<string, Vector4>();

                    foreach (var sem in layout.Semantics)
                    {
                        if (sem.BufIdx >= layout.BufferIndices.Count)
                            continue;
                        int vbIndex = (int)layout.BufferIndices[sem.BufIdx];
                        if (vbIndex < 0 || vbIndex >= _data.VertexBuffers.Count)
                            continue;

                        var vb = _data.VertexBuffers[vbIndex];
                        int offset = vGlobalIdx * vb.Stride + sem.Offset;
                        Vector4 val = vb.ReadVec4(offset, sem.Format);
                        vSem[$"{sem.Type}_{sem.Layer}"] = val;

                        switch (sem.Type)
                        {
                            case G1MSemanticType.POSITION:
                                if (sem.Format == EG1MGVADatatype.VADataType_UShort_x4 && sm.ID >= 0 && sm.ID < _data.QuantizationBounds.Count)
                                    v.Pos = _data.QuantizationBounds[sm.ID].Dequantize(val.Xyz);
                                else
                                    v.Pos = val.Xyz;
                                break;
                            case G1MSemanticType.NORMAL:
                                v.Nrm = val.Xyz;
                                break;
                            case G1MSemanticType.TEXCOORD:
                                if (sem.Layer == 0)
                                    v.UV0 = val.Xy;
                                break;
                            case G1MSemanticType.BLENDWEIGHT:
                                v.Weights = val;
                                break;
                            case G1MSemanticType.BLENDINDICES:
                                v.Bones = Remap(val, bindSet, palette);
                                break;
                            case G1MSemanticType.TANGENT:
                                v.Tan = val;
                                break;
                            case G1MSemanticType.BINORMAL:
                                v.Bit = val;
                                break;
                            case G1MSemanticType.COLOR:
                                if (sem.Layer == 0)
                                    v.Clr = val;
                                break;
                        }
                    }

                    // nuno cloths
                    if (clothId == G1MClothType.Nuno1 && cachedNunoWorldPts != null)
                    {
                        if (v.Bit.LengthSquared > 0.000001f)
                        {
                            var worldPts = cachedNunoWorldPts;

                            vSem.TryGetValue("BLENDINDICES_0", out var idx1);
                            vSem.TryGetValue("PSIZE_0", out var idx2);
                            vSem.TryGetValue("FOG_0", out var idx3);
                            vSem.TryGetValue("TEXCOORD_5", out var idx4);

                            vSem.TryGetValue("POSITION_0", out var cpWeights1);
                            vSem.TryGetValue("BINORMAL_0", out var cpWeights2);
                            vSem.TryGetValue("BLENDWEIGHT_0", out var comWeights1);
                            vSem.TryGetValue("COLOR_1", out var comWeights2);

                            Vector3 GetPoint(Vector4 indices, Vector4 weights)
                            {
                                Vector3 res = Vector3.Zero;

                                int ix = (int)indices.X, iy = (int)indices.Y, iz = (int)indices.Z, iw = (int)indices.W;
                                if (weights.X != 0 && ix >= 0 && ix < worldPts.Length)
                                    res += worldPts[ix] * weights.X;
                                if (weights.Y != 0 && iy >= 0 && iy < worldPts.Length)
                                    res += worldPts[iy] * weights.Y;
                                if (weights.Z != 0 && iz >= 0 && iz < worldPts.Length)
                                    res += worldPts[iz] * weights.Z;
                                if (weights.W != 0 && iw >= 0 && iw < worldPts.Length)
                                    res += worldPts[iw] * weights.W;
                                return res;
                            }

                            Vector3 u1 = GetPoint(idx1, cpWeights1); Vector3 v1 = GetPoint(idx1, cpWeights2);
                            Vector3 u2 = GetPoint(idx2, cpWeights1); Vector3 v2 = GetPoint(idx2, cpWeights2);
                            Vector3 u3 = GetPoint(idx3, cpWeights1); Vector3 v3 = GetPoint(idx3, cpWeights2);
                            Vector3 u4 = GetPoint(idx4, cpWeights1); Vector3 v4 = GetPoint(idx4, cpWeights2);

                            Vector3 a = u1 * comWeights1.X + u2 * comWeights1.Y + u3 * comWeights1.Z + u4 * comWeights1.W;
                            Vector3 b = Vector3.Zero;
                            Vector3 c = Vector3.Zero;

                            if (comWeights2.LengthSquared > 0)
                            {
                                b = u1 * comWeights2.X + u2 * comWeights2.Y + u3 * comWeights2.Z + u4 * comWeights2.W;
                            }
                            else
                            {
                                b = u1 * comWeights1.X + u2 * comWeights1.Y + u3 * comWeights1.Z + u4 * comWeights1.W;
                            }
                            c = v1 * comWeights1.X + v2 * comWeights1.Y + v3 * comWeights1.Z + v4 * comWeights1.W;

                            if (b.LengthSquared > 0)
                                b.Normalize();
                            if (c.LengthSquared > 0)
                                c.Normalize();

                            Vector3 d = Vector3.Cross(b, c);
                            if (d.LengthSquared > 0.000001f)
                                d.Normalize();

                            vSem.TryGetValue("NORMAL_0", out var nrmVal);
                            float depth = nrmVal.W;

                            v.Pos = a + (d * depth);
                            Vector3 localNormal = nrmVal.Xyz;

                            v.Nrm = (b * localNormal.Y + c * localNormal.X + d * localNormal.Z).Normalized();

                            if (v.Tan.LengthSquared > 0)
                            {
                                Vector3 localTan = v.Tan.Xyz;
                                Vector3 worldTan = (b * localTan.Y + c * localTan.X + d * localTan.Z).Normalized();
                                v.Tan = new Vector4(worldTan, v.Tan.W);
                            }
                        }
                        else
                        {
                            if (palette != null && palette.Count > 0)
                            {
                                uint gIdx = palette[0];
                                if (gIdx < _boneWorldPositions.Length)
                                {
                                    v.Pos = Vector3.Transform(v.Pos, _boneWorldRotations[gIdx]) + _boneWorldPositions[gIdx];
                                }
                            }
                        }
                    }
                    else if (clothId == G1MClothType.Nuno2)
                    {
                        if (sm.BoneMapIndex >= 0 && sm.BoneMapIndex < _data.PhysicsPalettes.Count)
                        {
                            var physPal = _data.PhysicsPalettes[sm.BoneMapIndex];

                            vSem.TryGetValue("BLENDINDICES_0", out var bi0);
                            int localIdx = (int)(Math.Round(bi0.X) / 3.0);

                            if (localIdx >= 0 && localIdx < physPal.Count)
                            {
                                uint globalBoneIdx = physPal[localIdx];

                                if (globalBoneIdx < _boneWorldPositions.Length)
                                {
                                    Vector3 bonePos = _boneWorldPositions[globalBoneIdx];
                                    Quaternion boneRot = _boneWorldRotations[globalBoneIdx];

                                    Vector3 rotatedPos = Vector3.Transform(v.Pos, boneRot);
                                    v.Pos = bonePos + rotatedPos;
                                    v.Nrm = Vector3.Transform(v.Nrm, boneRot).Normalized();
                                }
                            }
                        }
                    }

                    mesh.Vertices.Add(v);
                }

                if (mesh.Vertices.Count > 0 && mesh.Triangles.Count > 0)
                {
                    model.Meshes.Add(mesh);
                    meshesAdded++;
                }
            }
            return model;
        }

        private GenericMesh BuildMeshletSubmesh(
            G1MSubmeshInternal sm,
            G1MIndexBufferInternal ib,
            G1MLayoutInternal layout,
            G1MBoneBindSet? bindSet,
            List<uint>? palette)
        {
            var mesh = new GenericMesh
            {
                Name = $"Submesh_{sm.ID}",
                MaterialName = $"Material_{sm.MaterialIndex}",
                PrimitiveType = PrimitiveType.Triangles
            };

            int lod0Start = _data.MeshletLodOffsets.Count > 0 ? (int)_data.MeshletLodOffsets[0] : 0;
            int lod0End = _data.MeshletLodOffsets.Count > 1 ? (int)_data.MeshletLodOffsets[1] : _data.Meshlets.Count;
            lod0Start = Math.Clamp(lod0Start, 0, _data.Meshlets.Count);
            lod0End = Math.Clamp(lod0End, lod0Start, _data.Meshlets.Count);

            bool hasQuant = sm.ID >= 0 && sm.ID < _data.QuantizationBounds.Count;
            G1MQuantizationBounds qBounds = hasQuant ? _data.QuantizationBounds[sm.ID] : default;

            var globalToLocal = new Dictionary<uint, uint>();

            uint GetOrAddVertex(uint globalVertIdx)
            {
                if (globalToLocal.TryGetValue(globalVertIdx, out uint existing))
                    return existing;

                var v = new GenericVertex { Clr = Vector4.One, Weights = new Vector4(1, 0, 0, 0) };
                foreach (var sem in layout.Semantics)
                {
                    if (sem.BufIdx >= layout.BufferIndices.Count)
                        continue;
                    int vbIndex = (int)layout.BufferIndices[sem.BufIdx];
                    if (vbIndex < 0 || vbIndex >= _data.VertexBuffers.Count)
                        continue;

                    var vb = _data.VertexBuffers[vbIndex];
                    int offset = (int)globalVertIdx * vb.Stride + sem.Offset;
                    Vector4 val = vb.ReadVec4(offset, sem.Format);

                    switch (sem.Type)
                    {
                        case G1MSemanticType.POSITION:
                            v.Pos = (hasQuant && sem.Format == EG1MGVADatatype.VADataType_UShort_x4)
                                ? qBounds.Dequantize(val.Xyz)
                                : val.Xyz;
                            break;
                        case G1MSemanticType.NORMAL:
                            v.Nrm = val.Xyz;
                            break;
                        case G1MSemanticType.TEXCOORD:
                            if (sem.Layer == 0)
                                v.UV0 = val.Xy;
                            break;
                        case G1MSemanticType.BLENDWEIGHT:
                            v.Weights = val;
                            break;
                        case G1MSemanticType.BLENDINDICES:
                            v.Bones = Remap(val, bindSet, palette);
                            break;
                        case G1MSemanticType.TANGENT:
                            v.Tan = val;
                            break;
                        case G1MSemanticType.BINORMAL:
                            v.Bit = val;
                            break;
                        case G1MSemanticType.COLOR:
                            if (sem.Layer == 0)
                                v.Clr = val;
                            break;
                    }
                }

                uint localIdx = (uint)mesh.Vertices.Count;
                mesh.Vertices.Add(v);
                globalToLocal[globalVertIdx] = localIdx;
                return localIdx;
            }

            uint[] ibData = ib.GetIndices(0, ib.Count);
            bool hasMeta = _data.MeshletMeta.Count == _data.Meshlets.Count;

            for (int m = lod0Start; m < lod0End; m++)
            {
                if (hasMeta && _data.MeshletMeta[m].SubmeshIndex != sm.ID)
                    continue;

                var desc = _data.Meshlets[m];
                for (uint t = 0; t < desc.PrimCount; t++)
                {
                    int triIdx = (int)(desc.PrimOffset + t);
                    if (triIdx < 0 || triIdx >= _data.MeshletTriangles.Count)
                        break;

                    uint packed = _data.MeshletTriangles[triIdx];
                    uint li0 = packed & 0x3FF;
                    uint li1 = (packed >> 10) & 0x3FF;
                    uint li2 = (packed >> 20) & 0x3FF;

                    uint ii0 = desc.VertOffset + li0;
                    uint ii1 = desc.VertOffset + li1;
                    uint ii2 = desc.VertOffset + li2;
                    if (ii0 >= ibData.Length || ii1 >= ibData.Length || ii2 >= ibData.Length)
                        continue;

                    mesh.Triangles.Add(GetOrAddVertex(ibData[ii0]));
                    mesh.Triangles.Add(GetOrAddVertex(ibData[ii1]));
                    mesh.Triangles.Add(GetOrAddVertex(ibData[ii2]));
                }
            }

            Log($"[Meshlet] SM[{sm.ID}] verts={mesh.Vertices.Count} tris={mesh.Triangles.Count / 3} quantized={hasQuant}");
            return mesh;
        }

        private void PrecomputeNunoBones()
        {
            _nunoWorldPoints.Clear();
            if (_data.Skeleton.Count == 0 || _data.BoneIDList == null)
                return;

            foreach (var entry in _data.NunoEntries)
            {
                var worldPoints = new Vector3[entry.ControlPoints.Count];

                int parentBoneIdx = 0;
                if (entry.ParentID < _data.BoneIDList.Length)
                {
                    parentBoneIdx = _data.BoneIDList[entry.ParentID];
                    if (parentBoneIdx == 0xFFFF) parentBoneIdx = 0;
                }

                Vector3 pPos = _boneWorldPositions[parentBoneIdx];
                Quaternion pRot = _boneWorldRotations[parentBoneIdx];

                for (int i = 0; i < entry.ControlPoints.Count; i++)
                {
                    worldPoints[i] = pPos + Vector3.Transform(entry.ControlPoints[i].Xyz, pRot);
                }
                _nunoWorldPoints.Add(worldPoints);
            }
        }

        private void ComputeBoneWorldTransforms()
        {
            if (_data.Skeleton == null || _data.Skeleton.Count == 0)
                return;

            int count = _data.Skeleton.Count;
            _boneWorldPositions = new Vector3[count];
            _boneWorldRotations = new Quaternion[count];
            bool[] computed = new bool[count];
            bool[] visiting = new bool[count];

            void ComputeBone(int i)
            {
                if (computed[i] || visiting[i])
                    return;
                visiting[i] = true;

                var b = _data.Skeleton[i];
                Quaternion localRot = b.Rotation.LengthSquared > 1e-8f ? b.Rotation.Normalized() : Quaternion.Identity;

                if (b.ParentIndex >= 0 && b.ParentIndex < count && b.ParentIndex != i)
                {
                    ComputeBone(b.ParentIndex);
                    Vector3 rotatedPos = Vector3.Transform(b.Position, _boneWorldRotations[b.ParentIndex]);
                    _boneWorldPositions[i] = _boneWorldPositions[b.ParentIndex] + rotatedPos;
                    _boneWorldRotations[i] = (_boneWorldRotations[b.ParentIndex] * localRot).Normalized();
                }
                else
                {
                    _boneWorldPositions[i] = b.Position;
                    _boneWorldRotations[i] = localRot;
                }

                visiting[i] = false;
                computed[i] = true;
            }

            for (int i = 0; i < count; i++)
                ComputeBone(i);
        }

        private Vector4 Remap(Vector4 raw, G1MBoneBindSet? bindSet, List<uint>? palette)
        {
            return new Vector4(
                ResolveLocalBoneIndex(raw.X, bindSet, palette),
                ResolveLocalBoneIndex(raw.Y, bindSet, palette),
                ResolveLocalBoneIndex(raw.Z, bindSet, palette),
                ResolveLocalBoneIndex(raw.W, bindSet, palette)
            );
        }

        private float ResolveLocalBoneIndex(float val, G1MBoneBindSet? bindSet, List<uint>? palette)
        {
            int idx = (int)Math.Round(val / 3.0f);
            if (bindSet != null && idx >= 0 && idx < bindSet.Binds.Count)
            {
                int localId = bindSet.Binds[idx].BoneId;
                if (localId >= 0 && localId < _data.Skeleton.Count)
                    return localId;
            }
            if (palette != null && idx >= 0 && idx < palette.Count)
            {
                int globalOrLocal = (int)palette[idx];
                if (_data.GlobalToLocalBone.TryGetValue(globalOrLocal, out int mappedLocal))
                    return mappedLocal;
                return globalOrLocal;
            }
            return idx;
        }

        private Vector3[] GetClothWorldPoints(INunoEntry entry)
        {
            Vector3[] worldPts = new Vector3[entry.ControlPoints.Count];
            if (_boneWorldPositions == null || _boneWorldPositions.Length == 0)
            {
                for (int i = 0; i < entry.ControlPoints.Count; i++)
                    worldPts[i] = entry.ControlPoints[i].Xyz;
                return worldPts;
            }

            int localParentIdx = (int)entry.ParentID;
            if (_data.GlobalToLocalBone.TryGetValue(localParentIdx, out int mapped))
                localParentIdx = mapped;
            else if (entry.ParentID < _data.BoneIDList.Length && _data.BoneIDList[entry.ParentID] != 0xFFFF)
                localParentIdx = _data.BoneIDList[entry.ParentID];

            if (localParentIdx < 0 || localParentIdx >= _boneWorldPositions.Length)
                localParentIdx = 0;

            Vector3 pPos = _boneWorldPositions[localParentIdx];
            Quaternion pRot = _boneWorldRotations[localParentIdx];

            for (int i = 0; i < entry.ControlPoints.Count; i++)
            {
                worldPts[i] = pPos + Vector3.Transform(entry.ControlPoints[i].Xyz, pRot);
            }
            return worldPts;
        }

        private Vector3[] GetNunoWorldPoints(uint nunoIndex)
            => GetClothWorldPoints(_data.NunoEntries[(int)nunoIndex]);
    }
}