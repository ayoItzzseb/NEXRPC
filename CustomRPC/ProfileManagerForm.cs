using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace CustomRPC
{
    /// <summary>WinForms manager for named presence profiles and full profile-store backups.</summary>
    internal sealed class ProfileManagerForm : Form
    {
        private readonly ListBox profileList = new ListBox();
        private readonly TextBox profileName = new TextBox();
        private readonly Label status = new Label();
        private readonly Button createButton = new Button();
        private readonly Button duplicateButton = new Button();
        private readonly Button renameButton = new Button();
        private readonly Button deleteButton = new Button();
        private readonly Button defaultButton = new Button();
        private readonly Button activateButton = new Button();
        private readonly Button backupButton = new Button();
        private readonly Button restoreButton = new Button();
        private readonly Button closeButton = new Button();

        internal bool PresenceChanged { get; private set; }

        internal ProfileManagerForm()
        {
            Text = "NEXRPC Profiles";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = false;
            MaximizeBox = false;
            MinimumSize = new Size(620, 420);
            ClientSize = new Size(720, 480);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = CurrentColors.BgColor;
            ForeColor = CurrentColors.TextColor;

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(16),
                BackColor = CurrentColors.BgColor
            };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var description = new Label
            {
                Text = "Profiles save Rich Presence fields only. Theme, language, startup and privacy preferences remain shared.",
                AutoSize = true,
                MaximumSize = new Size(670, 0),
                Margin = new Padding(0, 0, 0, 10),
                ForeColor = CurrentColors.TextColor
            };
            layout.Controls.Add(description, 0, 0);

            profileList.Dock = DockStyle.Fill;
            profileList.IntegralHeight = false;
            profileList.Margin = new Padding(0, 0, 0, 10);
            profileList.SelectedIndexChanged += ProfileSelectionChanged;
            layout.Controls.Add(profileList, 0, 1);

            var nameLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 2,
                Margin = new Padding(0, 0, 0, 10),
                BackColor = CurrentColors.BgColor
            };
            nameLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            nameLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var nameLabel = new Label
            {
                Text = "Profile name",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 4, 12, 4),
                ForeColor = CurrentColors.TextColor
            };
            profileName.Dock = DockStyle.Fill;
            profileName.Margin = new Padding(0, 2, 0, 6);
            profileName.BackColor = CurrentColors.BgTextFields;
            profileName.ForeColor = CurrentColors.TextColor;
            status.AutoSize = true;
            status.Text = "Choose a profile, enter a name, then choose an action.";
            status.ForeColor = CurrentColors.TextColor;
            nameLayout.Controls.Add(nameLabel, 0, 0);
            nameLayout.Controls.Add(profileName, 1, 0);
            nameLayout.Controls.Add(status, 0, 1);
            nameLayout.SetColumnSpan(status, 2);
            layout.Controls.Add(nameLayout, 0, 2);

            var actionGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                ColumnCount = 3,
                RowCount = 3,
                BackColor = CurrentColors.BgColor
            };
            for (int column = 0; column < 3; column++)
                actionGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            for (int row = 0; row < 3; row++)
                actionGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            ConfigureButton(createButton, "New blank", CreateProfile);
            ConfigureButton(duplicateButton, "Duplicate", DuplicateProfile);
            ConfigureButton(renameButton, "Rename", RenameProfile);
            ConfigureButton(deleteButton, "Delete", DeleteProfile);
            ConfigureButton(defaultButton, "Set startup", SetDefaultProfile);
            ConfigureButton(activateButton, "Activate", ActivateProfile);
            ConfigureButton(backupButton, "Backup…", BackupProfiles);
            ConfigureButton(restoreButton, "Restore…", RestoreProfiles);
            ConfigureButton(closeButton, "Close", (sender, args) => Close());

            actionGrid.Controls.Add(createButton, 0, 0);
            actionGrid.Controls.Add(duplicateButton, 1, 0);
            actionGrid.Controls.Add(renameButton, 2, 0);
            actionGrid.Controls.Add(deleteButton, 0, 1);
            actionGrid.Controls.Add(defaultButton, 1, 1);
            actionGrid.Controls.Add(activateButton, 2, 1);
            actionGrid.Controls.Add(backupButton, 0, 2);
            actionGrid.Controls.Add(restoreButton, 1, 2);
            actionGrid.Controls.Add(closeButton, 2, 2);
            layout.Controls.Add(actionGrid, 0, 3);
            Controls.Add(layout);

            ApplyTheme(this);
            RefreshProfiles(ProfileStoreRuntime.Store.ActiveProfileId);
            AcceptButton = activateButton;
            CancelButton = closeButton;
        }

        private static void ConfigureButton(Button button, string text, EventHandler handler)
        {
            button.Text = text;
            button.AutoSize = true;
            button.MinimumSize = new Size(150, 34);
            button.Dock = DockStyle.Fill;
            button.Margin = new Padding(3);
            button.Click += handler;
        }

        private void ApplyTheme(Control root)
        {
            foreach (Control control in root.Controls)
            {
                if (control is TextBox || control is ListBox)
                {
                    control.BackColor = CurrentColors.BgTextFields;
                    control.ForeColor = CurrentColors.TextColor;
                }
                else if (control is Label)
                {
                    control.ForeColor = CurrentColors.TextColor;
                }
                else
                {
                    control.BackColor = CurrentColors.BgColor;
                    if (!(control is Button))
                        control.ForeColor = CurrentColors.TextColor;
                }
                ApplyTheme(control);
            }

            foreach (Button button in ControlsOfType<Button>(root))
            {
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderColor = CurrentColors.BgActive;
                button.BackColor = CurrentColors.BgInactive;
                button.ForeColor = CurrentColors.TextColor;
            }
            activateButton.BackColor = CurrentColors.AccentPurple;
            activateButton.ForeColor = Color.White;
            createButton.BackColor = CurrentColors.AccentOrange;
            createButton.ForeColor = Color.FromArgb(28, 22, 18);
        }

        private static System.Collections.Generic.IEnumerable<T> ControlsOfType<T>(Control root) where T : Control
        {
            foreach (Control control in root.Controls)
            {
                if (control is T matching)
                    yield return matching;
                foreach (T child in ControlsOfType<T>(control))
                    yield return child;
            }
        }

        private void RefreshProfiles(string selectedId)
        {
            var profiles = ProfileStoreRuntime.Store.GetProfiles();
            profileList.BeginUpdate();
            profileList.Items.Clear();
            foreach (ProfileRecord profile in profiles)
            {
                bool isActive = profile.Id == ProfileStoreRuntime.Store.ActiveProfileId;
                bool isDefault = profile.Id == ProfileStoreRuntime.Store.DefaultProfileId;
                profileList.Items.Add(new ProfileListItem(profile, isActive, isDefault));
                if (profile.Id == selectedId)
                    profileList.SelectedIndex = profileList.Items.Count - 1;
            }
            profileList.EndUpdate();
            if (profileList.SelectedIndex < 0 && profileList.Items.Count > 0)
                profileList.SelectedIndex = 0;
            UpdateStatus();
        }

        private ProfileRecord SelectedProfile
        {
            get { return (profileList.SelectedItem as ProfileListItem)?.Profile; }
        }

        private void ProfileSelectionChanged(object sender, EventArgs e)
        {
            if (SelectedProfile != null)
                profileName.Text = SelectedProfile.Name;
            UpdateStatus();
        }

        private void UpdateStatus()
        {
            ProfileRecord selected = SelectedProfile;
            if (selected == null)
            {
                status.Text = "No profile selected.";
                return;
            }

            string active = selected.Id == ProfileStoreRuntime.Store.ActiveProfileId ? "Active session" : "Not active";
            string startup = selected.Id == ProfileStoreRuntime.Store.DefaultProfileId ? "Startup default" : "Not startup default";
            status.Text = active + " · " + startup;
            activateButton.Enabled = selected.Id != ProfileStoreRuntime.Store.ActiveProfileId;
            defaultButton.Enabled = selected.Id != ProfileStoreRuntime.Store.DefaultProfileId;
            deleteButton.Enabled = ProfileStoreRuntime.Store.GetProfiles().Count > 1;
        }

        private string ReadName()
        {
            return profileName.Text;
        }

        private void CreateProfile(object sender, EventArgs e)
        {
            RunAction(() =>
            {
                Preset blank = new Preset
                {
                    Type = 0,
                    Display = 0,
                    Timestamps = (int)TimestampType.SinceLastConnection
                };
                string id = ProfileStoreRuntime.Store.CreateProfile(ReadName(), blank);
                RefreshProfiles(id);
            });
        }

        private void DuplicateProfile(object sender, EventArgs e)
        {
            RunAction(() =>
            {
                ProfileRecord selected = RequireSelection();
                string id = ProfileStoreRuntime.Store.DuplicateProfile(selected.Id, ReadName());
                RefreshProfiles(id);
            });
        }

        private void RenameProfile(object sender, EventArgs e)
        {
            RunAction(() =>
            {
                ProfileRecord selected = RequireSelection();
                ProfileStoreRuntime.Store.RenameProfile(selected.Id, ReadName());
                RefreshProfiles(selected.Id);
            });
        }

        private void DeleteProfile(object sender, EventArgs e)
        {
            RunAction(() =>
            {
                ProfileRecord selected = RequireSelection();
                if (MessageBox.Show(this, "Delete profile ‘" + selected.Name + "’? This cannot be undone.", Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    return;

                bool deletedActive = selected.Id == ProfileStoreRuntime.Store.ActiveProfileId;
                ProfileStoreRuntime.Store.DeleteProfile(selected.Id);
                if (deletedActive)
                {
                    PresenceChanged = true;
                    DialogResult = DialogResult.OK;
                    Close();
                }
                else
                    RefreshProfiles(ProfileStoreRuntime.Store.ActiveProfileId);
            });
        }

        private void SetDefaultProfile(object sender, EventArgs e)
        {
            RunAction(() =>
            {
                ProfileStoreRuntime.Store.SetDefaultProfile(RequireSelection().Id);
                RefreshProfiles(SelectedProfile.Id);
            });
        }

        private void ActivateProfile(object sender, EventArgs e)
        {
            RunAction(() =>
            {
                ProfileRecord selected = RequireSelection();
                if (selected.Id == ProfileStoreRuntime.Store.ActiveProfileId)
                    return;
                ProfileStoreRuntime.ActivateProfile(CustomRPC.Properties.Settings.Default, selected.Id);
                PresenceChanged = true;
                DialogResult = DialogResult.OK;
                Close();
            });
        }

        private void BackupProfiles(object sender, EventArgs e)
        {
            using (var dialog = new SaveFileDialog
            {
                AddExtension = true,
                DefaultExt = "nexprofiles",
                Filter = "NEXRPC profile backup (*.nexprofiles)|*.nexprofiles",
                FileName = "NEXRPC-profiles.nexprofiles",
                OverwritePrompt = true
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                RunAction(() => ProfileStoreRuntime.Store.Backup(dialog.FileName));
            }
        }

        private void RestoreProfiles(object sender, EventArgs e)
        {
            if (MessageBox.Show(this, "Restore replaces all profiles and their active/startup selection. Continue?",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            using (var dialog = new OpenFileDialog
            {
                CheckFileExists = true,
                Filter = "NEXRPC profile backup (*.nexprofiles)|*.nexprofiles|XML files (*.xml)|*.xml"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                RunAction(() =>
                {
                    ProfileStoreRuntime.Store.Restore(dialog.FileName);
                    PresenceChanged = true;
                    DialogResult = DialogResult.OK;
                    Close();
                });
            }
        }

        private ProfileRecord RequireSelection()
        {
            ProfileRecord selected = SelectedProfile;
            if (selected == null)
                throw new InvalidOperationException("Select a profile first.");
            return selected;
        }

        private void RunAction(Action action)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                MessageBox.Show(this, exception.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private sealed class ProfileListItem
        {
            internal ProfileRecord Profile { get; private set; }
            private readonly bool active;
            private readonly bool isDefault;

            internal ProfileListItem(ProfileRecord profile, bool active, bool isDefault)
            {
                Profile = profile;
                this.active = active;
                this.isDefault = isDefault;
            }

            public override string ToString()
            {
                string marker = active ? "  [ACTIVE]" : string.Empty;
                if (isDefault)
                    marker += "  [STARTUP]";
                return Profile.Name + marker;
            }
        }
    }
}
