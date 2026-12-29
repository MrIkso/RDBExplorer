namespace RDBExplorer.Core.Formats.G1M;

public struct G1MDrawWindow
{
    public G1MPrimitiveType PrimType;
    public uint VBStart;
    public uint VertexCount;
    public uint IBStart;
    public uint IndexCount;
}

public class G1MSubmeshInternal
{
    public int ID, VBRef, IBRef, BoneMapIndex, BoneIndex, ShaderParamIndex, MaterialIndex, TextureIndex;
    public uint Flags;
    public uint VBStart, VertexCount, IBStart, IndexCount;
    public G1MPrimitiveType PrimType;
    public List<G1MDrawWindow> DrawWindows = new();
}
