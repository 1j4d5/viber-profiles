using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ViberProfiles
{
    /// <summary>A problem worth showing to the user as-is.</summary>
    public sealed class ProfileException : Exception
    {
        public ProfileException(string message) : base(message) { }
    }

    public sealed class Profile
    {
        public string Name;
        /// <summary>The folder Viber sees as USERPROFILE. Identifies the profile.</summary>
        public string Home;
        public string Roaming;
        public string Local;
        public bool IsOriginal;

        /// <summary>
        /// Viber keeps each account in a folder named after its phone number.
        /// Returns the last four digits, or null if no account was ever set up.
        /// </summary>
        public string AccountEnding()
        {
            try
            {
                var account = new DirectoryInfo(Path.Combine(Roaming, "ViberPC"))
                    .GetDirectories()
                    .Where(d => Regex.IsMatch(d.Name, "^[0-9]{7,15}$"))
                    .OrderByDescending(d => d.LastWriteTimeUtc)
                    .FirstOrDefault();
                return account?.Name.Substring(account.Name.Length - 4);
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }
    }

    public static class ProfileStore
    {
        public const string OriginalName = "Viber 1";

        // These come from the Windows account, not from environment variables,
        // so they stay correct even if this app is started from inside a profile.
        static readonly string RealHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        static readonly string RealRoaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        static readonly string RealLocal = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        public static readonly string Root = Path.Combine(RealHome, "ViberProfiles");
        public static readonly string ViberExe = Path.Combine(RealLocal, "Viber", "Viber.exe");

        public static List<Profile> Load()
        {
            var profiles = new List<Profile>
            {
                new Profile
                {
                    Name = OriginalName, Home = RealHome, Roaming = RealRoaming,
                    Local = RealLocal, IsOriginal = true
                }
            };

            if (Directory.Exists(Root))
            {
                profiles.AddRange(Directory.GetDirectories(Root)
                    .Where(d => Directory.Exists(Path.Combine(d, "AppData")))
                    .Select(FromFolder)
                    .OrderBy(p => Regex.Replace(p.Name, "[0-9]+", m => m.Value.PadLeft(10, '0')),
                             StringComparer.CurrentCultureIgnoreCase));
            }
            return profiles;
        }

        static Profile FromFolder(string home)
        {
            // Folders such as "Viber2" are shown as "Viber 2", matching their shortcut.
            string name = Regex.Replace(Path.GetFileName(home), "^Viber([0-9]+)$", "Viber $1");
            return new Profile
            {
                Name = name,
                Home = home,
                Roaming = Path.Combine(home, "AppData", "Roaming"),
                Local = Path.Combine(home, "AppData", "Local")
            };
        }

        static string Key(string name) => name.Replace(" ", "").ToUpperInvariant();

        public static Profile Find(string name) => Load().FirstOrDefault(p => Key(p.Name) == Key(name));

        public static string SuggestName()
        {
            int n = 2;
            while (NameProblem("Viber " + n) != null) n++;
            return "Viber " + n;
        }

        /// <summary>Returns why a name can't be used, or null if it's fine.</summary>
        public static string NameProblem(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) return "Enter a name for the profile.";
            if (name.Length > 40) return "Use 40 characters or fewer.";
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                return "A name can't contain \\ / : * ? \" < > |";
            if (name.EndsWith(".")) return "A name can't end with a full stop.";
            if (Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])\s*(\.|$)", RegexOptions.IgnoreCase))
                return "Windows reserves that name. Choose another.";
            if (Find(name) != null) return "There's already a profile with that name.";
            string folder = Path.Combine(Root, name);
            if (Directory.Exists(folder) || File.Exists(folder))
                return "Something with that name is already in the ViberProfiles folder.";
            return null;
        }

        public static Profile Create(string name)
        {
            name = (name ?? "").Trim();
            string problem = NameProblem(name);
            if (problem != null) throw new ProfileException(problem);

            string home = Path.Combine(Root, name);
            foreach (string sub in new[]
            {
                @"AppData\Local", @"AppData\LocalLow", @"AppData\Roaming",
                "Desktop", "Documents", "Downloads", "Pictures"
            })
                Directory.CreateDirectory(Path.Combine(home, sub));
            return FromFolder(home);
        }

        /// <summary>
        /// Starts Viber for a profile, or shows its window if it's already running.
        /// Never relaunches a running profile: that can bring up a different account.
        /// </summary>
        public static void Open(Profile profile)
        {
            Dictionary<string, List<int>> running = ViberProcesses.Running();
            if (running.TryGetValue(profile.Home, out List<int> ids))
            {
                if (ViberWindow.Show(ids)) return;
                throw new ProfileException("it's running, but its window didn't appear. If it's still starting, "
                    + "try again in a moment. Otherwise, click its Viber icon near the clock.");
            }
            if (running.ContainsKey(""))
                throw new ProfileException("a running Viber couldn't be matched to a profile, so nothing was opened "
                    + "to avoid showing the wrong account. Quit Viber from its icon near the clock, then try again.");

            if (!File.Exists(ViberExe))
                throw new ProfileException("Viber wasn't found at " + ViberExe + ". Install Viber, then try again.");

            var start = new ProcessStartInfo(ViberExe)
            {
                UseShellExecute = false, // needed to change the environment for this launch only
                WorkingDirectory = Path.GetDirectoryName(ViberExe)
            };
            start.EnvironmentVariables["USERPROFILE"] = profile.Home;
            start.EnvironmentVariables["APPDATA"] = profile.Roaming;
            start.EnvironmentVariables["LOCALAPPDATA"] = profile.Local;
            using (Process.Start(start)) { }
        }
    }
}
