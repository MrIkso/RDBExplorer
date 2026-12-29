using OpenTK.Mathematics;

namespace RDBExplorer.Core.Formats.G1M;

// Vertex Buffer helper
public class G1MVertexBufferInternal
{
    public byte[] Data;
    public int Stride;
    public int VertexCount;
    public uint Unknown0;
    public uint Unknown1;

    public G1MVertexBufferInternal(byte[] bufferData, int stride)
    {
        Data = bufferData;
        Stride = stride;
        VertexCount = stride > 0 ? bufferData.Length / stride : 0;
    }

    public Vector3 ReadVec3(int o, G1MDataFormat fmt)
    {
        if (fmt == G1MDataFormat.R16G16_FLOAT || fmt == G1MDataFormat.R16G16B16A16_FLOAT)
            return new Vector3(ReadHalf(o), ReadHalf(o + 2), ReadHalf(o + 4));

        if (fmt == G1MDataFormat.R16G16B16A16_UINT)
            return new Vector3(
                ReadInt16(o),
                ReadInt16(o + 2),
                ReadInt16(o + 4));

        return new Vector3(ReadFloat(o), ReadFloat(o + 4), ReadFloat(o + 8));
    }

    public Vector2 ReadVec2(int o, G1MDataFormat fmt)
    {
        if (fmt == G1MDataFormat.R16G16_FLOAT || fmt == G1MDataFormat.R16G16B16A16_FLOAT)
            return new Vector2(ReadHalf(o), ReadHalf(o + 2));
        return new Vector2(ReadFloat(o), ReadFloat(o + 4));
    }

    public Vector4 ReadVec4(int offset, EG1MGVADatatype fmt)
    {
        switch (fmt)
        {
            case EG1MGVADatatype.VADataType_Float_x1:
                return new Vector4(ReadFloat(offset), 0f, 0f, 1f);

            case EG1MGVADatatype.VADataType_Float_x2:
                return new Vector4(ReadFloat(offset), ReadFloat(offset + 4), 0f, 1f);

            case EG1MGVADatatype.VADataType_Float_x3:
                return new Vector4(ReadFloat(offset), ReadFloat(offset + 4), ReadFloat(offset + 8), 1f);

            case EG1MGVADatatype.VADataType_Float_x4:
                return new Vector4(ReadFloat(offset), ReadFloat(offset + 4), ReadFloat(offset + 8), ReadFloat(offset + 12));

            case EG1MGVADatatype.VADataType_UByte_x4:
                return new Vector4(ReadByte(offset), ReadByte(offset + 1), ReadByte(offset + 2), ReadByte(offset + 3));

            case EG1MGVADatatype.VADataType_UShort_x4:
                return new Vector4(
                    ReadUInt16(offset) / 65535.0f,
                    ReadUInt16(offset + 2) / 65535.0f,
                    ReadUInt16(offset + 4) / 65535.0f,
                    ReadUInt16(offset + 6) / 65535.0f);

            case EG1MGVADatatype.VADataType_UInt_x4:
                return new Vector4(
                    ReadUInt32(offset),
                    ReadUInt32(offset + 4),
                    ReadUInt32(offset + 8),
                    ReadUInt32(offset + 12));

            case EG1MGVADatatype.VADataType_NormUByte_x4:
                return new Vector4(
                    ReadByte(offset) / 255f,
                    ReadByte(offset + 1) / 255f,
                    ReadByte(offset + 2) / 255f,
                    ReadByte(offset + 3) / 255f);

            case EG1MGVADatatype.VADataType_HalfFloat_x2:
                return new Vector4(ReadHalf(offset), ReadHalf(offset + 2), 0f, 1f);

            case EG1MGVADatatype.VADataType_HalfFloat_x4:
                return new Vector4(ReadHalf(offset), ReadHalf(offset + 2), ReadHalf(offset + 4), ReadHalf(offset + 6));

            default:
                return new Vector4(ReadFloat(offset), ReadFloat(offset + 4), ReadFloat(offset + 8), ReadFloat(offset + 12));
        }
    }

    public Vector4 ReadVec4Raw(int offset, EG1MGVADatatype fmt)
    {
        if (fmt == EG1MGVADatatype.VADataType_UShort_x4)
        {
            return new Vector4(
                ReadUInt16(offset),
                ReadUInt16(offset + 2),
                ReadUInt16(offset + 4),
                ReadUInt16(offset + 6));
        }

        return ReadVec4(offset, fmt);
    }

    private byte ReadByte(int o)
        => (o >= 0 && o < Data.Length) ? Data[o] : (byte)0;

    private short ReadInt16(int o)
        => (o >= 0 && o + 2 <= Data.Length) ? BitConverter.ToInt16(Data, o) : (short)0;

    private ushort ReadUInt16(int o)
        => (o >= 0 && o + 2 <= Data.Length) ? BitConverter.ToUInt16(Data, o) : (ushort)0;

    private uint ReadUInt32(int o)
        => (o >= 0 && o + 4 <= Data.Length) ? BitConverter.ToUInt32(Data, o) : 0u;

    private float ReadFloat(int o)
        => (o >= 0 && o + 4 <= Data.Length) ? BitConverter.ToSingle(Data, o) : 0f;

    private float ReadHalf(int o)
    {
        if (o < 0 || o + 2 > Data.Length)
            return 0f;
        ushort h = BitConverter.ToUInt16(Data, o);
        return (float)BitConverter.UInt16BitsToHalf(h);
    }
}
