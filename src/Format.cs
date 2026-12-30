using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace CicUsbSuite
{
    /// <summary>
    /// Makes a stick that the CIC can read: one partition in an MBR table, FAT32, at most 32 GB. Windows does the formatting.
    /// Needs administrator rights, so the app starts itself again with them, only for this.
    /// </summary>
    internal static class Format
    {
        public const string Command = "--format";
        public const int Done = 0, Failed = 1, OtherStick = 2, NotRemovable = 3;

        /// <summary>Windows formats no larger FAT32 volume. In MB, a little under 32 GB.</summary>
        private const int Largest = 32000;

        public static bool Administrator
        {
            get { using (var me = WindowsIdentity.GetCurrent()) return new WindowsPrincipal(me).IsInRole(WindowsBuiltInRole.Administrator); }
        }

        /// <summary>Of the app without rights: asks Windows for them and waits.</summary>
        public static int AskAndRun(UsbDrive drive)
        {
            try
            {
                using (var p = Process.Start(new ProcessStartInfo
                {
                    FileName = Process.GetCurrentProcess().MainModule.FileName,
                    Arguments = Command + " " + drive.Letter + " " + drive.Serial + " " + drive.Size,
                    UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden
                }))
                {
                    p.WaitForExit();
                    return p.ExitCode;
                }
            }
            catch (Win32Exception e) { throw new SuiteException("Windows needs your permission to erase the stick.", e); }
        }

        /// <summary>Of the app with rights: the drive must still be the stick that the user chose.</summary>
        public static int FromArguments(string[] args)
        {
            if (args.Length != 4 || args[1].Length != 2 || args[1][1] != ':' || !char.IsLetter(args[1][0])) return Failed;
            if (!uint.TryParse(args[2], out var serial) || !long.TryParse(args[3], out var size)) return Failed;
            var info = new DriveInfo(args[1] + "\\");
            if (info.DriveType != DriveType.Removable) return NotRemovable;
            var now = UsbDrive.Read(info);
            if (now == null || now.Serial != serial || now.Size != size) return OtherStick;
            return Run(args[1]);
        }

        public static int Run(string letter)
        {
            var number = Disk(letter);
            if (number < 0) return Failed;
            if (Simple(letter)) Quick(letter);
            if (!Good(letter)) { Fresh(letter, number); }
            for (var i = 0; i < 20 && !Good(letter); i++) Thread.Sleep(500); // Windows needs a moment to show the new volume
            return Good(letter) ? Done : Failed;
        }

        /// <summary>The way the CIC needs it. The type in the table counts too: a format in place can leave the one of exFAT.</summary>
        internal static bool Good(string letter)
        {
            var now = UsbDrive.Read(new DriveInfo(letter + "\\"));
            var table = Read(letter);
            return now != null && now.Fat32 && now.Label == "CIC" && table != null && table.Mbr && table.Count == 1 && table.Start > 0 && (table.Type == 0x0B || table.Type == 0x0C);
        }

        /// <summary>One normal partition that Windows can format as it is.</summary>
        private static bool Simple(string letter)
        {
            var table = Read(letter);
            return table != null && table.Mbr && table.Count == 1 && table.Start > 0 && table.Length <= Largest * 1048576L;
        }

        private static void Quick(string letter) => Start("format.com", letter + " /FS:FAT32 /V:CIC /Q /X /Y", null);

        /// <summary>A new partition table. A stick of more than 32 GB gets one partition of 32 GB.</summary>
        private static void Fresh(string letter, int number)
        {
            var size = Length(number) / 1048576;
            var part = "create partition primary" + (size <= 0 || size > Largest ? " size=" + Largest : "");
            Start("diskpart.exe", "", "select disk " + number + "\r\nclean\r\nconvert mbr\r\n" + part + "\r\nformat fs=fat32 label=CIC quick\r\nassign letter=" + letter[0] + "\r\nexit\r\n");
        }

        private static void Start(string exe, string arguments, string input)
        {
            using (var p = Process.Start(new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, exe), Arguments = arguments, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = input != null, RedirectStandardOutput = true
            }))
            {
                if (input != null) { p.StandardInput.Write(input); p.StandardInput.Close(); }
                Log = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
            }
        }

        /// <summary>What Windows said last. For the tests.</summary>
        internal static string Log = "";

        internal sealed class Table { public bool Mbr; public int Count, Type; public long Start, Length; }

        private static T Ask<T>(string device, uint code, int room, Func<IntPtr, int, T> read, T none)
        {
            const uint shareAll = 3, openExisting = 3;
            using (var h = Native.CreateFile(device, 0, shareAll, IntPtr.Zero, openExisting, 0, IntPtr.Zero))
            {
                if (h.IsInvalid) return none;
                var memory = Marshal.AllocHGlobal(room);
                try { return DeviceIoControl(h, code, IntPtr.Zero, 0, memory, room, out var n, IntPtr.Zero) ? read(memory, n) : none; }
                finally { Marshal.FreeHGlobal(memory); }
            }
        }

        /// <summary>The number of the disk that the letter is on.</summary>
        internal static int Disk(string letter) => Ask(@"\\.\" + letter, 0x2D1080, 12, (m, n) => Marshal.ReadInt32(m, 4), -1);

        private static long Length(int number) => Ask(@"\\.\PhysicalDrive" + number, 0x700A0, 256, (m, n) => Marshal.ReadInt64(m, 24), 0L);

        /// <summary>The partition table of the disk that the letter is on.</summary>
        internal static Table Read(string letter)
        {
            var number = Disk(letter);
            if (number < 0) return null;
            return Ask(@"\\.\PhysicalDrive" + number, 0x70050, 48 + 144 * 128, (m, n) =>
            {
                const int first = 48, entry = 144;
                var t = new Table { Mbr = Marshal.ReadInt32(m, 0) == 0 };
                for (var i = 0; i < Marshal.ReadInt32(m, 4) && first + (i + 1) * entry <= n; i++)
                {
                    var at = first + i * entry;
                    var length = Marshal.ReadInt64(m, at + 16);
                    if (length == 0 || (t.Mbr && Marshal.ReadByte(m, at + 32) == 0)) continue;
                    t.Count++;
                    t.Start = Marshal.ReadInt64(m, at + 8);
                    t.Length = length;
                    t.Type = t.Mbr ? Marshal.ReadByte(m, at + 32) : 0;
                }
                return t;
            }, null);
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeviceIoControl(SafeFileHandle device, uint code, IntPtr input, int inputSize, IntPtr output, int outputSize, out int returned, IntPtr overlapped);
    }
}
