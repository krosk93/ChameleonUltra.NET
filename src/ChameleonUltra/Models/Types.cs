using System;
using System.Collections.Generic;
using System.Linq;

namespace ChameleonUltra.Models
{
    public interface IChameleonPlugin
    {
        string Name { get; }
        // Task InstallAsync(PluginInstallContext context, object pluginOption);
    }

    public class BluetoothDataFilter
    {
        public byte[] DataPrefix { get; set; } = null!;
        public byte[] Mask { get; set; } = null!;
    }

    public class BluetoothLEScanFilter
    {
        public string Name { get; set; } = null!;
        public string NamePrefix { get; set; } = null!;
        public List<string> Services { get; set; } = new();
    }

    public class Hf14aTagInfo
    {
        public Hf14aAntiColl? AntiColl { get; set; }
        public string? NxpTypeBySak { get; set; }
        public Mf1PrngType? PrngType { get; set; }

        public static Hf14aTagInfo FromBuffer(byte[] buf)
        {
            var res = new Hf14aTagInfo();
            int offset = 0;
            if (buf.Length > offset)
            {
                res.AntiColl = Hf14aAntiColl.FromBuffer(buf, out int bytesRead);
                offset += bytesRead;
            }
            if (buf.Length >= offset + 1)
            {
                // NxpType (1 byte?) 
                // In JS: res.nxpTypeBySak = NxpTypeBySak.get(buf[offset++])
                res.NxpTypeBySak = buf[offset++].ToString(); // Placeholder for actual lookup
            }
            if (buf.Length >= offset + 1)
            {
                res.PrngType = (Mf1PrngType)buf[offset++];
            }
            return res;
        }
    }

    public class HidProxTag
    {
        public HidProxFormat Format { get; set; }
        public int Fc { get; set; }
        public long Cn { get; set; }
        public int Il { get; set; }
        public int Oem { get; set; }
    }

    public class Mf1EmuData
    {
        public Hf14aAntiColl AntiColl { get; set; } = null!;
        public Mf1EmuSettings Settings { get; set; } = null!;
        public byte[] Body { get; set; } = null!;
    }

    public class Mf1AcquireStaticEncryptedNestedRes
    {
        public uint Uid { get; set; }
        public List<Mf1AcquireStaticEncryptedNestedItem> Atks { get; set; } = new();
    }

    public class Mf1AcquireStaticEncryptedNestedItem
    {
        public int Sector { get; set; }
        public Mf1KeyType KeyType { get; set; }
        public uint Nt { get; set; }
        public uint NtEnc { get; set; }
        public byte Par { get; set; }
    }

    public class SlotSettings
    {
        public int Activated { get; set; }
        public List<SlotGroupSetting> Group { get; set; } = new();
    }

    public class SlotGroupSetting
    {
        public bool HfIsEnable { get; set; }
        public TagType HfTagType { get; set; }
        public bool LfIsEnable { get; set; }
        public TagType LfTagType { get; set; }
    }

    // Decoder Classes (from decoder.ts)

    public class SlotInfo
    {
        public TagType HfTagType { get; set; }
        public TagType LfTagType { get; set; }

        public static List<SlotInfo> FromCmd1019(byte[] buf)
        {
            if (buf.Length != 32) throw new ArgumentException("Buffer must be 32 bytes");
            var result = new List<SlotInfo>();
            for (int i = 0; i < 8; i++)
            {
                int offset = i * 4;
                ushort hf = (ushort)((buf[offset] << 8) | buf[offset + 1]);
                ushort lf = (ushort)((buf[offset + 2] << 8) | buf[offset + 3]);
                result.Add(new SlotInfo { HfTagType = (TagType)hf, LfTagType = (TagType)lf });
            }
            return result;
        }
    }

    public class SlotFreqIsEnable
    {
        public bool Hf { get; set; }
        public bool Lf { get; set; }

        public static List<SlotFreqIsEnable> FromCmd1023(byte[] buf)
        {
            if (buf.Length != 16) throw new ArgumentException("Buffer must be 16 bytes");
            var result = new List<SlotFreqIsEnable>();
            for (int i = 0; i < 8; i++)
            {
                int offset = i * 2;
                result.Add(new SlotFreqIsEnable { Hf = buf[offset] != 0, Lf = buf[offset + 1] != 0 });
            }
            return result;
        }
    }

    public class BatteryInfo
    {
        public ushort Voltage { get; set; }
        public byte Level { get; set; }

        public static BatteryInfo FromCmd1025(byte[] buf)
        {
            if (buf.Length != 3) throw new ArgumentException("Buffer must be 3 bytes");
            return new BatteryInfo
            {
                Voltage = (ushort)((buf[0] << 8) | buf[1]),
                Level = buf[2]
            };
        }
    }

    public class DeviceSettings
    {
        public byte Version { get; set; }
        public AnimationMode Animation { get; set; }
        public ButtonAction[] ButtonPressAction { get; set; } = null!;
        public ButtonAction[] ButtonLongPressAction { get; set; } = null!;
        public bool BlePairingMode { get; set; }
        public string BlePairingKey { get; set; } = null!;

        public static DeviceSettings FromCmd1034(byte[] buf)
        {
            if (buf.Length != 13) throw new ArgumentException("Buffer must be 13 bytes");
            return new DeviceSettings
            {
                Version = buf[0],
                Animation = (AnimationMode)buf[1],
                ButtonPressAction = new[] { (ButtonAction)buf[2], (ButtonAction)buf[3] },
                ButtonLongPressAction = new[] { (ButtonAction)buf[4], (ButtonAction)buf[5] },
                BlePairingMode = buf[6] != 0,
                BlePairingKey = System.Text.Encoding.ASCII.GetString(buf, 7, 6)
            };
        }
    }

    public class Hf14aAntiColl
    {
        public byte[] Uid { get; set; } = null!;
        public byte[] Atqa { get; set; } = null!;
        public byte[] Sak { get; set; } = null!;
        public byte[] Ats { get; set; } = null!;

        public static Hf14aAntiColl FromBuffer(byte[] buf, out int bytesRead)
        {
            int uidLen = buf[0];
            byte[] uid = new byte[uidLen];
            Array.Copy(buf, 1, uid, 0, uidLen);
            byte[] atqa = new byte[2];
            Array.Copy(buf, uidLen + 1, atqa, 0, 2);
            byte[] sak = new byte[1];
            sak[0] = buf[uidLen + 3];
            int atsLen = buf[uidLen + 4];
            byte[] ats = new byte[atsLen];
            Array.Copy(buf, uidLen + 5, ats, 0, atsLen);
            bytesRead = uidLen + atsLen + 5;
            return new Hf14aAntiColl { Uid = uid, Atqa = atqa, Sak = sak, Ats = ats };
        }

        public static List<Hf14aAntiColl> FromCmd2000(byte[] buf)
        {
            var tags = new List<Hf14aAntiColl>();
            int offset = 0;
            while (offset < buf.Length)
            {
                int bytesRead;
                var remaining = new byte[buf.Length - offset];
                Array.Copy(buf, offset, remaining, 0, buf.Length - offset);
                tags.Add(FromBuffer(remaining, out bytesRead));
                offset += bytesRead;
            }
            return tags;
        }
    }

    public class Mf1AcquireStaticNestedRes
    {
        public byte[] Uid { get; set; } = null!;
        public List<Mf1StaticNestedItem> Atks { get; set; } = new();

        public class Mf1StaticNestedItem
        {
            public byte[] Nt1 { get; set; } = null!;
            public byte[] Nt2 { get; set; } = null!;
        }

        public static Mf1AcquireStaticNestedRes FromCmd2003(byte[] buf)
        {
            byte[] uid = new byte[4];
            Array.Copy(buf, 0, uid, 0, 4);
            var atks = new List<Mf1StaticNestedItem>();
            for (int i = 4; i <= buf.Length - 8; i += 8)
            {
                byte[] nt1 = new byte[4];
                byte[] nt2 = new byte[4];
                Array.Copy(buf, i, nt1, 0, 4);
                Array.Copy(buf, i + 4, nt2, 0, 4);
                atks.Add(new Mf1StaticNestedItem { Nt1 = nt1, Nt2 = nt2 });
            }
            return new Mf1AcquireStaticNestedRes { Uid = uid, Atks = atks };
        }
    }

    public class Mf1DarksideRes
    {
        public DarksideStatus Status { get; set; }
        public byte[] Uid { get; set; } = null!;
        public byte[] Nt { get; set; } = null!;
        public byte[] Par { get; set; } = null!;
        public byte[] Ks { get; set; } = null!;
        public byte[] Nr { get; set; } = null!;
        public byte[] Ar { get; set; } = null!;

        public static Mf1DarksideRes FromCmd2004(byte[] buf)
        {
            if (buf.Length != 1 && buf.Length != 33) throw new ArgumentException("Buffer must be 1 or 33 bytes");
            var res = new Mf1DarksideRes { Status = (DarksideStatus)buf[0] };
            if (buf.Length == 33)
            {
                res.Uid = new byte[4]; Array.Copy(buf, 1, res.Uid, 0, 4);
                res.Nt = new byte[4]; Array.Copy(buf, 5, res.Nt, 0, 4);
                res.Par = new byte[8]; Array.Copy(buf, 9, res.Par, 0, 8);
                res.Ks = new byte[8]; Array.Copy(buf, 17, res.Ks, 0, 8);
                res.Nr = new byte[4]; Array.Copy(buf, 25, res.Nr, 0, 4);
                res.Ar = new byte[4]; Array.Copy(buf, 29, res.Ar, 0, 4);
            }
            return res;
        }
    }

    public class Mf1NtDistanceRes
    {
        public byte[] Uid { get; set; } = null!;
        public byte[] Dist { get; set; } = null!;

        public static Mf1NtDistanceRes FromCmd2005(byte[] buf)
        {
            if (buf.Length != 8) throw new ArgumentException("Buffer must be 8 bytes");
            byte[] uid = new byte[4]; Array.Copy(buf, 0, uid, 0, 4);
            byte[] dist = new byte[4]; Array.Copy(buf, 4, dist, 0, 4);
            return new Mf1NtDistanceRes { Uid = uid, Dist = dist };
        }
    }

    public class Mf1NestedRes
    {
        public uint Nt1 { get; set; }
        public uint Nt2 { get; set; }
        public byte Par { get; set; }

        public static List<Mf1NestedRes> FromCmd2006(byte[] buf)
        {
            var result = new List<Mf1NestedRes>();
            for (int i = 0; i <= buf.Length - 9; i += 9)
            {
                result.Add(new Mf1NestedRes
                {
                    Nt1 = (uint)((buf[i] << 24) | (buf[i + 1] << 16) | (buf[i + 2] << 8) | buf[i + 3]),
                    Nt2 = (uint)((buf[i + 4] << 24) | (buf[i + 5] << 16) | (buf[i + 6] << 8) | buf[i + 7]),
                    Par = buf[i + 8]
                });
            }
            return result;
        }
    }

    public class Mf1CheckKeysOfSectorsRes
    {
        public byte[] Found { get; set; } = null!;
        public List<byte[]> SectorKeys { get; set; } = new();

        public static Mf1CheckKeysOfSectorsRes FromCmd2012(byte[] buf)
        {
            if (buf.Length != 490) throw new ArgumentException("Buffer must be 490 bytes");
            byte[] found = new byte[10];
            Array.Copy(buf, 0, found, 0, 10);
            var keys = new List<byte[]>();
            for (int i = 10; i <= buf.Length - 6; i += 6)
            {
                byte[] key = new byte[6];
                Array.Copy(buf, i, key, 0, 6);
                keys.Add(key);
            }
            return new Mf1CheckKeysOfSectorsRes { Found = found, SectorKeys = keys };
        }
    }

    public class Mf1DetectionLog
    {
        public byte Block { get; set; }
        public bool IsKeyB { get; set; }
        public bool IsNested { get; set; }
        public byte[] Uid { get; set; } = null!;
        public byte[] Nt { get; set; } = null!;
        public byte[] Nr { get; set; } = null!;
        public byte[] Ar { get; set; } = null!;

        public static Mf1DetectionLog FromBuffer(byte[] buf)
        {
            if (buf.Length != 18) throw new ArgumentException("Buffer must be 18 bytes");
            byte flags = buf[1];
            return new Mf1DetectionLog
            {
                Block = buf[0],
                IsKeyB = (flags & 1) != 0,
                IsNested = (flags & 2) != 0,
                Uid = new byte[4], // assuming 4 byte UID
                Nt = new byte[4],
                Nr = new byte[4],
                Ar = new byte[4]
            };
            // Need to fix the parsing logic here to match JS's readBitLSB
            // The JS code uses: this.isKeyB = flags.readBitLSB(0) === 1
        }
    }

    public class Mf1EmuSettings
    {
        public bool Detection { get; set; }
        public bool Gen1a { get; set; }
        public bool Gen2 { get; set; }
        public bool AntiColl { get; set; }
        public Mf1EmuWriteMode Write { get; set; }

        public static Mf1EmuSettings FromCmd4009(byte[] buf)
        {
            if (buf.Length != 5) throw new ArgumentException("Buffer must be 5 bytes");
            return new Mf1EmuSettings
            {
                Detection = buf[0] != 0,
                Gen1a = buf[1] != 0,
                Gen2 = buf[2] != 0,
                AntiColl = buf[3] != 0,
                Write = (Mf1EmuWriteMode)buf[4]
            };
        }
    }

    public class MfuEmuSettings
    {
        public bool Detection { get; set; }
        public bool Uid { get; set; }
        public MfuEmuWriteMode Write { get; set; }

        public static MfuEmuSettings FromCmd4037(byte[] buf)
        {
            if (buf.Length != 3) throw new ArgumentException("Buffer must be 3 bytes");
            return new MfuEmuSettings
            {
                Detection = buf[0] != 0,
                Uid = buf[1] != 0,
                Write = (MfuEmuWriteMode)buf[2]
            };
        }
    }

    public class Mf1AcquireHardNestedRes
    {
        public uint Nt { get; set; }
        public uint NtEnc { get; set; }
        public byte Par { get; set; }

        public static List<Mf1AcquireHardNestedRes> FromCmd2013(byte[] buf)
        {
            var result = new List<Mf1AcquireHardNestedRes>();
            for (int i = 0; i <= buf.Length - 9; i += 9)
            {
                result.Add(new Mf1AcquireHardNestedRes
                {
                    Nt = (uint)((buf[i] << 24) | (buf[i + 1] << 16) | (buf[i + 2] << 8) | buf[i + 3]),
                    NtEnc = (uint)((buf[i + 4] << 24) | (buf[i + 5] << 16) | (buf[i + 6] << 8) | buf[i + 7]),
                    Par = buf[i + 8]
                });
            }
            return result;
        }
    }

    public class HidProxScanRes : HidProxTag
    {
        public static HidProxScanRes FromCmd3002(byte[] buf)
        {
            if (buf.Length != 13) throw new ArgumentException("Buffer must be 13 bytes");
            // !BIBIBH
            return new HidProxScanRes
            {
                Format = (HidProxFormat)buf[0],
                Fc = (buf[1] << 24) | (buf[2] << 16) | (buf[3] << 8) | buf[4],
                Cn = ((long)buf[5] << 32) | ((long)buf[6] << 24) | ((long)buf[7] << 16) | ((long)buf[8] << 8) | buf[9],
                Il = buf[10],
                Oem = (ushort)((buf[11] << 8) | buf[12])
            };
        }
    }
}
