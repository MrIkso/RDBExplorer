namespace RDBExplorer.Core.Formats.G1M;
public class G1MMeshInternal
{
    public string Name = string.Empty;
    public int GroupIndex;
    public uint LOD;
    public uint Group;
    public G1MClothType ClothID;
    public uint ExternalID;
    public List<uint> SubmeshIndices = new(); // indexes в Submeshes[]
}
