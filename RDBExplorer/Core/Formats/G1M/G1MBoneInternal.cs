using OpenTK.Mathematics;

namespace RDBExplorer.Core.Formats.G1M;
public class G1MBoneInternal
{
    public string Name;
    public Vector3 Position;
    public Vector3 Scale;
    public Quaternion Rotation;
    public int ParentIndex;
    public float Length;
    public long FileOffset;
}
