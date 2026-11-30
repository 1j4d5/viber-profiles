using System;
using System.Windows;

namespace ViberProfiles
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Profile shortcuts run: ViberProfiles.exe --open "Profile name"
            if (e.Args.Length == 2 && e.Args[0] == "--open")
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                try
                {
                    Profile profile = ProfileStore.Find(e.Args[1]);
                    if (profile == null)
                        throw new ProfileException("There's no profile called \"" + e.Args[1] + "\".");
                    ProfileStore.Open(profile);
                }
                catch (Exception error)
                {
                    MessageBox.Show(error.Message, "Viber Profiles", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                Shutdown();
                return;
            }

            new MainWindow().Show();
        }
    }
}
