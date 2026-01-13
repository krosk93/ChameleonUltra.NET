using System;
using ChameleonUltra.Helpers;

namespace ChameleonUltra.Models
{
    public class UltraFrame
    {
        public const int MAX_DATA_LEN = 512;
        public byte[] Buf { get; }

        public UltraFrame(byte[] buf)
        {
            Buf = buf;
        }

        public Cmd Cmd => (Cmd)Buf.ReadUInt16BE(2);
        public ushort StatusValue => Buf.ReadUInt16BE(4);
        public UltraResCode Status => (UltraResCode)StatusValue;
        public ushort DataLen => Buf.ReadUInt16BE(6);

        public byte[] Data
        {
            get
            {
                if (DataLen == 0) return Array.Empty<byte>();
                return Buf.Subarray(9, DataLen);
            }
        }

        public string ErrMsg
        {
            get
            {
                if (EnumHelpers.UltraErrMsg.TryGetValue(Status, out var msg))
                    return msg;
                return $"Unknown status code: {StatusValue}";
            }
        }
        
        public bool IsSuccess => Status == UltraResCode.HF_TAG_OK || Status == UltraResCode.DEVICE_SUCCESS || Status == UltraResCode.LF_TAG_OK;
    }

    public class DfuFrame
    {
        public byte[] Buf { get; }

        public DfuFrame(byte[] buf)
        {
            Buf = buf;
        }

        public int IsResp => Buf[0] == (byte)DfuOp.RESPONSE ? 1 : 0;
        public byte Op => Buf[IsResp];
        
        public DfuResCode Result
        {
            get
            {
                if (IsResp == 0) return DfuResCode.SUCCESS;
                if (Buf[2] == (byte)DfuResCode.EXT_ERROR) return (DfuResCode)Buf.ReadUInt16BE(2);
                return (DfuResCode)Buf[2];
            }
        }

        public byte[] Data
        {
            get
            {
                int start = IsResp == 1 ? 3 : 1;
                if (Buf.Length <= start) return Array.Empty<byte>();
                return Buf.Subarray(start, Buf.Length - start);
            }
        }

        public string? ErrMsg
        {
            get
            {
                if (Result == DfuResCode.SUCCESS) return null;
                if (EnumHelpers.DfuErrMsg.TryGetValue(Result, out var msg))
                    return msg;
                return $"Unknown DfuResCode: {Result}";
            }
        }
    }

    public static class ChecksumHelpers
    {
        public static byte CalcLrc(byte[] buf, int offset, int length)
        {
            int sum = 0;
            for (int i = 0; i < length; i++)
                sum += buf[offset + i];
            return (byte)((0x100 - sum) & 0xFF);
        }
    }
}
