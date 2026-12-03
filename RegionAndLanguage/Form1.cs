using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace RegionAndLanguage {

    public partial class Form1 : Form {

        // Last known (or last applied) values, used to decide whether Apply should be enabled.
        private int? currentGeoId;
        private string currentLanguage;
        private bool initializing = true;
        private bool isAdministrator;

        public Form1() {
            InitializeComponent();
            MaximizeBox = false;
            Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            InitRegionList();
            InitLanguageList();
            applyButton.Enabled = false;
            initializing = false;
        }

        // ---------- Initialisation ----------

        private void InitRegionList() {
            locationComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
            locationComboBox.Items.AddRange(RegionData.All.Cast<object>().ToArray());

            currentGeoId = SystemSettings.GetHomeGeoId();
            // Nothing is selected if the registry value is missing or not in the list.
            locationComboBox.SelectedItem = currentGeoId.HasValue ? RegionData.FindById(currentGeoId.Value) : null;
        }

        private void InitLanguageList() {
            isAdministrator = SystemSettings.IsAdministrator();
            // Same source as before: the pending (or current) language from the registry.
            currentLanguage = SystemSettings.GetPendingUILanguage();
            if (isAdministrator) {
                comboBoxLanguages.Items.AddRange(SystemSettings.GetInstalledLanguages().ToArray());
                comboBoxLanguages.SelectedIndex = comboBoxLanguages.Items.IndexOf(currentLanguage);
            } else {
                comboBoxLanguages.Items.Add(CultureInfo.CurrentUICulture.ToString());
                comboBoxLanguages.SelectedIndex = 0;
                comboBoxLanguages.Enabled = false;
                labelNonAdminAcc.Enabled = true;
                labelNonAdminAcc.Visible = true;
                lpksetupButton.Enabled = false;
            }
        }

        // ---------- Change tracking ----------

        private GeoRegion SelectedRegion {
            get { return locationComboBox.SelectedItem as GeoRegion; }
        }

        private bool IsLocationChanged() {
            GeoRegion region = SelectedRegion;
            return region != null && region.GeoId != currentGeoId;
        }

        private bool IsLanguageChanged() {
            string selected = comboBoxLanguages.SelectedItem as string;
            return selected != null && selected != currentLanguage;
        }

        private void UpdateApplyButton() {
            if (initializing) {
                return;
            }
            // As before, the language only enables Apply for administrators.
            applyButton.Enabled = IsLocationChanged() || (isAdministrator && IsLanguageChanged());
        }

        private void locationComboBox_SelectedIndexChanged(object sender, EventArgs e) {
            UpdateApplyButton();
        }

        private void comboBoxLanguages_SelectedIndexChanged(object sender, EventArgs e) {
            UpdateApplyButton();
        }

        // ---------- Apply / OK / Cancel ----------

        private void applyButton_Click(object sender, EventArgs e) {
            if (TryApplyChanges()) {
                applyButton.Enabled = false;
            }
        }

        private void OkButton_Click(object sender, EventArgs e) {
            if (TryApplyChanges()) {
                Close();
            }
        }

        private void cancelButton_Click(object sender, EventArgs e) {
            Close();
        }

        private bool TryApplyChanges() {
            try {
                Cursor = Cursors.WaitCursor;
                // Location first: changing the language may show the log off prompt.
                if (IsLocationChanged()) {
                    int geoId = SelectedRegion.GeoId;
                    SystemSettings.SetHomeLocation(geoId);
                    currentGeoId = geoId;
                }
                if (IsLanguageChanged()) {
                    ChangeDisplayLanguage((string)comboBoxLanguages.SelectedItem);
                }
                return true;
            } catch (Exception ex) {
                MessageBox.Show($"An error occurred: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            } finally {
                Cursor = Cursors.Default;
            }
        }

        private void ChangeDisplayLanguage(string language) {
            SystemSettings.SetDisplayLanguage(language);
            currentLanguage = language;
            // If the new language isn't active yet, the user has to log off for it to take effect.
            if (SystemSettings.GetCurrentUILanguage() != language) {
                using (var frm = new FormLogOff()) {
                    frm.ShowDialog(this);
                }
            }
        }

        // ---------- Other buttons ----------

        private void changeKeyboardsButton_Click(object sender, EventArgs e) {
            SystemSettings.OpenKeyboardSettings();
        }

        private void lpksetupButton_Click(object sender, EventArgs e) {
            Process.Start("lpksetup.exe");
        }

        private void buttonDownloadLangPacks_Click(object sender, EventArgs e) {
            Process.Start("https://apps.microsoft.com/search?query=local+experience+packs&hl=en-us&gl=US&price=Free&department=Personalization");
        }

        private void buttonPrefLangs_Click(object sender, EventArgs e) {
            using (var frm = new FormPrefLangs()) {
                frm.ShowDialog(this);
            }
        }
    }
}
