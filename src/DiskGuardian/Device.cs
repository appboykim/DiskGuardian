using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace DiskGuardian
{
    // 소거 로직이 쓰는 장치. 시험에서는 가짜 장치로 바꿔 끼운다.
    interface IDevice : IDisposable
    {
        long Size { get; }
        int Sector { get; }
        int Transfer(bool write, long offset, IntPtr buf, int len);          // 0 또는 Win32 오류
        int Control(uint code, byte[] input, byte[] output, out int returned);
    }

    sealed class RawDevice : IDevice
    {
        private readonly SafeFileHandle h;
        public readonly Disk Info;

        public RawDevice(int number)
        {
            h = Native.Open(DiskScanner.DevicePath(number), Native.Read | Native.Write, Native.NoBuffering | Native.WriteThrough);
            if (h.IsInvalid) throw new EraseException("디스크를 열지 못했습니다. " + Native.Message(Marshal.GetLastWin32Error()));
            Info = DiskScanner.Describe(h, number);
            if (Info == null || Info.Size <= 0) { h.Dispose(); throw new EraseException("디스크 정보를 읽지 못했습니다."); }
        }

        public long Size { get { return Info.Size; } }
        public int Sector { get { return Info.Sector; } }
        public int Transfer(bool write, long offset, IntPtr buf, int len) { return Native.Transfer(h, write, offset, buf, len); }
        public int Control(uint code, byte[] input, byte[] output, out int returned) { return Native.Control(h, code, input, output, out returned); }
        public void Dispose() { h.Dispose(); }
    }

    // 상태 조회용. 이미 연 핸들을 빌려 쓴다.
    sealed class HandleDevice : IDevice
    {
        private readonly SafeFileHandle h;
        public HandleDevice(SafeFileHandle h) { this.h = h; }
        public long Size { get { return 0; } }
        public int Sector { get { return 0; } }
        public int Transfer(bool write, long offset, IntPtr buf, int len) { return 5; }
        public int Control(uint code, byte[] input, byte[] output, out int returned) { return Native.Control(h, code, input, output, out returned); }
        public void Dispose() { }
    }

    // SATA 명령 (IOCTL_ATA_PASS_THROUGH)
    static class Ata
    {
        public const byte Identify = 0xEC, SetPassword = 0xF1, ErasePrepare = 0xF3, EraseUnit = 0xF4, DisablePassword = 0xF6;
        // Windows PE 는 이 암호를 쓸 때만 ATA 보안 명령을 허용한다 (Microsoft 문서 "Security Group Commands")
        public const string WindowsPassword = "AutoATAWindowsString12345678901";

        // 성공하면 null, 실패하면 이유
        public static string Send(IDevice d, byte command, byte[] data, bool toDevice, uint timeoutSeconds)
        {
            bool x64 = IntPtr.Size == 8;
            int size = x64 ? 48 : 40, task = x64 ? 40 : 32;
            int len = data == null ? 0 : data.Length;
            var b = new byte[size + len];
            BitConverter.GetBytes((ushort)size).CopyTo(b, 0);
            BitConverter.GetBytes((ushort)(1 | (len == 0 ? 0 : toDevice ? 4 : 2))).CopyTo(b, 2);
            BitConverter.GetBytes(len).CopyTo(b, 8);
            BitConverter.GetBytes(timeoutSeconds).CopyTo(b, 12);
            BitConverter.GetBytes(size).CopyTo(b, x64 ? 24 : 20);
            if (len > 0) b[task + 1] = 1;
            b[task + 5] = 0xA0;
            b[task + 6] = command;
            if (toDevice && len > 0) data.CopyTo(b, size);
            int n;
            var o = new byte[b.Length];
            int e = d.Control(Native.AtaPassThrough, b, o, out n);
            if (e != 0) return Native.Message(e);
            if ((o[task + 6] & 0x21) != 0) return "디스크가 명령을 거부했습니다 (상태 " + o[task + 6].ToString("X2") + ", 오류 " + o[task].ToString("X2") + ")";
            if (!toDevice && len > 0) Array.Copy(o, size, data, 0, len);
            return null;
        }
    }

    class AtaSecurity
    {
        public bool Supported, Enabled, Locked, Frozen;
        public int Minutes; // 0 이면 디스크가 알려주지 않음

        public static AtaSecurity Read(IDevice d)
        {
            var id = new byte[512];
            return Ata.Send(d, Ata.Identify, id, false, 10) != null ? null : Parse(id);
        }

        internal static AtaSecurity Parse(byte[] id)
        {
            int w = BitConverter.ToUInt16(id, 128 * 2), t = BitConverter.ToUInt16(id, 89 * 2);
            return new AtaSecurity
            {
                Supported = (w & 1) != 0, Enabled = (w & 2) != 0, Locked = (w & 4) != 0, Frozen = (w & 8) != 0,
                Minutes = (t & 0x8000) != 0 ? (t & 0x7FFF) * 2 : (t & 0xFF) * 2
            };
        }

        public string Blocked()
        {
            if (!Supported) return "이 디스크는 Secure Erase 를 지원하지 않습니다";
            if (Enabled || Locked) return "디스크에 이미 ATA 암호가 걸려 있습니다";
            if (Frozen) return "BIOS 가 보안 명령을 잠갔습니다. PC 가 켜진 채로 SATA 전원을 다시 꽂거나 BIOS 설정을 바꾼 뒤 새로고침하세요";
            return null;
        }
    }

    static class Nvme
    {
        public static byte[] Query(IDevice d, int property, int type, int request, int len)
        {
            var b = new byte[48 + len];
            Put(b, 0, property); Put(b, 8, 3); Put(b, 12, type); Put(b, 16, request); Put(b, 24, 40); Put(b, 28, len);
            var o = new byte[b.Length];
            int n;
            if (d.Control(Native.StorageQueryProperty, b, o, out n) != 0) return null;
            int at = 8 + BitConverter.ToInt32(o, 24);
            if (at < 48 || at + len > o.Length) return null;
            var r = new byte[len];
            Array.Copy(o, at, r, 0, len);
            return r;
        }

        // 1 = Crypto Erase, 2 = Block Erase (SANICAP). 읽지 못하면 0
        public static int SanitizeSupport(IDevice d)
        {
            byte[] id = Query(d, 49, 1, 1, 4096);
            return id == null ? 0 : (int)(BitConverter.ToUInt32(id, 328) & 3);
        }

        // Sanitize 상태 로그: [0] 진행(0~65535), [1] 상태. 읽지 못하면 null
        public static int[] SanitizeStatus(IDevice d)
        {
            byte[] log = Query(d, 49, 2, 0x81, 512) ?? Query(d, 50, 2, 0x81, 512);
            return log == null ? null : new[] { (int)BitConverter.ToUInt16(log, 0), BitConverter.ToUInt16(log, 2) & 7 };
        }

        public static int Sanitize(IDevice d, bool block, uint timeoutSeconds)
        {
            var b = new byte[16];
            Put(b, 0, 16); Put(b, 4, 16);
            BitConverter.GetBytes(timeoutSeconds).CopyTo(b, 8);
            Put(b, 12, block ? 1 : 2);
            int n;
            return d.Control(Native.ReinitializeMedia, b, null, out n);
        }

        private static void Put(byte[] b, int at, int v) { BitConverter.GetBytes(v).CopyTo(b, at); }
    }
}
