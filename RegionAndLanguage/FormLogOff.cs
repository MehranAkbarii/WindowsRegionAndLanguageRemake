using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RegionAndLanguage {

    public partial class FormLogOff : Form {

        private const int EWX_LOGOFF = 0;
        private const int EWX_FORCE = 4;

        [DllImport("user32.dll")]
        private static extern int ExitWindowsEx(int uFlags, int dwReason);

        public FormLogOff() {
            InitializeComponent();
        }

        private void buttonLogoff_Click(object sender, EventArgs e) {
            ExitWindowsEx(EWX_LOGOFF | EWX_FORCE, 0);
        }

        private void buttonCancel_Click(object sender, EventArgs e) {
            Close();
        }
    }
}
