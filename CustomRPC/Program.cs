using Microsoft.AppCenter;
using Microsoft.AppCenter.Analytics;
using Microsoft.AppCenter.Crashes;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace CustomRPC
{
    static class Program
    {
        /// <summary>
        /// A mutex for the app. Prevents users from opening more than one instance of the app.
        /// </summary>
        public static Mutex AppMutex { get; private set; }
        /// <summary>
        /// Name of the current-user named pipe used to communicate with the primary instance.
        /// </summary>
        private static string IpcPipeName { get; set; }
        /// <summary>
        /// <see langword="True"/> if the user started the app with the --second-instance command line argument.
        /// </summary>
        public static bool IsSecondInstance { get; private set; }
        /// <summary>
        /// Main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            string presetFile = null;
#if DEBUG
            string mutexName = "CustomRP dev";
#else
            string mutexName = "CustomRP";
#endif
            bool isSilent = false;

            if (args.Length > 0 && (args[0] == "--help" || args[0] == "-?"))
            {
                var helpText = new StringBuilder();
                helpText.AppendLine("Usage: CustomRP.exe [options] [preset file path]");
                helpText.AppendLine();
                helpText.AppendLine("List of options:");
                helpText.AppendLine("-2, --second-instance: open as second instance");
                helpText.AppendLine("-s, --silent-import: silent preset import");
                helpText.AppendLine("-?, --help: shows this help text");
                helpText.AppendLine();
                helpText.AppendLine("Option(s) and file path(s) can be included in any order. Including more than one file path will result in the last valid one being used.");
                MessageBox.Show(helpText.ToString(), Application.ProductName);
                return;
            }

            if (args.Length > 0 && args[0] == "uninstall")
            {
                if (MessageBox.Show(Strings.deleteSettings, Application.ProductName, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                {
                    string settingsPath = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.PerUserRoamingAndLocal).FilePath;
                    settingsPath = Path.GetFullPath(Path.Combine(settingsPath, @"..\.."));
                    Directory.Delete(settingsPath, true);

                    string profileDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NEXRPC");
                    if (Directory.Exists(profileDirectory))
                        Directory.Delete(profileDirectory, true);
                }

                return;
            }

            foreach (string arg in args.Distinct())
            {
                if (arg == "--second-instance" || arg == "-2")
                {
                    if (IsSecondInstance)
                        continue;

                    IsSecondInstance = true;
                    mutexName += " 2";
                }
                else if (arg == "--silent-import" || arg == "-s")
                    isSilent = true;
                else if (File.Exists(arg))
                    presetFile = Path.GetFullPath(arg);
            }

            string userSid = WindowsIdentity.GetCurrent().User.Value;
            IpcPipeName = SingleInstanceIpc.CreatePipeName(userSid, mutexName, Process.GetCurrentProcess().SessionId);

            AppMutex = new Mutex(true, mutexName, out bool createdNew);

            if (!createdNew)
            {
                if (presetFile != null || !isSilent)
                {
                    IpcRequest request = presetFile == null
                        ? IpcRequest.Activate()
                        : IpcRequest.ImportPreset(presetFile, !isSilent);
                    if (!SingleInstanceIpc.Send(IpcPipeName, request))
                        MessageBox.Show("The running NEXRP instance did not respond. Please try again.", Strings.error,
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                }

                return;
            }

            MainForm mainForm = null;
            var pendingRequests = new Queue<IpcRequest>();
            var requestLock = new object();
            var ipcServer = new SingleInstanceIpcServer(IpcPipeName, request =>
            {
                lock (requestLock)
                {
                    if (mainForm == null)
                    {
                        if (pendingRequests.Count >= 32)
                            throw new InvalidOperationException("The IPC startup queue is full.");
                        pendingRequests.Enqueue(request);
                    }
                    else
                        DispatchIpcRequest(mainForm, request);
                }
            });
            ipcServer.Start();

            var settings = Properties.Settings.Default;

            string culture = "auto";
            IList<string> repairedSettings;

            try
            {
                // In case the settings file goes corrupt, reading or validating its values can throw.
                repairedSettings = SettingsValidation.Normalize(settings);
                culture = settings.language;
            }
            catch (ConfigurationErrorsException e)
            {
                var result = MessageBox.Show(Strings.errorCorruptSettings, Strings.error, MessageBoxButtons.YesNo, MessageBoxIcon.Error);

                if (result == DialogResult.Yes)
                {
                    // Preserve the user's original settings before removing the corrupt file so recovery remains possible.
                    string filename = (e.InnerException as ConfigurationErrorsException)?.Filename
                        ?? ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.PerUserRoamingAndLocal).FilePath;

                    string backupPath;
                    try
                    {
                        backupPath = SettingsRecovery.CreateCorruptSettingsBackup(filename);
                    }
                    catch (Exception backupException)
                    {
                        MessageBox.Show("NEXRP could not preserve the corrupt settings file, so it was not removed.\r\n\r\n"
                            + backupException.Message, Strings.error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                        ipcServer.Dispose();
                        return;
                    }

                    try
                    {
                        File.Delete(filename);
                    }
                    catch (Exception deleteException)
                    {
                        MessageBox.Show("A settings recovery copy was saved to:\r\n" + backupPath
                            + "\r\n\r\nNEXRP could not remove the corrupt settings file:\r\n" + deleteException.Message,
                            Strings.error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                        ipcServer.Dispose();
                        return;
                    }

                    MessageBox.Show("A recovery copy of the previous settings was saved to:\r\n" + backupPath
                        + "\r\n\r\nNEXRP will restart with default settings.", Strings.information,
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    AppMutex.Close();
                    Application.Restart();
                }

                ipcServer.Dispose();
                return;
            }

            if (repairedSettings.Count > 0)
            {
                string settingsPath = ConfigurationManager.OpenExeConfiguration(
                    ConfigurationUserLevel.PerUserRoamingAndLocal).FilePath;
                string backupPath = null;
                try
                {
                    if (File.Exists(settingsPath))
                        backupPath = SettingsRecovery.CreateCorruptSettingsBackup(settingsPath);
                    settings.Save();
                }
                catch (Exception repairException)
                {
                    string backupMessage = string.IsNullOrEmpty(backupPath)
                        ? string.Empty : "\r\n\r\nRecovery copy: " + backupPath;
                    MessageBox.Show("NEXRP found invalid saved settings but could not safely save their replacements. "
                        + "The application will exit without starting.\r\n\r\n" + repairException.Message + backupMessage,
                        Strings.error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    ipcServer.Dispose();
                    return;
                }

                string recoveryMessage = "Invalid settings were replaced with safe defaults: "
                    + string.Join(", ", repairedSettings) + ".";
                recoveryMessage += string.IsNullOrEmpty(backupPath)
                    ? "\r\n\r\nNo prior settings file required a recovery copy."
                    : "\r\n\r\nA recovery copy was saved to:\r\n" + backupPath;
                MessageBox.Show(recoveryMessage, Strings.information,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }

            if (culture != "auto")
                CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo(culture);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);

            try
            {
                // Migrate the current legacy presence once, then load the chosen startup profile
                // before MainForm's controls bind to the compatibility settings object.
                ProfileStoreRuntime.Initialize(settings);

                if (!settings.analyticsAskedConsent) // First time launching the app since the analytics integration
                {
                    var result = MessageBox.Show(Strings.askAnalyticsConsent, Strings.information, MessageBoxButtons.YesNo, MessageBoxIcon.Information);

                    var allowAnalytics = result == DialogResult.Yes;

                    Analytics.SetEnabledAsync(allowAnalytics);
                    settings.analytics = allowAnalytics;
                    settings.analyticsAskedConsent = true;
                    Utils.SaveSettings();
                }

                // Analytics and crashes
                Crashes.ShouldProcessErrorReport = (ErrorReport report) =>
                {
                    if (report.StackTrace.StartsWith("Microsoft.AppCenter.Crashes.TestCrashException") ||
                    report.StackTrace.StartsWith("System.OutOfMemoryException"))
                        return false;

                    return true;
                };

                Crashes.GetErrorAttachments = (ErrorReport report) =>
                {
                    StringBuilder settingsTxt = new StringBuilder();

                    foreach (SettingsPropertyValue setting in settings.PropertyValues)
                    {
                        if (setting.Name == "id")
                            continue;

                        settingsTxt.AppendLine(setting.Name + " = " + setting.SerializedValue);
                    }

                    StringBuilder rpcLog = new StringBuilder();
                    try
                    {
                        string[] temp = File.ReadAllLines(Application.StartupPath + "\\logs\\" + report.AppErrorTime.ToString("yyyy-MM-dd") + ".log");
                        
                        foreach (string line in temp)
                        {
                            if (line.Contains("applicationID"))
                                continue;

                            rpcLog.AppendLine(line);
                        }
                    }
                    catch
                    {
                        rpcLog.AppendLine("No log was found!");
                    }

                    return new ErrorAttachmentLog[]
                    {
                        ErrorAttachmentLog.AttachmentWithText(settingsTxt.ToString(), "settings.txt"),
                        ErrorAttachmentLog.AttachmentWithText(rpcLog.ToString(), "rpc.log")
                    };
                };

                AppCenter.SetCountryCode(RegionInfo.CurrentRegion.TwoLetterISORegionName);
                if (AppCenterSecret.Value != "{app secret}")
                {
                    AppCenter.Start(AppCenterSecret.Value, typeof(Analytics), typeof(Crashes));
                    Analytics.SetEnabledAsync(settings.analytics);
                    Crashes.SetEnabledAsync(settings.crashReports);
                }
                // If you want to enable AppCenter, create a .appSecret file in the CustomRPC\CustomRPC folder

                var initializedForm = new MainForm(presetFile);
                IntPtr _ = initializedForm.Handle; // Initialize the form before running the message loop.
                lock (requestLock)
                {
                    mainForm = initializedForm;
                    while (pendingRequests.Count > 0)
                        DispatchIpcRequest(mainForm, pendingRequests.Dequeue());
                }
                Application.Run(mainForm);
            }
            catch (Exception ex)
            {
                var errMsg = new StringBuilder();
                errMsg.AppendLine(DateTime.Now.ToLocalTime().ToString());
                errMsg.AppendLine(ex.ToString());
                errMsg.AppendLine();

                // Retry briefly if the log file is temporarily unavailable, but never spin forever.
                for (int attempt = 0; attempt < 5; attempt++)
                {
                    try
                    {
                        File.AppendAllText(Application.StartupPath + "\\crash.log", errMsg.ToString());
                        break;
                    }
                    catch
                    {
                        if (attempt < 4)
                            Thread.Sleep(100);
                    }
                }

                Exception ex_inner = ex;

                while (ex_inner.InnerException != null)
                    ex_inner = ex_inner.InnerException;

                if (ex_inner is FileNotFoundException && ex_inner.Message.Contains("Version=") || ex_inner is FileLoadException || ex_inner is BadImageFormatException)
                {
                    var result = MessageBox.Show($"{ex_inner.Message}\r\n\r\n{string.Format(Strings.errorLoadingAssembly, Application.StartupPath)}", Strings.error, MessageBoxButtons.RetryCancel, MessageBoxIcon.Error);

                    if (result == DialogResult.Retry)
                    {
                        AppMutex.Close();
                        Application.Restart();
                    }
                }
                else
                {
                    MessageBox.Show(ex.ToString(), "CustomRP - " + Strings.error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    throw;
                }
            }
            finally
            {
                ipcServer.Dispose();
                Utils.SaveSettings();
            }

            GC.KeepAlive(AppMutex);
        }

        private static void DispatchIpcRequest(MainForm form, IpcRequest request)
        {
            try
            {
                if (form != null && !form.IsDisposed && form.IsHandleCreated)
                    form.BeginInvoke(new Action(() => form.HandleIpcRequest(request)));
            }
            catch (InvalidOperationException)
            {
                // The message loop may be shutting down while a second process connects.
            }
        }
    }
}
