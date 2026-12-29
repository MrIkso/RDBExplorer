namespace RDBExplorer.Core.Formats.G1M;

public enum G1MSectionMagic : uint
{
    G1M_ = 0x47314D5F,
    G1MF = 0x47314D46,
    G1MS = 0x47314D53,
    G1MG = 0x47314D47,
    G1MM = 0x47314D4D,
    NUNO = 0x4E554E4F,
    NUNO_Reversed = 0x4F4E554E,
    NUNV = 0x4E554E56,
    NUNS = 0x4E554E53,
    COLL = 0x434F4C4C,
    SOFT = 0x534F4654,
    HAIR = 0x48414952,
    EXTR = 0x45585452
}

public enum G1MGSectionType : ushort
{
    GeometrySockets = 1,
    Materials = 2,
    ShaderParams = 3,
    VertexBuffers = 4,
    VertexAttributes = 5,
    JointPalettes = 6,
    IndexBuffers = 7,
    Submeshes = 8,
    MeshGroups = 9,
    NunoSimulationVertices = 10,
    PhysicsVertexIndices = 11,
    PhysicsConstraints = 12,
    SpringData = 13,
    CollisionDistance = 14,
    PhysicsBoneMap = 15,
    WindInfluence = 16,
    SoftBodyShapes = 17,
    SecondaryPhysicsMap = 18,
    ExtendedPhysics = 19,
    DirectionalVectors = 20,
    SimpleFlags = 21,
    DoubleIndices = 22
}

public enum G1MPrimitiveType : uint
{
    Quad = 1,
    Triangle = 3,
    TriangleStrip = 4
}

public enum G1MShaderParamType : ushort
{
    Unknown = 0,
    Float = 1,
    Float2 = 2,
    Float3 = 3,
    Float4 = 4,
    Int = 5
}

public enum G1MIndexBitWidth : uint
{
    Bit8 = 8,
    Bit16 = 16,
    Bit32 = 32
}

public enum G1MClothType : ushort
{
    None = 0,
    Nuno1 = 1,
    Nuno2 = 2,
    Nuno3 = 3,
    Nuno4 = 4,
    Nuno5 = 5,
    Nuns = 6
}

public enum G1MClothSubsectionType : uint
{
    Nuno1 = 0x00030001,
    Nuno2 = 0x00030002,
    Nuno3 = 0x00030003,
    Nuno4 = 0x00030004,
    Nuno5 = 0x00030005,
    Nunv1 = 0x00050001,
    Nuns1 = 0x00060001
}

public enum G1MSoftSubsectionType : uint
{
    NodeEntries = 0x00080001
}

