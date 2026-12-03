using System;
using System.Linq;
using System.Windows.Forms;

namespace RegionAndLanguage {
    public partial class FormPrefLangs : Form {

        public FormPrefLangs() {
            InitializeComponent();
        }

        private void FormPrefLangs_Load(object sender, EventArgs e) {
            listBoxLanguages.Items.AddRange(SystemSettings.GetPreferredLanguages());
            UpdateMoveButtons();
        }

        private void buttonMoveUp_Click(object sender, EventArgs e) {
            MoveSelectedLanguage(-1);
        }

        private void buttonMoveDown_Click(object sender, EventArgs e) {
            MoveSelectedLanguage(1);
        }

        private void MoveSelectedLanguage(int direction) {
            int oldIndex = listBoxLanguages.SelectedIndex;
            int newIndex = oldIndex + direction;
            if (oldIndex < 0 || newIndex < 0 || newIndex >= listBoxLanguages.Items.Count) {
                return;
            }
            object item = listBoxLanguages.Items[oldIndex];
            listBoxLanguages.Items.RemoveAt(oldIndex);
            listBoxLanguages.Items.Insert(newIndex, item);
            listBoxLanguages.SelectedIndex = newIndex;
        }

        private void buttonSave_Click(object sender, EventArgs e) {
            try {
                SystemSettings.SetPreferredLanguages(listBoxLanguages.Items.Cast<string>().ToList());
                Close();
            } catch (Exception ex) {
                MessageBox.Show($"An error occurred: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void listBoxLanguages_SelectedIndexChanged(object sender, EventArgs e) {
            UpdateMoveButtons();
        }

        private void UpdateMoveButtons() {
            int index = listBoxLanguages.SelectedIndex;
            buttonMoveUp.Enabled = index > 0;
            buttonMoveDown.Enabled = index >= 0 && index < listBoxLanguages.Items.Count - 1;
        }

        private void buttonCancel_Click(object sender, EventArgs e) {
            Close();
        }
    }
}
