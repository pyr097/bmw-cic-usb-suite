using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace CicUsbSuite
{
    /// <summary>A USB stick as Windows shows it. Fixed disks are never listed.</summary>
    internal sealed class UsbDrive
    {
        public string Root, Label, Format;
        public long Size;
        public uint Serial;

        public string Letter => Root.Substring(0, 2);
        public bool Fat32 => string.Equals(Format, "FAT32", StringComparison.OrdinalIgnoreCase);

        public string Name => string.IsNullOrEmpty(Label) ? "USB" : Label;

        /// <summary>The size and the format, such as "16 GB, FAT32".</summary>
        public string Kind
        {
            get
            {
                var size = Size <= 0 ? "" : (Size >= 950000000 ? Math.Round(Size / 1e9) + " GB" : Math.Round(Size / 1e6) + " MB") + ", ";
                return size + (string.IsNullOrEmpty(Format) ? "RAW" : Format);
            }
        }

        public override string ToString() => Letter + "  " + Name + ", " + Kind;

        public static List<UsbDrive> All()
        {
            var list = new List<UsbDrive>();
            foreach (var d in DriveInfo.GetDrives())
            {
                if (d.DriveType != DriveType.Removable) continue;
                var drive = Read(d);
                if (drive != null) list.Add(drive);
            }
            return list;
        }

        internal static UsbDrive Read(DriveInfo d)
        {
            const int unrecognizedVolume = 1005;
            try
            {
                var drive = new UsbDrive { Root = d.Name, Label = d.VolumeLabel, Format = d.DriveFormat, Size = d.TotalSize };
                Native.GetVolumeInformation(d.Name, null, 0, out drive.Serial, out _, out _, null, 0);
                return drive;
            }
            // A stick without a file system can still be formatted; an empty card reader cannot.
            catch (IOException e) when ((e.HResult & 0xFFFF) == unrecognizedVolume) { return new UsbDrive { Root = d.Name, Format = "" }; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        /// <summary>The same stick is still at the same letter.</summary>
        public bool StillThere()
        {
            var now = Read(new DriveInfo(Root));
            return now != null && now.Serial == Serial && now.Size == Size && now.Format == Format;
        }

        /// <summary>Erases the stick with the format command of Windows, which asks for administrator rights.</summary>
        public void Erase()
        {
            int code;
            try
            {
                using (var p = Process.Start(new ProcessStartInfo
                {
                    // Windows can only ask for the rights for an exe, and format is a .com file.
                    FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                    Arguments = "/d /c format.com " + Letter + " /FS:FAT32 /V:CIC /Q /X /Y",
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden
                }))
                {
                    p.WaitForExit();
                    code = p.ExitCode;
                }
            }
            catch (Win32Exception e) { throw new SuiteException("Windows needs your permission to erase the stick.", e); }
            var now = Read(new DriveInfo(Root));
            if (code != 0 || now == null || !now.Fat32)
                throw new SuiteException("Windows could not format the stick as FAT32. Use a stick of 32 GB or less.");
        }
    }

    /// <summary>Reads what is really on the stick, not what Windows still has in memory.</summary>
    internal static class Raw
    {
        private const int Block = 64 * 1024; // a multiple of every sector size

        public static byte[] Sha256(string path)
        {
            if (Path.DirectorySeparatorChar == '\\')
            {
                var hash = Unbuffered(path);
                if (hash != null) return hash;
            }
            using (var sha = SHA256.Create())
            using (var file = File.OpenRead(path)) return sha.ComputeHash(file);
        }

        private static byte[] Unbuffered(string path)
        {
            const uint read = 0x80000000, shareRead = 1, openExisting = 3, noBuffering = 0x20000000, commitReserve = 0x3000, readWrite = 4, release = 0x8000;
            using (var file = Native.CreateFile(path, read, shareRead, IntPtr.Zero, openExisting, noBuffering, IntPtr.Zero))
            {
                if (file.IsInvalid) return null;
                var memory = Native.VirtualAlloc(IntPtr.Zero, (UIntPtr)Block, commitReserve, readWrite);
                if (memory == IntPtr.Zero) return null;
                try
                {
                    using (var sha = SHA256.Create())
                    {
                        var buffer = new byte[Block];
                        while (true)
                        {
                            if (!Native.ReadFile(file, memory, Block, out var n, IntPtr.Zero)) return null;
                            if (n == 0) break;
                            Marshal.Copy(memory, buffer, 0, n);
                            sha.TransformBlock(buffer, 0, n, null, 0);
                            if (n < Block) break;
                        }
                        sha.TransformFinalBlock(buffer, 0, 0);
                        return sha.Hash;
                    }
                }
                finally { Native.VirtualFree(memory, UIntPtr.Zero, release); }
            }
        }
    }

    internal static class Native
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetVolumeInformation(string root, StringBuilder name, int nameSize, out uint serial, out uint maxPart, out uint flags, StringBuilder system, int systemSize);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint mode, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool ReadFile(SafeFileHandle file, IntPtr buffer, int size, out int read, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr VirtualAlloc(IntPtr address, UIntPtr size, uint type, uint protect);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool VirtualFree(IntPtr address, UIntPtr size, uint type);
    }
}
