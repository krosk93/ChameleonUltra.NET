using System;
using System.Buffers.Binary;

namespace ChameleonUltra.Helpers
{
    public static class BufferExtensions
    {
        public static ushort ReadUInt16BE(this byte[] buf, int offset)
        {
            return BinaryPrimitives.ReadUInt16BigEndian(buf.AsSpan(offset));
        }

        public static uint ReadUInt32BE(this byte[] buf, int offset)
        {
            return BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(offset));
        }

        public static ulong ReadUIntBE(this byte[] buf, int offset, int length)
        {
            ulong val = 0;
            for (int i = 0; i < length; i++)
            {
                val = (val << 8) | buf[offset + i];
            }
            return val;
        }

        public static void WriteUIntBE(this byte[] buf, ulong val, int offset, int length)
        {
            for (int i = length - 1; i >= 0; i--)
            {
                buf[offset + i] = (byte)(val & 0xFF);
                val >>= 8;
            }
        }

        public static int ReadBitLSB(this byte[] buf, int bitPos)
        {
            int bytePos = bitPos / 8;
            int bitOffset = bitPos % 8;
            return (buf[bytePos] >> bitOffset) & 1;
        }

        public static int ReadBitMSB(this byte[] buf, int bitPos)
        {
            int bytePos = bitPos / 8;
            int bitOffset = 7 - (bitPos % 8);
            return (buf[bytePos] >> bitOffset) & 1;
        }

        public static int ReadBitLSB(this byte b, int bitOffset)
        {
            return (b >> bitOffset) & 1;
        }

        public static int ReadBitMSB(this byte b, int bitOffset)
        {
            return (b >> (7 - bitOffset)) & 1;
        }

        public static int ReadBit(this uint val, int bitOffset)
        {
            return (int)((val >> bitOffset) & 1);
        }

        public static byte[] Subarray(this byte[] buf, int start, int length)
        {
            byte[] result = new byte[length];
            Array.Copy(buf, start, result, 0, length);
            return result;
        }

        public static byte[][] Chunk(this byte[] buf, int size)
        {
            int count = buf.Length / size;
            byte[][] result = new byte[count][];
            for (int i = 0; i < count; i++)
            {
                result[i] = buf.Subarray(i * size, size);
            }
            return result;
        }
    }
}
