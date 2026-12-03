using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.RegularExpressions;

namespace RegionAndLanguage {

    /// <summary>
    /// Everything that touches the registry, PowerShell or DISM lives here, so the forms only deal with UI.
    /// </summary>
    internal static class SystemSettings {

        private const string GeoKeyPath = @"Control Panel\International\Geo";
        private const string DesktopKeyPath = @"Control Panel\Desktop";
        private const string UserProfileKeyPath = @"Control Panel\International\User Profile";
        private const string LocalizedInstalledLanguagePattern =
            @"^(?![ \t])[^\r\n]*?(?<![A-Za-z0-9\-])([A-Za-z]{2,3}(?:-[A-Za-z0-9]{2,8})+)[ \t]*\r?\n[ \t]+\S";

        // Last-resort source of installed UI languages (see GetInstalledLanguages).
        private const uint MUI_LANGUAGE_NAME = 0x8;   // pass names like "en-US" instead of hex ids

        [UnmanagedFunctionPointer(CallingConvention.Winapi, CharSet = CharSet.Unicode)]
        private delegate bool EnumUILanguagesProc([MarshalAs(UnmanagedType.LPWStr)] string language, IntPtr lParam);

        [DllImport("kernel32.dll", EntryPoint = "EnumUILanguagesW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool EnumUILanguages(EnumUILanguagesProc callback, uint flags, IntPtr lParam);

        public static bool IsAdministrator() {
            using (WindowsIdentity identity = WindowsIdentity.GetCurrent()) {
                return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
        }

        // ---------- Home location ----------

        /// <summary>Current home location GeoID, or null if it can't be read.</summary>
        public static int? GetHomeGeoId() {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(GeoKeyPath)) {
                int id;
                if (key != null && int.TryParse(key.GetValue("Nation") as string, NumberStyles.None, CultureInfo.InvariantCulture, out id)) {
                    return id;
                }
                return null;
            }
        }

        public static void SetHomeLocation(int geoId) {
            RunPowerShell("Set-WinHomeLocation -GeoId " + geoId.ToString(CultureInfo.InvariantCulture), wait: true);
        }

        // ---------- Display language ----------

        /// <summary>The display language that is active now (the first entry of PreferredUILanguages).</summary>
        public static string GetCurrentUILanguage() {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(DesktopKeyPath)) {
                return FirstValue(key, "PreferredUILanguages") ?? CultureInfo.CurrentUICulture.ToString();
            }
        }

        /// <summary>The display language that will be active after the next log off (pending change if there is one).</summary>
        public static string GetPendingUILanguage() {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(DesktopKeyPath)) {
                return FirstValue(key, "PreferredUILanguagesPending")
                    ?? FirstValue(key, "PreferredUILanguages")
                    ?? CultureInfo.CurrentUICulture.ToString();
            }
        }

        /// <summary>
        /// Installed display languages. Reads DISM first; if that gives nothing (or can't run),
        /// asks Windows directly with EnumUILanguages. Requires administrator rights for the DISM part.
        /// </summary>
        public static List<string> GetInstalledLanguages() {
            List<string> languages = GetLanguagesFromDism();
            if (languages.Count == 0) {
                languages = GetLanguagesFromWindowsApi();
            }
            return languages;
        }

        private static List<string> GetLanguagesFromDism() {
            try {
                // /English is an official DISM option that prints the labels in English on any Windows language.
                List<string> languages = ParseInstalledLanguages(RunAndCapture("dism", "/online", "/get-intl", "/English"));
                if (languages.Count == 0) {
                    // Safety net in case this DISM build ignores /English: run it normally and parse by structure.
                    languages = ParseInstalledLanguages(RunAndCapture("dism", "/online", "/get-intl"));
                }
                return languages;
            } catch (Exception) {
                return new List<string>();
            }
        }

        private static List<string> GetLanguagesFromWindowsApi() {
            var languages = new List<string>();
            try {
                // Default filter = installed and licensed UI languages.
                EnumUILanguagesProc callback = delegate (string language, IntPtr lParam) {
                    languages.Add(language);
                    return true;
                };
                EnumUILanguages(callback, MUI_LANGUAGE_NAME, IntPtr.Zero);
                GC.KeepAlive(callback);
            } catch (Exception) {
                // Nothing more we can try; the list stays as it is.
            }
            return languages.Distinct().ToList();
        }

        private static List<string> ParseInstalledLanguages(string output) {
            var languages = new List<string>();
            foreach (Match match in Regex.Matches(output, @"Installed language\(s\): (\S+)")) {
                languages.Add(match.Groups[1].Value);
            }
            if (languages.Count > 0) {
                return languages;
            }

            // Output with translated labels. This doesn't depend on any label text, separator or code page:
            // an installed-language entry is a non-indented line that ENDS with a language tag and is directly
            // followed by an indented "Type" line (other lines holding a tag, e.g. the default system UI
            // language, are not followed by one).
            foreach (Match match in Regex.Matches(output, LocalizedInstalledLanguagePattern, RegexOptions.Multiline)) {
                languages.Add(match.Groups[1].Value);
            }
            return languages;
        }

        public static void SetDisplayLanguage(string language) {
            // The value ends up inside a PowerShell command line, so only accept a plain language tag.
            if (string.IsNullOrEmpty(language) || !Regex.IsMatch(language, @"^[A-Za-z0-9\-]+$")) {
                throw new ArgumentException("Invalid language tag: " + language, nameof(language));
            }
            RunPowerShell("Set-WinUILanguageOverride -Language " + language, wait: true);
        }

        // ---------- Preferred languages list ----------

        public static string[] GetPreferredLanguages() {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UserProfileKeyPath)) {
                string[] value = key?.GetValue("Languages") as string[];
                if (value != null) {
                    return value;
                }
            }
            return new[] { CultureInfo.CurrentUICulture.ToString() };
        }

        public static void SetPreferredLanguages(IList<string> languages) {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UserProfileKeyPath, true)) {
                // Only touch the value if Windows already has it, same as before.
                string[] current = key?.GetValue("Languages") as string[];
                if (current == null) {
                    return;
                }
                string[] newValue = languages.ToArray();
                if (!current.SequenceEqual(newValue)) {
                    key.SetValue("Languages", newValue, RegistryValueKind.MultiString);
                }
            }
        }

        // ---------- Other tools ----------

        public static void OpenKeyboardSettings() {
            RunPowerShell("control.exe 7nput.dll", wait: false);
        }

        // ---------- Helpers ----------

        private static string FirstValue(RegistryKey key, string valueName) {
            string[] values = key?.GetValue(valueName) as string[];
            return (values != null && values.Length > 0) ? values[0] : null;
        }

        private static void RunPowerShell(string command, bool wait) {
            var psi = new ProcessStartInfo("powershell.exe") {
                Arguments = "-NoProfile -WindowStyle Hidden -Command \"" + command + "\"",
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using (Process process = Process.Start(psi)) {
                if (wait) {
                    process.WaitForExit();
                }
            }
        }

        private static string RunAndCapture(string fileName, params string[] arguments) {
            var psi = new ProcessStartInfo {
                FileName = fileName,
                Arguments = string.Join(" ", arguments),
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using (Process process = Process.Start(psi)) {
                string result = process.StandardOutput.ReadToEnd();
                process.WaitForExit();
                return result;
            }
        }
    }
}
