using System;
using System.Collections.Generic;
using System.Text;

namespace RDBExplorer.Utils
{
    public static class BinaryWriterExtentions
    {
        public static void PadToAlignment(this BinaryWriter writer, int alignment)
        {
            long padding = (alignment - (writer.BaseStream.Position % alignment)) % alignment;
            for (int i = 0; i < padding; i++)
            {
                writer.Write((byte)0);
            }
        }

        public static void WritePadding(this BinaryWriter writer, int count)
        {
            if (count <= 0) 
                return;

            writer.Write(new byte[count]); 
            
        }

        public static void WriteVariableUInt(this BinaryWriter writer, ulong value, int byteCount)
        {
            switch (byteCount)
            {
                case 1:
                    writer.Write((byte)value);
                    break;
                case 2:
                    writer.Write((ushort)value);
                    break;
                case 4:
                    writer.Write((uint)value);
                    break;
                case 8:
                    writer.Write(value);
                    break;
                default:
                    for (int i = byteCount - 1; i >= 0; i--)
                    {
                        writer.Write((byte)((value >> (i * 8)) & 0xFF));
                    }
                    break;
            }
        }
    }
}
