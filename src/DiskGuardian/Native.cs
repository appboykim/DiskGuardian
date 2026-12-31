using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace DiskGuardian
{
    static class Native
    {
        public const uint Read = 0x80000000, Write = 0x40000000;
        public const uint NoBuffering = 0x20000000, WriteThrough = 0x80000000;
        public const uint OpenExisting = 3, CreateAlways = 2;

        public const uint StorageQueryProperty = 0x2D1400, DiskGeometryEx = 0x700A0, VolumeExtents = 0x560000;
        public const uint SmartReceive = 0x7C088, DeleteLayout = 0x7C100, UpdateProperties = 0x70140;
        public const uint LockVolume = 0x90018, DismountVolume = 0x90020;
        public const uint ReinitializeMedia = 0x2D9640, AtaPassThrough = 0x4D02C;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint mode, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] input, int inLen, byte[] output, int outLen, out int returned, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadFile(SafeFileHandle h, IntPtr buf, int len, out int done, ref NativeOverlapped ov);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteFile(SafeFileHandle h, IntPtr buf, int len, out int done, ref NativeOverlapped ov);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr FindFirstVolume(StringBuilder name, int len);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool FindNextVolume(IntPtr h, StringBuilder name, int len);
        [DllImport("kernel32.dll")]
        public static extern bool FindVolumeClose(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool GetVolumePathNamesForVolumeName(string volume, char[] names, int len, out int returned);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern int QueryDosDevice(string name, StringBuilder target, int len);
        [DllImport("kernel32.dll")]
        public static extern uint SetThreadExecutionState(uint flags);

        public static SafeFileHandle Open(string path, uint access, uint flags)
        {
            return CreateFile(path, access, 3, IntPtr.Zero, OpenExisting, flags, IntPtr.Zero);
        }

        // 성공하면 0, 실패하면 Win32 오류 번호
        public static int Control(SafeFileHandle h, uint code, byte[] input, byte[] output, out int returned)
        {
            bool ok = DeviceIoControl(h, code, input, input == null ? 0 : input.Length, output, output == null ? 0 : output.Length, out returned, IntPtr.Zero);
            return ok ? 0 : Math.Max(1, Marshal.GetLastWin32Error());
        }

        public static int Control(SafeFileHandle h, uint code)
        {
            int n;
            return Control(h, code, null, null, out n);
        }

        // 지정한 위치에서 읽고 쓴다. 덜 읽거나 덜 쓴 경우도 오류로 본다.
        public static int Transfer(SafeFileHandle h, bool write, long offset, IntPtr buf, int len)
        {
            var ov = new NativeOverlapped { OffsetLow = (int)(offset & 0xFFFFFFFF), OffsetHigh = (int)(offset >> 32) };
            int done;
            bool ok = write ? WriteFile(h, buf, len, out done, ref ov) : ReadFile(h, buf, len, out done, ref ov);
            if (!ok) return Math.Max(1, Marshal.GetLastWin32Error());
            return done == len ? 0 : 38; // ERROR_HANDLE_EOF
        }

        public static string Message(int error) { return new Win32Exception(error).Message + " (" + error + ")"; }
    }

    // NO_BUFFERING 입출력에 필요한 4KB 정렬 버퍼
    sealed class AlignedBuffer : IDisposable
    {
        private IntPtr raw;
        public readonly IntPtr Ptr;
        public readonly int Size;

        public AlignedBuffer(int size)
        {
            Size = size;
            raw = Marshal.AllocHGlobal(size + 4096);
            Ptr = new IntPtr((raw.ToInt64() + 4095) & ~4095L);
        }

        public void Fill(byte[] data) { for (int o = 0; o < Size; o += data.Length) Marshal.Copy(data, 0, new IntPtr(Ptr.ToInt64() + o), Math.Min(data.Length, Size - o)); }
        public void Dispose() { if (raw != IntPtr.Zero) { Marshal.FreeHGlobal(raw); raw = IntPtr.Zero; } }
    }
}
