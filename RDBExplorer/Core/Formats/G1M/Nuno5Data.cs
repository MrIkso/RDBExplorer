using OpenTK.Mathematics;
using System.Runtime.InteropServices;
namespace RDBExplorer.Core.Formats.G1M;
public interface INunoEntry
{
    uint ParentID { get; }
    string SourceSection { get; }
    G1MClothSubsectionType SubsectionType { get; }
    int EntryIndex { get; }
    List<Vector4> ControlPoints { get; }
    List<NunInfluence> Influences { get; }
    List<ClothPhysicsBone> PhysicsBones { get; }
}

public struct ClothPhysicsBone
{
    public int BoneId;
    public Vector3 Position;
}

public struct NunInfluence
{
    public int P1, P2, P3, P4;
    public float P5, P6;
    public int? ExtraValue;

    public NunInfluence(Nuno5Influence n5)
    {
        P1 = n5.P1;
        P2 = n5.P2;
        P3 = n5.P3;
        P4 = n5.P4;
        P5 = n5.P5;
        P6 = 0;
        ExtraValue = n5.P5;
    }
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct Nuno5Influence
{
    public int P1, P2, P3, P4;
    public int P5; // 20 bytes (extra_value in Cleanrot)
}

public class Nuno1Data : INunoEntry
{
    public uint ParentID { get; set; }
    public string SourceSection { get; set; } = "NUNO";
    public G1MClothSubsectionType SubsectionType { get; set; } = G1MClothSubsectionType.Nuno1;
    public int EntryIndex { get; set; }
    public uint AssociationSignature { get; set; }
    public uint JointMapIndex { get; set; }
    public List<Vector4> ControlPoints { get; set; } = new List<Vector4>();
    public List<NunInfluence> Influences { get; set; } = new List<NunInfluence>();
    public List<ClothPhysicsBone> PhysicsBones { get; set; } = new List<ClothPhysicsBone>();
}

public class Nuno2Data : INunoEntry
{
    public uint ParentID { get; set; }
    public string SourceSection { get; set; } = "NUNO";
    public G1MClothSubsectionType SubsectionType { get; set; } = G1MClothSubsectionType.Nuno2;
    public int EntryIndex { get; set; }
    public List<Vector4> ControlPoints { get; set; } = new List<Vector4>();
    public List<NunInfluence> Influences { get; set; } = new List<NunInfluence>();
    public List<ClothPhysicsBone> PhysicsBones { get; set; } = new List<ClothPhysicsBone>();
}

public class Nuno3Data : INunoEntry
{
    public uint ParentID { get; set; }
    public string SourceSection { get; set; } = "NUNO";
    public G1MClothSubsectionType SubsectionType { get; set; } = G1MClothSubsectionType.Nuno3;
    public int EntryIndex { get; set; }
    public List<Vector4> ControlPoints { get; set; } = new List<Vector4>();
    public List<NunInfluence> Influences { get; set; } = new List<NunInfluence>();
    public List<ClothPhysicsBone> PhysicsBones { get; set; } = new List<ClothPhysicsBone>();
}

public struct Nuno5SubsetRun
{
    public uint SourceEntryId;
    public uint Unknown;
    public uint Count;
    public uint SrcStart;
    public uint DstStart;
}

public class Nuno5Data : INunoEntry
{
    public uint ParentID { get; set; }
    public string SourceSection { get; set; } = "NUNO";
    public G1MClothSubsectionType SubsectionType { get; set; } = G1MClothSubsectionType.Nuno5;
    public int EntryIndex { get; set; }
    public List<Vector4> ControlPoints { get; set; } = new List<Vector4>();
    public List<NunInfluence> Influences { get; set; } = new List<NunInfluence>();
    public List<ClothPhysicsBone> PhysicsBones { get; set; } = new List<ClothPhysicsBone>();
    public uint EntryID { get; set; }
    public ushort EntryIdFlag { get; set; }
    public int ParentSetID { get; set; } = -1;
    public List<Nuno5SubsetRun> SubsetRuns { get; set; } = new();
    public int[]? SubsetControlPointMap { get; set; }
}

public class Nunv1Data : INunoEntry
{
    public uint ParentID { get; set; }
    public string SourceSection { get; set; } = "NUNV";
    public G1MClothSubsectionType SubsectionType { get; set; } = G1MClothSubsectionType.Nunv1;
    public int EntryIndex { get; set; }
    public uint AssociationSignature { get; set; }
    public uint JointMapIndex { get; set; }
    public List<Vector4> ControlPoints { get; set; } = new List<Vector4>();
    public List<NunInfluence> Influences { get; set; } = new List<NunInfluence>();
    public List<ClothPhysicsBone> PhysicsBones { get; set; } = new List<ClothPhysicsBone>();
}

public class Nuns1Data : INunoEntry
{
    public uint ParentID { get; set; }
    public string SourceSection { get; set; } = "NUNS";
    public G1MClothSubsectionType SubsectionType { get; set; } = G1MClothSubsectionType.Nuns1;
    public int EntryIndex { get; set; }
    public List<Vector4> ControlPoints { get; set; } = new List<Vector4>();
    public List<NunInfluence> Influences { get; set; } = new List<NunInfluence>();
    public List<ClothPhysicsBone> PhysicsBones { get; set; } = new List<ClothPhysicsBone>();
}
