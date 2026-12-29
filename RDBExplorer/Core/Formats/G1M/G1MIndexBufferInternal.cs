namespace RDBExplorer.Core.Formats.G1M;

public class G1MIndexBufferInternal
{
    public byte[] Data;
    public int Step; // bytes per index (1, 2 or 4)
    public uint Count;
    public G1MIndexBitWidth BitWidth => Step switch
    {
        1 => G1MIndexBitWidth.Bit8,
        4 => G1MIndexBitWidth.Bit32,
        _ => G1MIndexBitWidth.Bit16
    };
    public uint RestartIndex => BitWidth switch
    {
        G1MIndexBitWidth.Bit8 => 0xFFu,
        G1MIndexBitWidth.Bit32 => 0xFFFFFFFFu,
        _ => 0xFFFFu
    };

    public G1MIndexBufferInternal(byte[] d, int s)
    {
        Data = d;
        Step = s > 0 ? s : 2;
        Count = (uint)(Data.Length / Step);
    }

    public uint[] GetIndices(uint start, uint count)
    {
        var res = new uint[count];
        for (int i = 0; i < (int)count; i++)
        {
            int o = ((int)start + i) * Step;
            if (o < 0 || o + Step > Data.Length)
                break;

            res[i] = Step switch
            {
                1 => Data[o],
                4 => BitConverter.ToUInt32(Data, o),
                _ => BitConverter.ToUInt16(Data, o)
            };
        }
        return res;
    }
}
