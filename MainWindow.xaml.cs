using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace ViberProfiles
{
    public sealed class ProfileRow : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public ProfileRow(Profile profile) { Profile = profile; }

        public Profile Profile { get; }
        public string Name => Profile.Name;
        public string Home => Profile.Home;
        public string Badge
        {
            get
            {
                Match number = Regex.Match(Name, "^Viber ([0-9]{1,2})$");
                return number.Success
                    ? number.Groups[1].Value
                    : StringInfo.GetNextTextElement(Name).ToUpper();
            }
        }

        public bool IsRunning { get; private set; }
        public string RunningText => IsRunning ? "Running  ·  " : "";
        public string AccountText { get; private set; } = "";
        public string Action => IsRunning ? "Show" : "Open";
        public string ActionName => Action + " " + Name;

        public void Update(bool running)
        {
            string ending = Profile.AccountEnding();
            string account = ending == null ? "No account linked yet" : "Account ending " + ending;
            if (running == IsRunning && account == AccountText) return;
            IsRunning = running;
            AccountText = account;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null)); // refresh every binding
        }
    }

    public partial class MainWindow : Window
    {
        readonly ObservableCollection<ProfileRow> rows = new ObservableCollection<ProfileRow>();
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };

        public MainWindow()
        {
            InitializeComponent();
            List.ItemsSource = rows;
            RefreshList();
            timer.Tick += (s, e) => { if (WindowState != WindowState.Minimized) RefreshList(); };
            timer.Start();
            Closed += (s, e) => timer.Stop();

            if (!File.Exists(ProfileStore.ViberExe))
                ShowMessage("Viber wasn't found at " + ProfileStore.ViberExe + ". Install Viber to open profiles.");
        }

        void RefreshList()
        {
            List<Profile> profiles;
            try { profiles = ProfileStore.Load(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                ShowMessage("Couldn't read your profiles: " + e.Message);
                return;
            }

            // Only rebuild when profiles were added or removed, so keyboard focus isn't lost.
            if (!profiles.Select(p => p.Home).SequenceEqual(rows.Select(r => r.Home)))
            {
                rows.Clear();
                foreach (Profile profile in profiles) rows.Add(new ProfileRow(profile));
            }

            Dictionary<string, List<int>> running = ViberProcesses.Running();
            foreach (ProfileRow row in rows) row.Update(running.ContainsKey(row.Home));
        }

        async void Open_Click(object sender, RoutedEventArgs e)
        {
            var button = (Button)sender;
            var row = (ProfileRow)button.DataContext;
            ShowMessage(null);
            button.IsEnabled = false; // ignore double-clicks while Viber starts
            try
            {
                await System.Threading.Tasks.Task.Run(() => ProfileStore.Open(row.Profile));
                await System.Threading.Tasks.Task.Delay(1500);
            }
            catch (Exception error) { ShowMessage("Couldn't open " + row.Name + ": " + error.Message); }
            finally { button.IsEnabled = true; }
        }

        void New_Click(object sender, RoutedEventArgs e)
        {
            ShowMessage(null);
            NameBox.Text = ProfileStore.SuggestName();
            SetCreating(true);
            NameBox.Focus();
            NameBox.SelectAll();
        }

        void Cancel_Click(object sender, RoutedEventArgs e) => CloseCreatePanel();

        void CloseCreatePanel()
        {
            SetCreating(false);
            NewButton.Focus();
        }

        void SetCreating(bool creating)
        {
            CreatePanel.Visibility = creating ? Visibility.Visible : Visibility.Collapsed;
            NewButton.Visibility = creating ? Visibility.Collapsed : Visibility.Visible;
            CreateButton.IsDefault = creating;
        }

        void Name_Changed(object sender, TextChangedEventArgs e)
        {
            string problem = ProfileStore.NameProblem(NameBox.Text);
            CreateButton.IsEnabled = problem == null;
            NameError.Text = problem ?? "";
            NameError.Visibility = problem == null ? Visibility.Collapsed : Visibility.Visible;
        }

        void Create_Click(object sender, RoutedEventArgs e)
        {
            Profile profile;
            try { profile = ProfileStore.Create(NameBox.Text); }
            catch (Exception error)
            {
                ShowMessage("Couldn't create the profile: " + error.Message);
                return;
            }

            // The profile exists from here on, so report later problems separately.
            var problems = new List<string>();
            if (ShortcutBox.IsChecked == true)
            {
                try { DesktopShortcut.CreateFor(profile); }
                catch (Exception error) { problems.Add("Profile created, but no shortcut was added: " + error.Message); }
            }
            try { ProfileStore.Open(profile); }
            catch (Exception error) { problems.Add("Profile created, but Viber didn't open: " + error.Message); }

            CloseCreatePanel();
            RefreshList();
            ShowMessage(problems.Count == 0 ? null : string.Join("\n", problems));
        }

        void Credit_RequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
        {
            e.Handled = true;
            try
            {
                using (System.Diagnostics.Process.Start(
                    new System.Diagnostics.ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true })) { }
            }
            catch (Win32Exception error) { ShowMessage("Couldn't open " + e.Uri.Host + ": " + error.Message); }
        }

        void ShowMessage(string text)
        {
            Message.Text = text ?? "";
            Message.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
