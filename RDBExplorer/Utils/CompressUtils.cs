using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace RDBExplorer.Utils
{
    public static class CompressUtils
    {
        private const int ChunkBlockSize = 16 * 1024;   // 16 KiB raw block before compression
      
        public static byte[] DecompressZlibChunk(byte[] compressedData, int decompressedSize)
        {
            using (var msInput = new MemoryStream(compressedData))
            using (var msOutput = new MemoryStream(decompressedSize))
            {
                using (var zlib = new ZLibStream(msInput, CompressionMode.Decompress))
                {
                    zlib.CopyTo(msOutput);
                }
                return msOutput.ToArray();
            }
        }

        /// <summary>
        /// Decompresses a sequential chunked-zlib container used inside LFMB (.bin) archives.
        /// </summary>
        /// <param name="raw">Entry payload as stored in the archive (entry.Size bytes).</param>
        /// <param name="uncompressedDataSize">Entry.UncompressedSize from the archive table.</param>
        /// <param name="comp">Entry.IsCompressed != 0.</param>
        public static byte[] DecompressAssetsBin(byte[] raw, long uncompressedDataSize)
        {
            if (raw == null)
                throw new ArgumentNullException(nameof(raw));

            using var output = new MemoryStream();
            int pos = 0;

            while (output.Length < uncompressedDataSize)
            {
                // Need at least the 4-byte header to continue (pos + 4 <= len(raw))
                if (pos + 4 > raw.Length)
                    break;

                uint header = BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(pos));
                pos += 4;

                int csize = (int)(header & 0x7FFF);
                if (csize == 0)
                    break; // terminator chunk

               
                if (pos + csize > raw.Length)
                    csize = raw.Length - pos;

                if ((header & 0x8000) != 0)
                {
                    // zlib chunk: decompress as much as the stream yields
                    using (var msInput = new MemoryStream(raw, pos, csize, writable: false))
                    using (var zlib = new ZLibStream(msInput, CompressionMode.Decompress))
                    {
                        zlib.CopyTo(output);
                        if (output.Length == 0)
                            throw new InvalidDataException($"Zlib chunk at offset {pos - 4} produced no data (truncated stream?).");
                    }
                }
                else
                {
                    // raw (stored) chunk: copy as-is
                    output.Write(raw, pos, csize);
                }

                pos += csize;

                // align to 16 bytes
                pos = (pos + 15) & ~15;
            }

            if (output.Length != uncompressedDataSize)
                throw new InvalidDataException($"Decompressed size mismatch: got {output.Length}, expected {uncompressedDataSize}.");

            return output.ToArray();
        }

        /// <summary>
        /// Compressed only when zlib actually saves space and the result fits 15 bits;
        /// otherwise the block is stored raw. Every block is padded to 16 bytes.
        /// </summary>
        public static byte[] CompressAssetsBin(byte[] data)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));

            using var output = new MemoryStream();
            Span<byte> header = stackalloc byte[4];

            for (int i = 0; i < data.Length; i += ChunkBlockSize)
            {
                int blockSize = Math.Min(ChunkBlockSize, data.Length - i);

                byte[] compressed;
                using (var msTemp = new MemoryStream())
                {
                    using (var zlib = new ZLibStream(msTemp, CompressionLevel.Optimal, leaveOpen: true))
                    {
                        zlib.Write(data, i, blockSize);
                    }
                    compressed = msTemp.ToArray();
                }

                if (compressed.Length < blockSize && compressed.Length < 0x7FFF)
                {
                    BinaryPrimitives.WriteUInt32LittleEndian(header, 0x8000 | (uint)compressed.Length);
                    output.Write(header);
                    output.Write(compressed, 0, compressed.Length);
                }
                else
                {
                    // zlib gave no win (or result too big for the 15-bit size field) -> store raw
                    BinaryPrimitives.WriteUInt32LittleEndian(header, (uint)blockSize);
                    output.Write(header);
                    output.Write(data, i, blockSize);
                }

                int pad = (16 - (int)(output.Length % 16)) % 16;
                if (pad > 0)
                    output.Write(new byte[pad], 0, pad);
            }

            return output.ToArray();
        }
    }
}
