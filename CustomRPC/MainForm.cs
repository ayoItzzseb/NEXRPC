using CommonMark;
using DiscordRPC;
using DiscordRPC.Helper;
using Microsoft.AppCenter.Analytics;
using Microsoft.AppCenter.Crashes;
using Octokit;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Application = System.Windows.Forms.Application;
using Button = System.Windows.Forms.Button;
using DButton = DiscordRPC.Button;
using Timer = System.Timers.Timer;

namespace CustomRPC
{
    /*
     * TODO: profiles not as external files
     */

    /// <summary>
    /// A struct for handling preset importing/exporting.
    /// </summary>
    [Serializable]
    public struct Preset
    {
        public string ID;
        public int Type;
        public int Display;
        public string Name;
        public string Details;
        public string DetailsURL;
        public string State;
        public string StateURL;
        public int PartySize;
        public int PartyMax;
        public int Timestamps;
        public DateTime CustomTimestamp;
        public bool CustomTimestampEndEnabled;
        public DateTime CustomTimestampEnd;
        public string LargeKey;
        public string LargeText;
        public string LargeURL;
        public string SmallKey;
        public string SmallText;
        public string SmallURL;
        public string Button1Text;
        public string Button1URL;
        public string Button2Text;
        public string Button2URL;
    }

    /// <summary>
    /// A struct for getting available image assets for current application.
    /// </summary>
    public struct ImageAssets
    {
        public string ID;
        public string Type;
        public string Name;
    }

    /// <summary>
    /// A struct describing activity types to use in a type selection combobox.
    /// </summary>
    public struct PresenceType
    {
        public string Name { get; private set; }
        public ActivityType Type { get; private set; }

        public PresenceType(string name, ActivityType type)
        {
            Name = name;
            Type = type;
        }
    }

    /// <summary>
    /// A struct describing display types to use in a display selection combobox.
    /// </summary>
    public struct DisplayType
    {
        public string Name { get; private set; }
        public StatusDisplayType Type { get; private set; }

        public DisplayType(StatusDisplayType type)
        {
            Name = type.ToString();
            Type = type;
        }
    }

    /// <summary>
    /// An enum for the timestamp setting.
    /// </summary>
    public enum TimestampType
    {
        SinceLastConnection = 0,
        SinceStartup = 1,
        LocalTime = 2,
        Custom = 3, // These are hardcoded for backwards compatibility
        SincePresenceUpdate
    }

    public partial class MainForm : Form
    {
        /// <summary>
        /// Discord RPC Client.
        /// </summary>
        DiscordRpcClient client;
        private readonly ShutdownGate shutdownGate = new ShutdownGate();
        private readonly object shutdownLock = new object();
        private readonly CancellationTokenSource shutdownCancellation = new CancellationTokenSource();

        /// <summary>
        /// List of presence buttons.
        /// </summary>
        List<DButton> buttonsList = new List<DButton>();

        /// <summary>
        /// Prevents some event handlers from executing while the app is loading.
        /// </summary>
        bool loading = true;
        /// <summary>
        /// Avoids recursion in <see cref="OnlyNumbers"/>.
        /// </summary>
        /// <remarks>
        /// ...This is stupid.
        /// </remarks>
        bool toAvoidRecursion = false;

        /// <summary>
        /// This bool makes sure the "The app will run in the tray" tooltip shows only once per session
        /// </summary>
        bool wasTooltipShown = false;

        /// <summary>
        /// A timer for automatic restart on connection error. Currently set to 10 seconds.
        /// </summary>
        Timer restartTimer = new Timer(10 * 1000);
        /// <summary>
        /// Limit for the amount of restart tries.
        /// </summary>
        int restartAttempts = 30;
        /// <summary>
        /// Counter for restart attempts left.
        /// </summary>
        int restartAttemptsLeft = -1;

        /// <summary>
        /// A timer that updates presence at midnight.
        /// </summary>
        Timer localTimeTimer = new Timer();

        /// <summary>
        /// Settings of the application. Self-explanatory.
        /// </summary>
        Properties.Settings settings = Properties.Settings.Default;

        /// <summary>
        /// GitHub client used for fetching all the releases of the app.
        /// </summary>
        GitHubClient githubClient = new GitHubClient(new ProductHeaderValue("NEXRP"));
        /// <summary>
        /// Latest release of the app available for downloading.
        /// </summary>
        Release latestRelease;

        /// <summary>
        /// A DateTime object showing since what moment you can make an API request in <see cref="FetchAssets(object, EventArgs)"/>.
        /// </summary>
        DateTime nextAssetCheck = DateTime.Now;
        /// <summary>
        /// A string showing what application ID was checked last in <see cref="FetchAssets(object, EventArgs)"/>.
        /// </summary>
        string lastIDChecked = "";
        /// <summary>
        /// A value showing whether <see cref="FetchAssets(object, EventArgs)"/> is currently fetching.
        /// </summary>
        bool fetchingAssets = false;

        /// <summary>
        /// A part of the URL path for docs.customrp.xyz links used in the app.
        /// Has the form of empty string if the app is in English or the docs aren't translated to the current UI language, "v/[locale]/" or "v/[locale]-[country]/" otherwise.
        /// </summary>
        string localeUrl = "";

        /// <summary>
        /// Timestamp of when was the last time app was connected to Discord.
        /// </summary>
        DateTime timestampConnected = DateTime.UtcNow;

        /// <summary>
        /// Timestamp of when the app started.
        /// </summary>
        readonly DateTime timestampStarted = DateTime.UtcNow;

        /// <summary>
        /// Path to the autorun link file.
        /// </summary>
        readonly string linkPath = Environment.GetFolderPath(Environment.SpecialFolder.Startup) + @"\CustomRP" + (Program.IsSecondInstance ? " 2" : "") + ".lnk";

        /// <summary>
        /// Resource manager. Yes I know, very descriptive.
        /// </summary>
        readonly System.ComponentModel.ComponentResourceManager res = new System.ComponentModel.ComponentResourceManager(typeof(MainForm));

        /// <summary>
        /// List of locales docs.customrp.xyz is translated to.
        /// </summary>
        readonly List<string> translatedWikiLocales = new List<string> { "de", "es", "fi", "fr", "hi", "ko", "nl", "pl", "ro", "ru", "th", "uk", "vi" };

        /// <summary>
        /// List of available activity types.
        /// </summary>
        readonly List<PresenceType> presenceTypes = new List<PresenceType>
            {
                new PresenceType(Strings.presenceTypePlaying, ActivityType.Playing),
                new PresenceType(Strings.presenceTypeListening, ActivityType.Listening),
                new PresenceType(Strings.presenceTypeWatching, ActivityType.Watching),
                new PresenceType(Strings.presenceTypeCompeting, ActivityType.Competing),
            };

        /// <summary>
        /// List of available display types.
        /// </summary>
        readonly List<DisplayType> displayTypes = new List<DisplayType>
            {
                new DisplayType(StatusDisplayType.Name),
                new DisplayType(StatusDisplayType.Details),
                new DisplayType(StatusDisplayType.State),
            };

        /// <summary>
        /// Unicode character "No-Break Space" (" ").
        /// </summary>
        readonly string U00A0 = "\u00A0";
        /// <summary>
        /// Unicode character "Zero-Width Space" (invisible).
        /// </summary>
        readonly string U200B = "\u200B";

        /// <summary>
        /// Default ID to connect with if the user doesn't provide any.
        /// </summary>
        readonly string defaultID = "896771305108553788";

        /// <summary>
        /// The constructor of the form.
        /// </summary>
        /// <param name="preset">File location of a preset to load on startup or <see langword="null"/>.</param>
        public MainForm(string preset)
        {
            InitializeComponent();
            ConfigureProfileMenu();

            // Populating language related menu items
            Utils.LanguagesSetup(translatorsToolStripMenuItem, OpenPersonsPage, languageToolStripMenuItem, ChangeLanguage);

            // Populating supporters menu items
            Utils.SupportersSetup(supportersToolStripMenuItem, OpenPersonsPage);

            // Setting up dark/light mode
            ThemeSetup();

            // Setting up startup link for current user (enabled by default)
#if !DEBUG
            StartupSetup();
#endif

            // Setting up a restart timer
            restartTimer.AutoReset = false;
            restartTimer.Elapsed += RestartTimer_Elapsed;

            // Setting up a midnight presence update timer
            localTimeTimer.AutoReset = false;
            localTimeTimer.Elapsed += LocalTimeTimer_Elapsed;

            // If we supply a preset file to import on load, load it right away
            if (preset is string)
                LoadPreset(preset);

            // Setting up checkboxes because apparently property binding doesn't work
            runOnStartupToolStripMenuItem.Checked = settings.runOnStartup;
            startMinimizedToolStripMenuItem.Checked = settings.startMinimized;
            autoconnectToolStripMenuItem.Checked = settings.autoconnect;
            checkUpdatesToolStripMenuItem.Checked = settings.checkUpdates;
            allowAnalyticsToolStripMenuItem.Checked = settings.analytics;
            allowCrashReportsToolStripMenuItem.Checked = settings.crashReports;
            darkModeToolStripMenuItem.Checked = settings.darkMode;

            // Helper function that recursively gets all DropDownItems
            IEnumerable<ToolStripItem> GetAllDropDownItems(ToolStripDropDownItem item)
            {
                foreach (ToolStripItem subItem in item.DropDownItems)
                {
                    yield return subItem;

                    if (subItem is ToolStripDropDownItem subContainer)
                    {
                        foreach (ToolStripItem nestedItem in GetAllDropDownItems(subContainer))
                        {
                            yield return nestedItem;
                        }
                    }
                }
            }

            // Checks the chosen language setting
            foreach (var toolStripItemObj in GetAllDropDownItems(languageToolStripMenuItem))
            {
                if (toolStripItemObj is ToolStripSeparator)
                    continue;

                var langItem = (ToolStripMenuItem)toolStripItemObj;

                if ((string)langItem.Tag == settings.language)
                {
                    langItem.Checked = true;
                    break;
                }
            }

            // Setting up activity type combobox
            comboBoxType.DisplayMember = "Name";
            comboBoxType.ValueMember = "Type";
            comboBoxType.DataSource = presenceTypes;
            comboBoxType.SelectedValue = (ActivityType)settings.type;

            // Setting up display combobox
            comboBoxDisplay.DisplayMember = "Name";
            comboBoxDisplay.ValueMember = "Type";
            comboBoxDisplay.DataSource = displayTypes;
            comboBoxDisplay.SelectedValue = (StatusDisplayType)settings.display;

            // Set up tags for the radio buttons
            radioButtonLastConnection.Tag = TimestampType.SinceLastConnection;
            radioButtonStartTime.Tag = TimestampType.SinceStartup;
            radioButtonPresence.Tag = TimestampType.SincePresenceUpdate;
            radioButtonLocalTime.Tag = TimestampType.LocalTime;
            radioButtonCustom.Tag = TimestampType.Custom;

            // Checks the needed timestamp radiobuttons because settings binding can't do that
            switch ((TimestampType)settings.timestamps)
            {
                case TimestampType.SinceLastConnection: radioButtonLastConnection.Checked = true; break;
                case TimestampType.SincePresenceUpdate: radioButtonPresence.Checked = true; break;
                case TimestampType.SinceStartup: radioButtonStartTime.Checked = true; break;
                case TimestampType.LocalTime: radioButtonLocalTime.Checked = true; break;
                case TimestampType.Custom: radioButtonCustom.Checked = true; break;
            }

            // Enable or disable the date and time pickers depending on whether a custom timestamp setting is chosen
            tableLayoutPanelCustomTimestamps.Enabled = radioButtonCustom.Checked;

            // Enable or disable End timestamp picker
            dateTimePickerTimestampEnd.Enabled = checkBoxTimestampEnd.Checked;

            // Change the date and time pickers' format according to system's culture
            dateTimePickerTimestampStart.CustomFormat = dateTimePickerTimestampEnd.CustomFormat =
                CultureInfo.CurrentCulture.DateTimeFormat.ShortDatePattern + " "
                + CultureInfo.CurrentCulture.DateTimeFormat.LongTimePattern;

            // If the app was launched for the first time (including since update), set the default time to current one
            if (settings.customTimestamp.CompareTo(new DateTime(1969, 1, 1, 0, 0, 0)) == 0)
                settings.customTimestamp = DateTime.Now;
            if (settings.customTimestampEnd.CompareTo(new DateTime(1969, 1, 1, 0, 0, 0)) == 0)
                settings.customTimestampEnd = DateTime.Now;

            // Change the earliest date user can choose (1 in unix seconds) according to user's timezone
            dateTimePickerTimestampStart.MinDate = dateTimePickerTimestampEnd.MinDate =
                new DateTime(1970, 1, 1, 0, 0, 1, DateTimeKind.Utc).ToLocalTime();

            // Change the latest date user can choose (99999999999 in unix seconds) according to user's timezone
            // Umm al-Qura calendar only supports dates up to 2077-11-16, in case there are others this is generalized
            DateTime maxDate = new DateTime(5138, 11, 16, 9, 46, 39, DateTimeKind.Utc).ToLocalTime();
            Calendar calendar = CultureInfo.CurrentCulture.Calendar;

            dateTimePickerTimestampStart.MaxDate = dateTimePickerTimestampEnd.MaxDate =
                (calendar.MaxSupportedDateTime < maxDate) ? calendar.MaxSupportedDateTime : maxDate;

            // Localize the header of the tooltip because Visual Studio can't do that for some reason
            toolTipInfo.ToolTipTitle = Strings.information;

            // Localize the Disconnect button in the tray menu, unless it is already localized
            if (trayMenuDisconnect.Text == res.GetString("trayMenuDisconnect.Text", CultureInfo.GetCultureInfo("en")))
                trayMenuDisconnect.Text = res.GetString("buttonDisconnect.Text");

            // Localize the statusbar text in case the autoconnect is disabled
            toolStripStatusLabelStatus.Text = Strings.statusDisconnected;

            // Add version info to main window title
            Text += " " + VersionHelper.GetVersionString(Application.ProductVersion);
#if DEBUG
            Text += " DEV";
#endif

            // Slightly changing the name of the tray tooptip and main window title for a second instance of the app
            if (Program.IsSecondInstance)
            {
                trayIcon.Text += " (2)";
                Text += " (2)";
            }

            // Set up a localeUrl variable if docs are translated to the current UI language.
            if (translatedWikiLocales.FindLast(localePredicate) is string locale && locale != "")
                localeUrl = "v/" + locale + '/';

            bool localePredicate(string loc)
            {
                var currentLocale = CultureInfo.CurrentUICulture.Name;
                return loc == currentLocale || loc == currentLocale.Split('-')[0];
            }

            // Set up shortcuts for certain menu elements
            newPresetToolStripMenuItem.ShortcutKeys = Keys.Control | Keys.N;
            loadPresetToolStripMenuItem.ShortcutKeys = Keys.Control | Keys.O;
            savePresetToolStripMenuItem.ShortcutKeys = Keys.Control | Keys.S;
            uploadAssetsToolStripMenuItem.ShortcutKeys = Keys.Control | Keys.U;
            openTheManualToolStripMenuItem.ShortcutKeys = Keys.F1;

            loading = false;

            // Starts minimized to tray by default, unless you just changed language
            if (settings.changedLanguage || !settings.startMinimized)
                Show();

            // That means user has upgraded from older version without that flag
            if (settings.id != "" && settings.firstStart)
            {
                settings.firstStart = false;
                Utils.SaveSettings();
            }

            if (settings.firstStart)
            {
                // Asking if the user wants the manual
                var messageBox = MessageBox.Show(this, Strings.firstTimeRunText, Strings.firstTimeRun, MessageBoxButtons.YesNo, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1);

                if (messageBox == DialogResult.Yes)
                    // Opens the setup manual
                    Utils.OpenInBrowser("https://docs.customrp.xyz/" + localeUrl + "setting-up");

                settings.firstStart = false;
                Utils.SaveSettings();
            }

            if ((settings.changedLanguage && settings.wasConnected) || (settings.autoconnect && !settings.changedLanguage))
                Connect();

            CheckIfCrashed();

            if (settings.checkUpdates)
                CheckForUpdates();

            settings.changedLanguage = false;
        }

        /// <summary>
        /// Handles communication between instances.
        /// </summary>
        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x0016) // WM_ENDSESSION
            {
                Utils.SaveSettings();
                Application.Exit();
            }

            base.WndProc(ref message);
        }

        /// <summary>
        /// Handles a validated request received from another process belonging to this user.
        /// </summary>
        public void HandleIpcRequest(IpcRequest request)
        {
            if (request == null || IsDisposed || shutdownGate.IsShutdown)
                return;

            if (InvokeRequired)
            {
                InvokeIfActive(() => HandleIpcRequest(request));
                return;
            }

            if (request.ShouldActivate)
                MaximizeFromTray();

            if (request.PresetPath != null)
                LoadPreset(request.PresetPath);
        }

        /// <summary>
        /// Sets up color scheme of the application.
        /// </summary>
        private IEnumerable<Control> EnumerateControls(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control descendant in EnumerateControls(child))
                    yield return descendant;
            }
        }

        private void ThemeSetup()
        {
            if (WinApi.UseImmersiveDarkMode(Handle))
            {
                // Hacky way to forcefully redraw a window's title bar
                Opacity = 0.99;
                Opacity = 1;
            }

            CurrentColors.Update();

            BackColor = CurrentColors.BgColor;
            ForeColor = CurrentColors.TextColor;

            foreach (Control ctrl in EnumerateControls(this))
            {
                if (ctrl is TextBox || ctrl is ComboBox || ctrl is NumericUpDown)
                {
                    ctrl.BackColor = CurrentColors.BgTextFields;
                    ctrl.ForeColor = CurrentColors.TextColor;
                }
                else if (ctrl is System.Windows.Forms.Label || ctrl is CheckBox || ctrl is RadioButton || ctrl is GroupBox)
                {
                    ctrl.ForeColor = CurrentColors.TextColor;
                }
                else if (ctrl is Panel panel)
                {
                    panel.BackColor = panel.Name.StartsWith("panelSeparator")
                        ? CurrentColors.AccentPurple
                        : CurrentColors.BgColor;
                }
            }

            menuStrip.BackColor = CurrentColors.BgMenu;
            statusStrip.BackColor = CurrentColors.BgMenu;
            toolStripStatusLabelStatus.ForeColor = CurrentColors.TextColor;

            switch (ConnectionManager.State)
            {
                case ConnectionState.Disconnected:
                case ConnectionState.Connecting:
                case ConnectionState.UpdatingPresence:
                    textBoxID.BackColor = CurrentColors.BgTextFields;
                    break;
                case ConnectionState.Connected:
                    textBoxID.BackColor = CurrentColors.BgTextFieldsSuccess;
                    break;
                case ConnectionState.Error:
                    textBoxID.BackColor = CurrentColors.BgTextFieldsError;
                    break;
            }

            ToolStripManager.Renderer = settings.darkMode
                ? (ToolStripRenderer)new DarkModeRenderer()
                : new LightModeRenderer();

            StyleActionButton(buttonConnect, CurrentColors.AccentOrange, CurrentColors.AccentOrangeHover);
            StyleActionButton(buttonUpdatePresence, CurrentColors.AccentPurple, CurrentColors.AccentPurpleHover);
            buttonDisconnect.FlatStyle = FlatStyle.Flat;
            buttonDisconnect.FlatAppearance.BorderColor = CurrentColors.BgActive;
            buttonDisconnect.FlatAppearance.MouseOverBackColor = settings.darkMode
                ? CurrentColors.BgHover
                : Color.FromArgb(215, 218, 224);
            buttonDisconnect.FlatAppearance.MouseDownBackColor = settings.darkMode
                ? CurrentColors.BgActive
                : Color.FromArgb(202, 206, 214);
            buttonDisconnect.BackColor = settings.darkMode ? CurrentColors.BgInactive : Color.FromArgb(230, 232, 236);
            buttonDisconnect.ForeColor = CurrentColors.TextColor;
        }

        private static void StyleActionButton(Button button, Color background, Color hover)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = hover;
            button.FlatAppearance.MouseDownBackColor = background;
            button.BackColor = background;
            button.ForeColor = background == CurrentColors.AccentOrange
                ? Color.FromArgb(28, 22, 18)
                : CurrentColors.ButtonText;
        }

        private void ConfigureProfileMenu()
        {
            var profileItem = new ToolStripMenuItem("Profiles…")
            {
                Name = "profilesToolStripMenuItem"
            };
            profileItem.Click += ManageProfiles;
            fileToolStripMenuItem.DropDownItems.Insert(3, new ToolStripSeparator());
            fileToolStripMenuItem.DropDownItems.Insert(4, profileItem);
        }

        private void InvokeIfActive(MethodInvoker action)
        {
            if (action == null || shutdownGate.IsShutdown || IsDisposed || !IsHandleCreated)
                return;

            try
            {
                BeginInvoke(new MethodInvoker(() =>
                {
                    if (!shutdownGate.IsShutdown && !IsDisposed)
                        action();
                }));
            }
            catch (InvalidOperationException)
            {
                // The form can lose its handle between the check and BeginInvoke.
            }
        }

        private void StartTimerIfActive(Timer timer)
        {
            lock (shutdownLock)
            {
                if (!shutdownGate.IsShutdown)
                    timer.Start();
            }
        }

        private void StopTimerIfActive(Timer timer)
        {
            lock (shutdownLock)
            {
                if (!shutdownGate.IsShutdown)
                    timer.Stop();
            }
        }

        private void ShutdownResources()
        {
            lock (shutdownLock)
            {
                if (!shutdownGate.TryBeginShutdown())
                    return;

                shutdownCancellation.Cancel();
                restartTimer.Elapsed -= RestartTimer_Elapsed;
                localTimeTimer.Elapsed -= LocalTimeTimer_Elapsed;
                restartTimer.Stop();
                restartTimer.Dispose();
                localTimeTimer.Stop();
                localTimeTimer.Dispose();

                DisposeRpcClient();
            }
        }

        private void DisposeRpcClient()
        {
            var activeClient = client;
            client = null;
            if (activeClient == null)
                return;

            activeClient.OnPresenceUpdate -= ClientOnPresenceUpdate;
            activeClient.OnError -= ClientOnError;
            activeClient.OnConnectionFailed -= ClientOnConnFailed;
            activeClient.OnReady -= ClientOnReady;
            if (!activeClient.IsDisposed)
                activeClient.Dispose();
        }

        /// <summary>
        /// Will be called 10 seconds after a failed connection to try and reconnect.
        /// </summary>
        private void RestartTimer_Elapsed(object sender, System.Timers.ElapsedEventArgs e)
        {
            if (shutdownGate.IsShutdown)
                return;

            if (restartAttemptsLeft == 0)
            {
                restartAttemptsLeft = -1;
                InvokeIfActive(() => Disconnect());
                return;
            }

            if (restartAttemptsLeft == -1)
                restartAttemptsLeft = restartAttempts;

            restartAttemptsLeft--;

            InvokeIfActive(() => Connect());
        }

        /// <summary>
        /// Will be called at midnight to update presence.
        /// </summary>
        private void LocalTimeTimer_Elapsed(object sender, System.Timers.ElapsedEventArgs e)
        {
            if (shutdownGate.IsShutdown)
                return;

            InvokeIfActive(() => SetPresence());
        }

        /// <summary>
        /// Checks if the app has crashed in the previous session.
        /// </summary>
        private async void CheckIfCrashed()
        {
            if (shutdownGate.IsShutdown || !settings.crashReports || AppCenterSecret.Value == "{app secret}")
                return;

            if (!await Crashes.HasCrashedInLastSessionAsync())
                return;

            if (shutdownGate.IsShutdown)
                return;

            var report = await Crashes.GetLastSessionCrashReportAsync();

            if (shutdownGate.IsShutdown || report == null)
                return;

            new ErrorReportViewer(report.StackTrace).ShowDialog();
        }

        /// <summary>
        /// Checks for updates.
        /// </summary>
        /// <param name="manual"><see langword="True"/> if the user requested the check, <see langword="false"/> otherwise.</param>
        private async void CheckForUpdates(bool manual = false)
        {
            if (shutdownGate.IsShutdown)
                return;

            IReadOnlyList<Release> releases;

            // Fetching all releases
            try
            {
                releases = await githubClient.Repository.Release.GetAll(
                    UpdateArtifactDownloader.RepositoryOwner, UpdateArtifactDownloader.RepositoryName);
            }
            catch (Exception e)
            {
                // If there's no internet or Github is down, do nothing, unless it's a user requested update check
                if (shutdownGate.IsShutdown)
                    return;

                if (manual)
                    MessageBox.Show(this, e.Message, Strings.error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (shutdownGate.IsShutdown)
                return;

            if (releases == null || releases.Count == 0)
            {
                latestRelease = null;
                if (manual)
                    MessageBox.Show(this, Strings.noUpdatesFound, Strings.information, MessageBoxButtons.OK, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1);
                return;
            }

            latestRelease = releases[0];
            string latestStr = latestRelease.TagName;

            if (latestStr == settings.ignoreVersion && !manual)
                return; // The user ignored this version; this gets ignored if the user requested the update check manually, maybe they changed their mind?

            Version current = VersionHelper.GetVersion(Application.ProductVersion);
            Version latest = VersionHelper.GetVersion(latestStr);

            if (current.CompareTo(latest) < 0) // If update is available...
            {
                var changelogBuilder = new System.Text.StringBuilder(); // ...build the changelog...

                foreach (var release in releases)
                {
                    Version releaseVer = VersionHelper.GetVersion(release.TagName);

                    if (releaseVer.Equals(current))
                        break;

                    var releaseBodyArr = release.Body.Split("\r\n".ToCharArray());
                    var releaseBody = "";

                    // Removing 1st ("Changes:") and 2 last lines (description to exe and zip files) from the changelog
                    for (int i = 1; i < releaseBodyArr.Length - 3; i++)
                    {
                        releaseBody += releaseBodyArr[i] + "\r\n";
                    }

                    changelogBuilder
                        .Append("<h3>" + release.Name + "</h3>")
                        .Append(CommonMarkConverter.Convert(releaseBody.Trim()));
                }

                string changelog = changelogBuilder.ToString();

                downloadUpdateToolStripMenuItem.Visible = true; // ...activate the "Download update" button...
                MaximizeFromTray(); // ...make sure the app window is shown if it was minimized...

                var messageBox = new UpdatePrompt(current, latest, changelog).ShowDialog(); // ...and show a dialog box telling there's an update
                if (shutdownGate.IsShutdown)
                    return;

                if (messageBox == DialogResult.Yes)
                {
                    DownloadAndInstallUpdate();
                    downloadUpdateToolStripMenuItem.Enabled = false;
                }
                else if (messageBox == DialogResult.Ignore)
                {
                    settings.ignoreVersion = latestStr;
                    Analytics.TrackEvent("Ignored an update", new Dictionary<string, string> {
                        { "Version", latestStr }
                    });
                }

                checkUpdatesToolStripMenuItem.Checked = settings.checkUpdates;

                if (!settings.checkUpdates || messageBox == DialogResult.Ignore)
                    downloadUpdateToolStripMenuItem.Visible = false; // If user doesn't want update notifications, let's not bother them
            }
            else if (manual) // If there's no update available and it was a user initiated update check, notify them about it
                MessageBox.Show(this, Strings.noUpdatesFound, Strings.information, MessageBoxButtons.OK, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1);
        }

        /// <summary>
        /// Downloading and installing latest update from GitHub.
        /// </summary>
        public async void DownloadAndInstallUpdate()
        {
            if (shutdownGate.IsShutdown || latestRelease == null)
                return; // Probably shouldn't happen, but just in case

            CancellationToken cancellationToken = shutdownCancellation.Token;
            // Check whether the application is installed or used as a portable app.
            bool portable = !Application.StartupPath.EndsWith("Roaming\\CustomRP", StringComparison.OrdinalIgnoreCase);
            ReleaseAsset selectedAsset = null;
            string verifiedArtifactPath = null;

            while (true)
            {
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    selectedAsset = UpdateArtifactDownloader.SelectAsset(latestRelease.Assets, portable);
                    string expectedDigest = await UpdateArtifactDownloader.GetAssetDigestAsync(selectedAsset.Id, cancellationToken);
                    cancellationToken.ThrowIfCancellationRequested();
                    string extension = portable ? ".zip" : ".exe";
                    verifiedArtifactPath = await UpdateArtifactDownloader.DownloadAndVerifyAsync(
                        selectedAsset.BrowserDownloadUrl, expectedDigest, selectedAsset.Size, extension, DownloadProgress, cancellationToken);
                    cancellationToken.ThrowIfCancellationRequested();

                    if (!portable && !AuthenticodeVerifier.IsTrustedSigned(verifiedArtifactPath))
                        throw new InvalidDataException("The downloaded installer has an invalid Authenticode signature.");

                    if (portable)
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = "explorer.exe",
                            Arguments = "/select,\"" + verifiedArtifactPath + "\"",
                            UseShellExecute = true
                        });
                    }
                    else
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = verifiedArtifactPath,
                            WorkingDirectory = Application.StartupPath,
                            UseShellExecute = false
                        });
                    }

                    Application.Exit();
                    break;
                }
                catch
                {
                    try
                    {
                        if (!string.IsNullOrEmpty(verifiedArtifactPath) && File.Exists(verifiedArtifactPath))
                            File.Delete(verifiedArtifactPath);
                    }
                    catch
                    {
                    }
                    verifiedArtifactPath = null;

                    if (cancellationToken.IsCancellationRequested || shutdownGate.IsShutdown)
                        return;

                    var result = MessageBox.Show(this, Strings.errorUpdateFailed, Strings.error, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1);

                    if (result == DialogResult.Yes)
                        continue;
                    else if (result == DialogResult.No && selectedAsset != null)
                        Utils.OpenInBrowser("https://github.com/" + UpdateArtifactDownloader.RepositoryOwner + "/"
                            + UpdateArtifactDownloader.RepositoryName + "/releases/latest");

                    downloadUpdateToolStripMenuItem.Enabled = true;
                    downloadUpdateToolStripMenuItem.Text = res.GetString("downloadUpdateToolStripMenuItem.Text");

                    break;
                }
            }
        }

        /// <summary>
        /// Provides visual feedback for downloading.
        /// </summary>
        private void DownloadProgress(int percentage)
        {
            if (shutdownGate.IsShutdown || IsDisposed || downloadUpdateToolStripMenuItem.IsDisposed)
                return;

            downloadUpdateToolStripMenuItem.Text = percentage.ToString(CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>
        /// Initializes connection to the Discord API.
        /// </summary>
        /// <returns><see langword="False"/> if ID isn't set or something happened when establishing the connection, otherwise <see langword="true"/>.</returns>
        private bool Init()
        {
            if (shutdownGate.IsShutdown)
                return false;

            string id = settings.id != "" ? settings.id : defaultID;

            DisposeRpcClient();

            client = new DiscordRpcClient(id, (int)settings.pipe); // Assigning the ID
            client.OnPresenceUpdate += ClientOnPresenceUpdate;
            client.OnError += ClientOnError;
            client.OnConnectionFailed += ClientOnConnFailed;
            client.OnReady += ClientOnReady;

            client.Logger = new TimestampFileLogger(Application.StartupPath + "\\logs");

            return client.Initialize();
        }

        /// <summary>
        /// Will be called if successfully connected and sent the presence payload.
        /// </summary>
        private void ClientOnPresenceUpdate(object sender, DiscordRPC.Message.PresenceMessage args)
        {
            if (shutdownGate.IsShutdown)
                return;

            var activeClient = client;
            if (activeClient == null || activeClient.IsDisposed)
                return;

            var presence = activeClient.CurrentPresence;

            ConnectionManager.State = ConnectionState.Connected;

            InvokeIfActive(() =>
            {
                textBoxID.BackColor = CurrentColors.BgTextFieldsSuccess;
                toolStripStatusLabelStatus.Text = Strings.statusConnected;
            });

            // This only tracks whether or not the presence has those parameters set, not their content
            Analytics.TrackEvent("Updated presence", new Dictionary<string, string> {
                { "Party", presence.HasParty().ToString() },
                { "Timestamp", ((TimestampType)settings.timestamps).ToString() },
                { "Big image", (!string.IsNullOrEmpty(presence.Assets?.LargeImageID)).ToString() },
                { "Small image", (!string.IsNullOrEmpty(presence.Assets?.SmallImageID)).ToString() },
                { "Buttons", buttonsList.Count.ToString() }
            });

            StopTimerIfActive(restartTimer);
        }

        /// <summary>
        /// Will be called if failed connecting (due to bad app id or anything else).
        /// </summary>
        private void ClientOnError(object sender, DiscordRPC.Message.ErrorMessage args)
        {
            if (shutdownGate.IsShutdown)
                return;

            ConnectionManager.State = ConnectionState.Error;

            InvokeIfActive(() =>
            {
                if (buttonConnect.Enabled) // Ignore if the user disconnected before connection was established
                    return;

                textBoxID.BackColor = CurrentColors.BgTextFieldsError;
                toolStripStatusLabelStatus.Text = Strings.statusError;
                if (args.Code != DiscordRPC.Message.ErrorCode.UnknownError)
                    MessageBox.Show(this, args.Message, Strings.error, MessageBoxButtons.OK, MessageBoxIcon.Error);
            });

            if (ConnectionManager.HasChanged()) // Ignore repeated calls caused by auto reconnect
                Analytics.TrackEvent("Connection error");

            StartTimerIfActive(restartTimer);
        }

        /// <summary>
        /// Will be called if failed connecting (usually due to Discord being closed).
        /// </summary>
        private void ClientOnConnFailed(object sender, DiscordRPC.Message.ConnectionFailedMessage args)
        {
            if (shutdownGate.IsShutdown)
                return;

            InvokeIfActive(() =>
            {
                if (buttonConnect.Enabled) // Ignore if the user disconnected before connection was established
                    return;

                textBoxID.BackColor = CurrentColors.BgTextFieldsError;
                toolStripStatusLabelStatus.Text = Strings.statusConnectionFailed;
            });

            ConnectionManager.State = ConnectionState.Error;

            if (ConnectionManager.HasChanged()) // Ignore repeated calls caused by auto reconnect
                Analytics.TrackEvent("Connection failed");

            StartTimerIfActive(restartTimer);
        }

        /// <summary>
        /// Will be called as soon as CustomRP connects to Discord.
        /// </summary>
        private void ClientOnReady(object sender, DiscordRPC.Message.ReadyMessage args)
        {
            if (shutdownGate.IsShutdown)
                return;

            var activeClient = client;
            if (activeClient == null || activeClient.IsDisposed)
                return;

            InvokeIfActive(() =>
            {
                toolStripStatusLabelUsername.Text = activeClient.CurrentUser.Username;
                trayIcon.Text = $"{res.GetString("trayIcon.Text")}{(Program.IsSecondInstance ? " (2)" : "")}\n{activeClient.CurrentUser.Username}";

                buttonUpdatePresence.Enabled = true;

                ConnectionManager.State = ConnectionState.UpdatingPresence;
                toolStripStatusLabelStatus.Text = Strings.statusUpdatingPresence;

                SetPresence();
            });
        }

        /// <summary>
        /// Sets up new presence from the settings.
        /// </summary>
        /// <returns><see langword="True"/> if presence was successfully set, <see langword="false"/> otherwise.</returns>
        private bool SetPresence()
        {
            if (client == null || client.IsDisposed)
                return false;

            StopTimerIfActive(localTimeTimer);

            // Add ZWS character if details or state textboxes start a no-break space character
            foreach (var paramBox in new[] { textBoxDetails, textBoxState })
            {
                if (paramBox.Text.StartsWith(U00A0) && paramBox.Text.Length < paramBox.MaxLength)
                    paramBox.Text = paramBox.Text.Insert(0, U200B);
                // In case it doesn't fit but there's at least 2 space symbols, we can replace one of them with the zws
                else if (paramBox.Text.StartsWith(U00A0 + U00A0))
                    paramBox.Text = U200B + paramBox.Text.Substring(1);
                // In case it still doesn't fit, why would you even use spaces then, 128 characters is a long string
            }

            if (settings.partySize > settings.partyMax)
                settings.partyMax = settings.partySize;

            settings.detailsURL = settings.detailsURL.Trim();
            settings.stateURL = settings.stateURL.Trim();
            settings.largeKey = settings.largeKey.Trim();
            settings.largeURL = settings.largeURL.Trim();
            settings.smallKey = settings.smallKey.Trim();
            settings.smallURL = settings.smallURL.Trim();
            settings.button1URL = settings.button1URL.Trim();
            settings.button2URL = settings.button2URL.Trim();

            var rp = new RichPresence()
            {
                Name = settings.name,
                Type = (ActivityType)settings.type,
                StatusDisplay = (StatusDisplayType)settings.display,
                Details = settings.details,
                State = settings.state,
                Party = new Party()
                {
                    ID = (settings.partySize > 0 && settings.partyMax > 0) ? "CustomRP" : "",
                    Size = (int)settings.partySize,
                    Max = (int)settings.partyMax
                },
            };

            Uri tempUri;

            /* Unused
            string GetProcessedURL(Uri origUri)
            {
                if (!origUri.Host.Contains("discordapp"))
                    return origUri.AbsoluteUri;

                var newUri = new UriBuilder(origUri.AbsoluteUri);
                var newQuery = origUri.ParseQueryString();

                newQuery.Remove("ex");
                newQuery.Remove("is");
                newQuery.Remove("hm");
                newUri.Query = newQuery.ToString();

                return newUri.Uri.AbsoluteUri;
            }
            */

            string ProcessURL(string url, int maxLength)
            {
                string normalized;
                if (!HttpUrlValidator.TryNormalize(url, maxLength, out normalized))
                    throw new InvalidOperationException(Strings.errorInvalidURL);

                return normalized;
            }

            try
            {
                settings.detailsURL = ProcessURL(settings.detailsURL, textBoxDetailsURL.MaxLength);
                settings.stateURL = ProcessURL(settings.stateURL, textBoxStateURL.MaxLength);
                rp.DetailsUrl = settings.detailsURL;
                rp.StateUrl = settings.stateURL;
            }
            catch (Exception e)
            {
                MessageBox.Show(e.Message, Strings.error, MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1);

                return false;
            }

            string Proxify(string key)
            {
                if (key != null)
                    return Regex.Replace(key, @"//((cdn)|(media))\.discordapp\.((com)|(net))/", "//customrp.xyz/proxy/");

                return key;
            };

            try
            {
                // Thank you Discord, very cool
                bool IsMpExternalStringOverLimit(Uri uri)
                {
                    return $"mp:external/43 characters that probably represent an id/{Uri.EscapeDataString(uri.Query)}/{uri.Scheme}/{(uri.IdnHost == "media.discordapp.net" ? "cdn.discordapp.com" : uri.IdnHost)}{uri.AbsolutePath}".Length > 256;
                }

                if (Uri.TryCreate(settings.smallKey, UriKind.Absolute, out tempUri))
                {
                    if (IsMpExternalStringOverLimit(tempUri))
                        throw new ArgumentException("Small");

                    settings.smallKey = tempUri.AbsoluteUri.Replace(tempUri.Host, tempUri.IdnHost);
                }

                if (Uri.TryCreate(settings.largeKey, UriKind.Absolute, out tempUri))
                {
                    if (IsMpExternalStringOverLimit(tempUri))
                        throw new ArgumentException("Large");

                    settings.largeKey = tempUri.AbsoluteUri.Replace(tempUri.Host, tempUri.IdnHost);
                }

                settings.largeURL = ProcessURL(settings.largeURL, textBoxLargeURL.MaxLength);
                settings.smallURL = ProcessURL(settings.smallURL, textBoxSmallURL.MaxLength);

                rp.Assets = new Assets()
                {
                    LargeImageKey = Proxify(settings.largeKey),
                    LargeImageText = settings.largeText,
                    LargeImageUrl = settings.largeURL,
                    SmallImageKey = Proxify(settings.smallKey),
                    SmallImageText = settings.smallText,
                    SmallImageUrl = settings.smallURL,
                };
            }
            catch (Exception e)
            {
                if (e is ArgumentException)
                    MessageBox.Show(Strings.errorInvalidImageURL + " (" + res.GetString("label" + e.Message + ".Text") + ")", Strings.error, MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1);
                else
                    MessageBox.Show(e.Message, Strings.error, MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1);

                return false;
            }
            finally
            {
                Utils.SaveSettings();
            }

            buttonsList.Clear();

            // This try block technically isn't necessary, except if you screw up URL field processing (ask me how I know)
            try
            {
                settings.button1URL = ProcessURL(settings.button1URL, textBoxButton1URL.MaxLength);
                settings.button2URL = ProcessURL(settings.button2URL, textBoxButton2URL.MaxLength);
                Utils.SaveSettings();

                if (settings.button1Text != "" && settings.button1URL != "")
                    buttonsList.Add(new DButton()
                    {
                        Label = settings.button1Text,
                        Url = settings.button1URL
                    });

                if (settings.button2Text != "" && settings.button2URL != "")
                    buttonsList.Add(new DButton()
                    {
                        Label = settings.button2Text,
                        Url = settings.button2URL
                    });
            }
            catch
            {
                MessageBox.Show(Strings.errorInvalidURL, Strings.error, MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1);
                return false;
            }

            rp.Buttons = buttonsList.ToArray();

            switch ((TimestampType)settings.timestamps)
            {
                case TimestampType.SinceLastConnection: rp.Timestamps = new Timestamps(timestampConnected); break;
                case TimestampType.SinceStartup: rp.Timestamps = new Timestamps(timestampStarted); break;
                case TimestampType.SincePresenceUpdate: rp.Timestamps = Timestamps.Now; break;
                case TimestampType.LocalTime:
                    rp.Timestamps = new Timestamps(DateTime.UtcNow.Subtract(new TimeSpan(DateTime.Now.Hour, DateTime.Now.Minute, DateTime.Now.Second)));
                    localTimeTimer.Interval = DateTime.Today.AddDays(1).AddSeconds(5).Subtract(DateTime.Now).TotalMilliseconds;
                    break;
                case TimestampType.Custom:
                    DateTime customTimestampStart = dateTimePickerTimestampStart.Value.ToUniversalTime();
                    DateTime customTimestampEnd = dateTimePickerTimestampEnd.Value.ToUniversalTime();
                    /* Not needed anymore
                    /// I must apologize preemptively for this monster of an if-statement
                    /// Timestamps before 2001-09-09 01:46:40 UTC only work if you have a "dumb" presence (the one that only has ID,
                    /// timestamp and small image fields set)
                    /// Technically, it doesn't even matter what date you put in the rich presence timestamp, since it only shows the hours
                    /// since/to the timestamp
                    if (customTimestampStart.CompareTo(new DateTime(2001, 9, 9, 1, 46, 40, DateTimeKind.Utc)) < 0 &&
                        !(string.IsNullOrEmpty(settings.details) && string.IsNullOrEmpty(settings.state) && settings.partySize == 0 &&
                        settings.partyMax == 0 && string.IsNullOrEmpty(settings.largeKey) && string.IsNullOrEmpty(settings.largeText) &&
                        string.IsNullOrEmpty(settings.smallText) && string.IsNullOrEmpty(settings.button1Text) &&
                        string.IsNullOrEmpty(settings.button1URL) && string.IsNullOrEmpty(settings.button2Text) &&
                        string.IsNullOrEmpty(settings.button2URL)))
                    {
                        customTimestampStart = new DateTime(2002, 1, 1, customTimestampStart.Hour, customTimestampStart.Minute, customTimestampStart.Second, DateTimeKind.Utc);
                    */
                    if (checkBoxTimestampEnd.Checked)
                        rp.Timestamps = new Timestamps(customTimestampStart, customTimestampEnd);
                    else
                        rp.Timestamps = customTimestampStart.CompareTo(DateTime.UtcNow) < 0
                            ? new Timestamps(customTimestampStart) : new Timestamps(DateTime.UtcNow, customTimestampStart);
                    break;
            }

            try
            {
                client.SetPresence(rp);
                ConnectionManager.State = ConnectionState.UpdatingPresence;
                toolStripStatusLabelStatus.Text = Strings.statusUpdatingPresence;
            }
            catch (Exception e)
            {
                MessageBox.Show(e.Message, Strings.error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }

            if ((TimestampType)settings.timestamps == TimestampType.LocalTime)
                StartTimerIfActive(localTimeTimer);

            return true;
        }

        /// <summary>
        /// Sets up the startup link for the app.
        /// </summary>
        private void StartupSetup()
        {
            try
            {
                if (settings.runOnStartup && !File.Exists(linkPath)) // If run on startup is enabled and the link isn't in the Startup folder
                {
                    IWshRuntimeLibrary.WshShell wsh = new IWshRuntimeLibrary.WshShell();
                    IWshRuntimeLibrary.IWshShortcut shortcut = wsh.CreateShortcut(linkPath) as IWshRuntimeLibrary.IWshShortcut;
                    shortcut.Description = "Discord Custom Rich Presence Manager";
                    shortcut.TargetPath = Application.StartupPath + @"\CustomRP.exe";
                    shortcut.WorkingDirectory = Application.StartupPath + @"\";
                    if (Program.IsSecondInstance)
                        shortcut.Arguments = "--second-instance";
                    shortcut.Save();
                }
                else if (!settings.runOnStartup && File.Exists(linkPath)) // If run on startup is disabled and the link is in the Startup folder
                    File.Delete(linkPath);
            }
            catch (Exception e)
            {
                // I *think* this would only happen if an antivirus would intervene saving/deleting a file in a user folder,
                // therefore I'm just allowing the user to quickly try changing the option again
                runOnStartupToolStripMenuItem.Checked = !settings.runOnStartup;
                MessageBox.Show($"{Strings.errorStartupShortcut} {e.Message}", Strings.error, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// Called when you drag a file into app's window.
        /// </summary>
        private void DragDropEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effect = DragDropEffects.All;
            else
                e.Effect = DragDropEffects.None;
        }

        /// <summary>
        /// Called upon dropping a file.
        /// </summary>
        private void DragDropHandler(object sender, DragEventArgs e)
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
                LoadPreset(files[0]); // If multiple files are passed, only the first one gets imported
        }

        /// <summary>
        /// Called when you close the main window with the X button.
        /// </summary>
        private void MinimizeToTray(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing) // Checks if it was closed by user and not by system in a shutdown, for example
            {
                // Prevent closing and hide the window to tray instead
                e.Cancel = true;
                Hide();

                if (!(settings.startMinimized || wasTooltipShown))
                {
                    // Show a tooltip if it wasn't shown already and if the app doesn't start minimized 
                    trayIcon.ShowBalloonTip(500);
                    wasTooltipShown = true;
                }
            }
        }

        /// <summary>
        /// Called when you click the tray icon, balloon tip, or the "Open" option in the tray menu.
        /// </summary>
        private void MaximizeFromTray(object sender, EventArgs e)
        {
            if (e is MouseEventArgs ev && ev.Button != MouseButtons.Left)
                return;

            MaximizeFromTray();
        }

        /// <summary>
        /// Maximizes the window.
        /// </summary>
        private void MaximizeFromTray()
        {
            switch (ConnectionManager.State) // Because invoking doesn't work while the form is hidden
            {
                case ConnectionState.Disconnected:
                    textBoxID.BackColor = CurrentColors.BgTextFields;
                    toolStripStatusLabelStatus.Text = Strings.statusDisconnected;
                    break;
                case ConnectionState.Connecting:
                    textBoxID.BackColor = CurrentColors.BgTextFields;
                    toolStripStatusLabelStatus.Text = Strings.statusConnecting;
                    break;
                case ConnectionState.UpdatingPresence:
                    textBoxID.BackColor = CurrentColors.BgTextFields;
                    toolStripStatusLabelStatus.Text = Strings.statusUpdatingPresence;
                    break;
                case ConnectionState.Connected:
                    textBoxID.BackColor = CurrentColors.BgTextFieldsSuccess;
                    toolStripStatusLabelStatus.Text = Strings.statusConnected;
                    break;
                case ConnectionState.Error:
                    textBoxID.BackColor = CurrentColors.BgTextFieldsError;
                    toolStripStatusLabelStatus.Text = Strings.statusError;
                    break;
            }

            Show();
            Activate();
        }

        /// <summary>
        /// Called when you press New Preset button.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void NewPreset(object sender, EventArgs e)
        {
            if (MessageBox.Show(this, Strings.newPresetConfirmation, Application.ProductName, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.No)
                return;

            if (ConnectionManager.State != ConnectionState.Disconnected)
                Disconnect();

            textBoxID.Text = textBoxName.Text =
                textBoxDetails.Text = textBoxDetailsURL.Text =
                textBoxState.Text = textBoxStateURL.Text =
                comboBoxLargeKey.Text = comboBoxSmallKey.Text =
                textBoxLargeText.Text = textBoxSmallText.Text =
                textBoxLargeURL.Text = textBoxSmallURL.Text =
                textBoxButton1Text.Text = textBoxButton1URL.Text =
                textBoxButton2Text.Text = textBoxButton2URL.Text = "";
            comboBoxType.SelectedValue = ActivityType.Playing;
            comboBoxDisplay.SelectedValue = StatusDisplayType.Name;
            numericUpDownPartySize.Value = numericUpDownPartyMax.Value = 0;
            radioButtonLastConnection.Checked = true;
            checkBoxTimestampEnd.Checked = false;
        }

        private void ManageProfiles(object sender, EventArgs e)
        {
            string previousApplicationId = settings.id ?? string.Empty;
            bool wasConnected = buttonDisconnect.Enabled;

            using (var dialog = new ProfileManagerForm())
            {
                if (dialog.ShowDialog(this) != DialogResult.OK || !dialog.PresenceChanged)
                    return;
            }

            try
            {
                ProfileStoreRuntime.ApplyActiveProfile(settings);
                RefreshProfileControls();

                if (wasConnected)
                {
                    if (previousApplicationId != (settings.id ?? string.Empty))
                        Reconnect();
                    else
                        SetPresence();
                }
            }
            catch (Exception exception)
            {
                MessageBox.Show(this, "The selected profile could not be applied." + Environment.NewLine + Environment.NewLine + exception.Message,
                    Strings.error, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void RefreshProfileControls()
        {
            foreach (Control control in EnumerateControls(this))
            {
                foreach (Binding binding in control.DataBindings)
                    binding.ReadValue();
            }

            comboBoxType.SelectedValue = (ActivityType)settings.type;
            comboBoxDisplay.SelectedValue = (StatusDisplayType)settings.display;
            switch ((TimestampType)settings.timestamps)
            {
                case TimestampType.SinceLastConnection: radioButtonLastConnection.Checked = true; break;
                case TimestampType.SincePresenceUpdate: radioButtonPresence.Checked = true; break;
                case TimestampType.SinceStartup: radioButtonStartTime.Checked = true; break;
                case TimestampType.LocalTime: radioButtonLocalTime.Checked = true; break;
                case TimestampType.Custom: radioButtonCustom.Checked = true; break;
            }
            tableLayoutPanelCustomTimestamps.Enabled = radioButtonCustom.Checked;
            dateTimePickerTimestampEnd.Enabled = checkBoxTimestampEnd.Checked;
        }

        /// <summary>
        /// Base function for loading a preset.
        /// </summary>
        /// <param name="file">A file stream of the preset file.</param>
        private void LoadPreset(Stream file)
        {
            try
            {
                Preset preset = PresetFileReader.Read(file);

                bool wasConnected = buttonDisconnect.Enabled;
                bool isNewID = settings.id != (preset.ID ?? "");
                if (!PresetSettingsTransaction.Apply(settings, preset, Utils.SaveSettings))
                    return;

                comboBoxType.SelectedValue = (ActivityType)settings.type;
                comboBoxDisplay.SelectedValue = (StatusDisplayType)settings.display;

                switch ((TimestampType)settings.timestamps)
                {
                    case TimestampType.SinceLastConnection: radioButtonLastConnection.Checked = true; break;
                    case TimestampType.SincePresenceUpdate: radioButtonPresence.Checked = true; break;
                    case TimestampType.SinceStartup: radioButtonStartTime.Checked = true; break;
                    case TimestampType.LocalTime: radioButtonLocalTime.Checked = true; break;
                    case TimestampType.Custom: radioButtonCustom.Checked = true; break;
                }

                Analytics.TrackEvent("Loaded a preset");

                if (!wasConnected)
                    return;

                if (isNewID || ConnectionManager.State != ConnectionState.Connected)
                    Reconnect();
                else
                    SetPresence();
            }
            catch (Exception ex)
            {
                MessageBox.Show(Strings.errorInvalidPresetFile + Environment.NewLine + Environment.NewLine + ex.Message,
                    Strings.error, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                file.Close();
            }
        }

        /// <summary>
        /// Called when you press Load Preset button.
        /// </summary>
        private void LoadPreset(object sender, EventArgs e)
        {
            var presetFile = new OpenFileDialog()
            {
                Filter = "CustomRP Preset|*.crp"
            };

            if (presetFile.ShowDialog() != DialogResult.OK)
                return;

            try
            {
                LoadPreset(presetFile.OpenFile());
            }
            catch
            {
                MessageBox.Show(Strings.errorInvalidPresetFile, Strings.error, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// Loads preset from a file.
        /// </summary>
        /// <param name="filePath">The path to the preset file.</param>
        private void LoadPreset(string filePath)
        {
            try
            {
                LoadPreset(File.OpenRead(filePath));
            }
            catch
            {
                MessageBox.Show(Strings.errorInvalidPresetFile, Strings.error, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// Called when you press Save Preset button.
        /// </summary>
        private void SavePreset(object sender, EventArgs e)
        {
            var presetFile = new SaveFileDialog()
            {
                Filter = "CustomRP Preset|*.crp"
            };

            if (presetFile.ShowDialog() != DialogResult.OK || presetFile.FileNames.Length == 0)
                return;

            while (true)
            {
                try
                {
                    PresetFileWriter.Write(presetFile.FileName, PresetSettingsTransaction.CreatePreset(settings));

                    Analytics.TrackEvent("Saved a preset");

                    return;
                }
                catch (Exception ex)
                {
                    if (MessageBox.Show(ex.Message, Strings.error, MessageBoxButtons.RetryCancel, MessageBoxIcon.Error) == DialogResult.Cancel)
                        return;
                }
            }
        }

        /// <summary>
        /// Called when you press Upload Assets button.
        /// </summary>
        private void OpenDiscordSite(object sender, EventArgs e)
        {
            if (settings.id == "")
            {
                MessageBox.Show(Strings.errorNoID, Strings.error, MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1);
                return;
            }

            Utils.OpenInBrowser("https://discord.com/developers/applications/" + settings.id + "/rich-presence/assets");
        }

        /// <summary>
        /// Called when you click File -> Quit or right-click on the tray icon and choose Quit.
        /// </summary>
        private void Quit(object sender, EventArgs e)
        {
            if (Utils.SaveSettings())
                Application.Exit();
        }

        /// <summary>
        /// Called when you press anything in Settings submenu of menu strip.
        /// </summary>
        /// <exception cref="NotImplementedException">In case I forgot something.</exception>
        private void SaveMenuSettings(object sender, EventArgs e)
        {
            if (loading)
                return;

            var setting = (ToolStripMenuItem)sender;
            var properName = setting.Name.Replace("ToolStripMenuItem", "");

            switch (properName)
            {
                case "runOnStartup":
                    // Apparently property binding doesn't work either for checkboxes or for bool variables
                    settings.runOnStartup = setting.Checked;
                    StartupSetup();
                    break;
                case "startMinimized":
                    settings.startMinimized = setting.Checked;
                    break;
                case "autoconnect":
                    settings.autoconnect = setting.Checked;
                    break;
                case "checkUpdates":
                    settings.checkUpdates = setting.Checked;
                    if (setting.Checked)
                        CheckForUpdates();
                    break;
                case "allowAnalytics":
                    settings.analytics = setting.Checked;
                    Analytics.SetEnabledAsync(setting.Checked);
                    break;
                case "allowCrashReports":
                    settings.crashReports = setting.Checked;
                    if (AppCenterSecret.Value != "{app secret}")
                        Crashes.SetEnabledAsync(setting.Checked);
                    break;
                case "darkMode":
                    settings.darkMode = setting.Checked;
                    ThemeSetup();
                    break;
                default:
                    throw new NotImplementedException(properName);
            }

            Utils.SaveSettings();
        }

        /// <summary>
        /// Called when you change the language.
        /// </summary>
        private void ChangeLanguage(object sender, EventArgs e)
        {
            var lang = (ToolStripMenuItem)sender;

            settings.language = (string)lang.Tag;
            settings.changedLanguage = true;
            settings.wasConnected = buttonDisconnect.Enabled;
            Utils.SaveSettings();
            Program.AppMutex.Close();
            Application.Restart();
        }

        /// <summary>
        /// Called when you press on menu items that open websites.
        /// </summary>
        private void OpenSite(object sender, EventArgs e)
        {
            var item = (ToolStripMenuItem)sender;
            var url = (string)item.Tag;

            Utils.OpenInBrowser(url.Replace("docs.customrp.xyz/", "docs.customrp.xyz/" + localeUrl));
        }

        /// <summary>
        /// Called when you press on a translator's or supporter's nickname.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OpenPersonsPage(object sender, EventArgs e)
        {
            var personItem = (ToolStripMenuItem)sender;

            if (personItem.Tag == null)
                return;

            var (personType, personUrl) = (ValueTuple<string, string>)personItem.Tag;

            if (string.IsNullOrWhiteSpace(personUrl))
                return;

            string personName = personItem.Text;

            if (personType == "supporter")
                personName = personName.Replace(" - ", "|").Split('|')[0]; // Doing this replacement thing just in case someone will have "-" in their nickname

            Analytics.TrackEvent("Clicked on a " + personType, new Dictionary<string, string> {
                { "Name", personName },
                { "URL", personUrl }
            });

            Utils.OpenInBrowser(personUrl);
        }

        /// <summary>
        /// Called when you press Check for updates... button.
        /// </summary>
        private void CheckForUpdates(object sender, EventArgs e) => CheckForUpdates(true);

        /// <summary>
        /// Called when you press About... button.
        /// </summary>
        private void ShowAbout(object sender, EventArgs e)
        {
            Analytics.TrackEvent("Opened about window");
            new About().ShowDialog(this);
        }

        /// <summary>
        /// Called when you press Download Update button.
        /// </summary>
        private void DownloadUpdate(object sender, EventArgs e)
        {
            downloadUpdateToolStripMenuItem.Enabled = false;
            DownloadAndInstallUpdate();
        }

        /// <summary>
        /// Called when you input into the ID textbox.
        /// </summary>
        /// <remarks>
        /// This is overcomplicated isn't it, but hey, at least it works with pasting as well!
        /// At least it used to. Huh.
        /// </remarks>
        private void OnlyNumbers(object sender, EventArgs e)
        {
            if (toAvoidRecursion || textBoxID.Text == "")
                return;

            textBoxID.ReadOnly = true; // Not sure if I need it?
            toAvoidRecursion = true; // Just so this handler doesn't get called again on...

            int sel = textBoxID.SelectionStart; // Current cursor position
            int changed = 0;

            string newline = "";

            foreach (var symbol in textBoxID.Text)
            {
                if (char.IsDigit(symbol))
                    newline += symbol;
                else
                    changed++;
            }

            if (changed > 0)
            {
                textBoxID.Text = newline; // ...this line
                textBoxID.SelectionStart = sel - changed;
                textBoxID.SelectionLength = 0;
            }

            textBoxID.ReadOnly = false;
            toAvoidRecursion = false;
        }

        /// <summary>
        /// Called when a presence type is changed in comboBoxType.
        /// </summary>
        private void PresenceTypeChanged(object sender, EventArgs e)
        {
            if (comboBoxType.Items.Count == 0 || comboBoxType.SelectedItem == null)
                return;

            ActivityType type = (ActivityType)comboBoxType.SelectedValue;

            if (!loading)
            {
                settings.type = (int)type;
                Utils.SaveSettings();
            }

            bool canHaveParty = true, canHaveTimestamps = true;

            if (type != ActivityType.Playing)
                canHaveParty = false;

            if (type == ActivityType.Competing)
                canHaveTimestamps = false;

            flowLayoutPanelParty.Enabled = canHaveParty;
            panelTimestamps.Enabled = canHaveTimestamps;
        }

        /// <summary>
        /// Called when a display type is changed in comboBoxDisplay.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void DisplayTypeChanged(object sender, EventArgs e)
        {
            if (comboBoxDisplay.Items.Count == 0 || comboBoxDisplay.SelectedItem == null)
                return;

            StatusDisplayType display = (StatusDisplayType)comboBoxDisplay.SelectedValue;

            if (!loading)
            {
                settings.display = (int)display;
                Utils.SaveSettings();
            }
        }

        /// <summary>
        /// Called on Leave event for all text fields except ID.
        /// </summary>
        private void TrimTextBoxes(object sender, EventArgs e)
        {
            Control box = (Control)sender;
            if (box.Text.StartsWith(U00A0))
                return;
            box.Text = box.Text.Trim();
        }

        /// <summary>
        /// Called on Validating event for all text fields except ID.
        /// </summary>
        private void LengthValidationFocus(object sender, System.ComponentModel.CancelEventArgs e)
        {
            dynamic box = sender;

            bool useBytes = box.Name.EndsWith("Button1Text") || box.Name.EndsWith("Button2Text");

            if (box.Text.Length == 1 || useBytes && !StringTools.WithinLength(box.Text, box.MaxLength))
            {
                e.Cancel = true;
                System.Media.SystemSounds.Beep.Play();
            }
        }

        /// <summary>
        /// Called on TextChanged event for all text fields except ID.
        /// </summary>
        private void LengthValidation(object sender, EventArgs e)
        {
            dynamic box = sender;

            bool useBytes = box.Name.EndsWith("Button1Text") || box.Name.EndsWith("Button2Text");

            box.BackColor = (box.Text.Length == 1 || useBytes && !StringTools.WithinLength(box.Text, box.MaxLength)) ? CurrentColors.BgTextFieldsError : CurrentColors.BgTextFields;
        }

        /// <summary>
        /// Shows the full content of most editable fields if the content is too big for the field.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void ShowFieldToolTip(object sender, EventArgs e)
        {
            if (!(sender is Control control) || string.IsNullOrEmpty(control.Text))
                return;

            // Measure the exact text width based on the control's font
            Size textSize = TextRenderer.MeasureText(control.Text, control.Font, control.ClientSize);
            int visibleWidth = control.ClientSize.Width;

            if (control is ComboBox comboBox)
                // Subtract the width of the dropdown arrow button
                visibleWidth -= SystemInformation.HorizontalScrollBarThumbWidth;
            else if (control is TextBox)
                // Apparently textSize is 5 pixels too long than the actual measurement, but when extracting the length
                // of the ComboBox's arrow, it accounts for that, but for TextBox you need to manually do that 
                visibleWidth += 5;

            // Toggle tooltip based on text clipping
            if (textSize.Width > visibleWidth)
                toolTipFieldContent.SetToolTip(control, control.Text);
            else
                toolTipFieldContent.SetToolTip(control, string.Empty);
        }

        /// <summary>
        /// Called on Validating event to validate party size values.
        /// </summary>
        private void PartySizeValidation(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (sender == numericUpDownPartyMax && numericUpDownPartyMax.Value == 0)
                numericUpDownPartySize.Value = 0;
            else if (numericUpDownPartySize.Value > numericUpDownPartyMax.Value)
            {
                numericUpDownPartyMax.Value = numericUpDownPartySize.Value;
                // If user sets max value less than current value, play error sound, but not if user sets current value more than max
                if (sender == numericUpDownPartyMax) System.Media.SystemSounds.Beep.Play();
            }
        }

        /// <summary>
        /// Called when a timestamp radiobutton changed.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void TimestampsChanged(object sender, EventArgs e)
        {
            if (loading)
                return;

            RadioButton btn = (RadioButton)sender;

            if (!btn.Checked)
                return;

            // settings.timestamps = btn.TabIndex; // I mean... it's a great container for int values
            // It was, until I needed to add a new type in the middle of the list
            settings.timestamps = (int)btn.Tag;
            Utils.SaveSettings();

            tableLayoutPanelCustomTimestamps.Enabled = (TimestampType)settings.timestamps == TimestampType.Custom;
            dateTimePickerTimestampEnd.Enabled = checkBoxTimestampEnd.Checked;
        }

        /// <summary>
        /// Called when End timestamp checkbox changed.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void TimestampEndChanged(object sender, EventArgs e)
        {
            dateTimePickerTimestampEnd.Enabled = checkBoxTimestampEnd.Checked;
        }

        /// <summary>
        /// Called on DropDown event for <see cref="comboBoxLargeKey"/> and <see cref="comboBoxSmallKey"/>.
        /// </summary>
        private async void FetchAssets(object sender, EventArgs e)
        {
            if (shutdownGate.IsShutdown || fetchingAssets || (lastIDChecked == settings.id && nextAssetCheck.CompareTo(DateTime.Now) > 0))
                return;

            CancellationToken cancellationToken = shutdownCancellation.Token;
            lastIDChecked = settings.id;

            comboBoxLargeKey.Items.Clear();
            comboBoxSmallKey.Items.Clear();

            if (settings.id == "")
                return;

            fetchingAssets = true;

            using (var client = new HttpClient())
            {
                client.Timeout = new TimeSpan(0, 0, 15);

                try
                {
                    ServicePointManager.Expect100Continue = true;
                    ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;

                    using (var res = await client.GetAsync(
                        $"https://discord.com/api/oauth2/applications/{settings.id}/assets", cancellationToken))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        if (shutdownGate.IsShutdown || IsDisposed)
                            return;

                        if (!res.IsSuccessStatusCode)
                        {
                            MessageBox.Show(this, Strings.errorFetchingAssets + $"\n{(int)res.StatusCode} {res.ReasonPhrase}", Strings.error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                            return;
                        }

                        var resList = await res.Content.ReadAsAsync<List<ImageAssets>>();
                        cancellationToken.ThrowIfCancellationRequested();
                        if (shutdownGate.IsShutdown || IsDisposed)
                            return;

                        resList.ForEach(asset =>
                        {
                            comboBoxLargeKey.Items.Add(asset.Name);
                            comboBoxSmallKey.Items.Add(asset.Name);
                        });

                        nextAssetCheck = DateTime.Now.Add(new TimeSpan(0, 1, 0));
                    }
                }
                catch (Exception ex)
                {
                    if (shutdownGate.IsShutdown || cancellationToken.IsCancellationRequested)
                        return;

                    MessageBox.Show(this, (Strings.errorFetchingAssets + $"\n{ex.Message}").Trim(), Strings.error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally
                {
                    fetchingAssets = false;
                }
            }
        }

        /// <summary>
        /// Called on Paint event for some controls that can be disabled.
        /// </summary>
        private void DisabedTextPaint(object sender, PaintEventArgs e)
        {
            Control ctrl = (Control)sender;
            if (ctrl.Enabled)
                return;

            var newClipRect = new Rectangle(e.ClipRectangle.Location, e.ClipRectangle.Size);
            if (sender is CheckBox)
                newClipRect.Location = new Point(7, -1);
            if (sender is RadioButton)
                newClipRect.Location = new Point(7, 0);

            TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
            TextRenderer.DrawText(e.Graphics, ctrl.Text, ctrl.Font, newClipRect, CurrentColors.TextInactive, flags);
        }

        /// <summary>
        /// Called when you press the Connect button or right-click on the tray icon and choose Reconnect.
        /// </summary>
        private void Connect(object sender, EventArgs e)
        {
#if DEBUG
            if (ModifierKeys == (Keys.Control | Keys.Alt) && sender is Button)
                Crashes.GenerateTestCrash();
#endif
            if (ModifierKeys == (Keys.Control | Keys.Shift) && sender is Button)
            {
                Analytics.TrackEvent("Opened pipe selector window");

                new PipeSelector().ShowDialog(this);
                return;
            }

            Connect();
        }

        /// <summary>
        /// Connects to Discord and makes UI changes.
        /// </summary>
        private void Connect()
        {
            Utils.SaveSettings();

            if (Init()) // If successfully initialized...
            {
                if (ConnectionManager.State == ConnectionState.Disconnected)
                    Analytics.TrackEvent("Connected"); // Only send analytics if connect function was called from disconnected state

                ConnectionManager.State = ConnectionState.Connecting;

                timestampConnected = DateTime.UtcNow;

                buttonConnect.Enabled = false; // ...disable Connect button...
                buttonDisconnect.Enabled = true; // ...enable Disconnect button...
                trayMenuDisconnect.Enabled = true; // ...enable Disconnect button in tray menu...
                toolStripStatusLabelStatus.Text = Strings.statusConnecting; // and update the connection status label
            }
        }

        /// <summary>
        /// Called when you press the Disconnect button.
        /// </summary>
        private void Disconnect(object sender, EventArgs e) => Disconnect();

        /// <summary>
        /// Disconnects from Discord and makes UI changes.
        /// </summary>
        private void Disconnect()
        {
            buttonConnect.Enabled = true;
            buttonDisconnect.Enabled = false;
            trayMenuDisconnect.Enabled = false;
            buttonUpdatePresence.Enabled = false;
            toolStripStatusLabelUsername.Text = "";
            toolStripStatusLabelStatus.Text = Strings.statusDisconnected;
            trayIcon.Text = $"{res.GetString("trayIcon.Text")}{(Program.IsSecondInstance ? " (2)" : "")}";

            textBoxID.BackColor = CurrentColors.BgTextFields;
            ConnectionManager.State = ConnectionState.Disconnected;

            StopTimerIfActive(restartTimer);
            StopTimerIfActive(localTimeTimer);

            DisposeRpcClient();

            Analytics.TrackEvent("Disconnected");
        }

        /// <summary>
        /// Disconnects from Discord and instantly connects back.
        /// </summary>
        private void Reconnect()
        {
            // Quick disconnect
            StopTimerIfActive(restartTimer);
            StopTimerIfActive(localTimeTimer);
            DisposeRpcClient();
            textBoxID.BackColor = CurrentColors.BgTextFields;

            // Quick connect
            Utils.SaveSettings();
            if (Init())
            {
                ConnectionManager.State = ConnectionState.Connecting;
                toolStripStatusLabelStatus.Text = Strings.statusConnecting;
            }
            else
                Disconnect(); // In case something goes wrong, disconnect fully.
        }

        /// <summary>
        /// Called when you press the Update Presence button.
        /// </summary>
        private void Update(object sender, EventArgs e)
        {
            Utils.SaveSettings();
            if (client.ApplicationID == (string.IsNullOrEmpty(settings.id) ? defaultID : settings.id))
            SetPresence();
            else
                Reconnect();
        }
    }
}
