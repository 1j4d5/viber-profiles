using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace ViberProfiles
{
    /// <summary>Works out which profiles are running from each Viber process's USERPROFILE.</summary>
    public static class ViberProcesses
    {
        /// <summary>Process IDs by profile folder. Processes that can't be identified are under "".</summary>
        public static Dictionary<string, List<int>> Running()
        {
            var running = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
            foreach (Process process in Process.GetProcessesByName("Viber"))
            {
                using (process)
                {
                    string home = (ReadVariable(process.Id, "USERPROFILE") ?? "").TrimEnd('\\');
                    if (home == "" && HasExited(process)) continue;
                    if (!running.TryGetValue(home, out List<int> ids)) running[home] = ids = new List<int>();
                    ids.Add(process.Id);
                }
            }
            return running;
        }

        static bool HasExited(Process process)
        {
            try { return process.HasExited; }
            catch (System.ComponentModel.Win32Exception) { return false; }
            catch (InvalidOperationException) { return true; }
        }

        // Offsets below are for 64-bit processes.
        static string ReadVariable(int pid, string name)
        {
            const int QueryInformation = 0x0400, VmRead = 0x0010;
            IntPtr handle = OpenProcess(QueryInformation | VmRead, false, pid);
            if (handle == IntPtr.Zero) return null;
            try
            {
                var info = new ProcessBasicInformation();
                if (NtQueryInformationProcess(handle, 0, ref info, Marshal.SizeOf(info), out _) != 0) return null;

                long parameters = ReadInt64(handle, info.PebBaseAddress.ToInt64() + 0x20);
                if (parameters == 0) return null;
                long environment = ReadInt64(handle, parameters + 0x80);
                long size = ReadInt64(handle, parameters + 0x3F0);
                if (environment == 0 || size <= 0 || size > 1024 * 1024) return null;

                byte[] block = Read(handle, environment, (int)size);
                if (block == null) return null;

                string prefix = name + "=";
                foreach (string entry in Encoding.Unicode.GetString(block).Split('\0'))
                    if (entry.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        return entry.Substring(prefix.Length);
                return null;
            }
            finally { CloseHandle(handle); }
        }

        static long ReadInt64(IntPtr handle, long address)
        {
            byte[] bytes = Read(handle, address, 8);
            return bytes == null ? 0 : BitConverter.ToInt64(bytes, 0);
        }

        static byte[] Read(IntPtr handle, long address, int count)
        {
            var buffer = new byte[count];
            return ReadProcessMemory(handle, new IntPtr(address), buffer, new IntPtr(count), out IntPtr read)
                   && read.ToInt64() == count ? buffer : null;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct ProcessBasicInformation
        {
            public IntPtr ExitStatus, PebBaseAddress, AffinityMask, BasePriority, UniqueProcessId, ParentProcessId;
        }

        [DllImport("kernel32.dll")]
        static extern IntPtr OpenProcess(int access, bool inherit, int pid);
        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll")]
        static extern bool ReadProcessMemory(IntPtr process, IntPtr address, byte[] buffer, IntPtr size, out IntPtr read);
        [DllImport("ntdll.dll")]
        static extern int NtQueryInformationProcess(IntPtr process, int infoClass,
            ref ProcessBasicInformation info, int length, out int returned);
    }

    /// <summary>
    /// Shows the window of one particular Viber process. Relaunching Viber can't do this:
    /// with several profiles running, the request can reach a different profile's Viber.
    /// </summary>
    public static class ViberWindow
    {
        // Qt's private tray message and the "icon selected" event. A Viber update that
        // changes Qt could break this, so Show checks that a window really appeared.
        const uint QtTrayMessage = 0x8000 + 101;
        const int IconSelected = 0x0400;

        public static bool Show(IEnumerable<int> processIds)
        {
            foreach (int pid in processIds)
            {
                AllowSetForegroundWindow(pid);
                if (Activate(pid)) return true;

                // Closing Viber to the tray destroys its window, so click its own tray icon.
                IntPtr tray = Find(pid, h => Text(h, GetWindowText) == "QTrayIconMessageWindow");
                if (tray == IntPtr.Zero || !PostMessage(tray, QtTrayMessage, IntPtr.Zero, new IntPtr(IconSelected)))
                    continue;

                for (int i = 0; i < 30; i++)
                {
                    System.Threading.Thread.Sleep(100);
                    if (Activate(pid)) return true;
                }
            }
            return false;
        }

        static bool Activate(int pid)
        {
            IntPtr window = Find(pid, h => IsWindowVisible(h)
                && System.Text.RegularExpressions.Regex.IsMatch(Text(h, GetClassName), "^Qt[0-9]+QWindowIcon$"));
            if (window == IntPtr.Zero) return false;
            if (IsIconic(window)) ShowWindowAsync(window, 9); // SW_RESTORE
            SetForegroundWindow(window);
            return true;
        }

        static IntPtr Find(int pid, Func<IntPtr, bool> matches)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows((h, _) =>
            {
                GetWindowThreadProcessId(h, out int owner);
                if (owner != pid || !matches(h)) return true;
                found = h;
                return false;
            }, IntPtr.Zero);
            return found;
        }

        static string Text(IntPtr window, Func<IntPtr, StringBuilder, int, int> read)
        {
            var text = new StringBuilder(256);
            read(window, text, text.Capacity);
            return text.ToString();
        }

        delegate bool EnumCallback(IntPtr window, IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumCallback callback, IntPtr data);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr window, StringBuilder text, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder text, int max);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr window, int command);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool PostMessage(IntPtr window, uint message, IntPtr w, IntPtr l);
    }

    /// <summary>Creates desktop shortcuts. Uses IShellLinkW so names in any script work.</summary>
    public static class DesktopShortcut
    {
        public static void CreateFor(Profile profile)
        {
            string label = profile.Name.StartsWith("Viber", StringComparison.OrdinalIgnoreCase)
                ? profile.Name : "Viber - " + profile.Name;
            string path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), label + ".lnk");
            if (File.Exists(path))
                throw new ProfileException("the desktop already has a shortcut called \"" + label + "\".");

            string app = Process.GetCurrentProcess().MainModule.FileName;
            var link = (IShellLinkW)new ShellLink();
            link.SetPath(app);
            link.SetArguments("--open \"" + profile.Name + "\"");
            link.SetWorkingDirectory(Path.GetDirectoryName(app));
            link.SetDescription("Open Viber with the " + profile.Name + " profile");
            link.SetIconLocation(ProfileStore.ViberExe, 0);
            ((IPersistFile)link).Save(path, true);
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        class ShellLink { }

        // Every method must stay in this order: it mirrors the Windows COM interface.
        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"),
         InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int max, IntPtr data, uint flags);
            void GetIDList(out IntPtr idList);
            void SetIDList(IntPtr idList);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int max);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder dir, int max);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int max);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
            void GetHotkey(out short hotkey);
            void SetHotkey(short hotkey);
            void GetShowCmd(out int show);
            void SetShowCmd(int show);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int max, out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
            void Resolve(IntPtr window, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
        }
    }
}
