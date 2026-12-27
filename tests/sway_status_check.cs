// Test-only partial class. Exercise the production label without showing the GUI.
using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;

namespace DiveToPalworld
{
    public partial class MainForm
    {
        static void RequireStatus(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
        }

        void ExpectStatus(string key, params object[] values)
        {
            UpdateButtonStates();
            string expected = TF(key, values);
            RequireStatus(swayStatusLabel.Text == expected, key + " got " + swayStatusLabel.Text);
            RequireStatus(TextRenderer.MeasureText(expected, swayStatusLabel.Font).Width
                <= swayStatusLabel.Width, "Clipped " + key + " " + Strings.Current);
        }

        string NewTestJob(string input)
        {
            string dir = Path.Combine(workRoot, AvatarWorkName(input));
            Directory.CreateDirectory(Path.Combine(dir, "converted"));
            string json = "{\"vrm_path\":\"" + J(input)
                + "\",\"sway_intensity\":\"normal\",\"license_confirmed\":true}";
            File.WriteAllText(Path.Combine(dir, "job.json"), json);
            return dir;
        }

        internal void TestSwayStatus()
        {
            appRoot = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "case-" + Guid.NewGuid().ToString("N"));
            workRoot = Path.Combine(appRoot, "work");
            Directory.CreateDirectory(workRoot);
            string a = Path.Combine(workRoot, "Springあり.vrm");
            string b = Path.Combine(workRoot, "Springなし.vrm");
            string fbx = Path.Combine(workRoot, "Avatar.fbx");
            File.WriteAllText(a, "a");
            File.WriteAllText(b, "b");
            File.WriteAllText(fbx, "fbx");
            RequireStatus(swayCheck.Checked && twoSidedCheck.Checked && !licenseConfirmed,
                "Initial VRM defaults must not confirm the license");
            string first = NewTestJob(a);
            RequireStatus(Path.GetFileName(first) == "Spring", "Legacy name changed");
            string other = NewTestJob(b);
            RequireStatus(first != other, "Colliding names");
            RequireStatus(AvatarWorkName(a) == "Spring" && AvatarWorkName(b) == Path.GetFileName(other),
                "Reopening must find both jobs");
            string jp = NewTestJob(Path.Combine(workRoot, "あ.vrm"));
            RequireStatus(jp != NewTestJob(Path.Combine(workRoot, "い.vrm")), "Japanese stem collision");
            RequireStatus(AvatarWorkName(Path.Combine(workRoot, "different", "Springあり.vrm")) != "Spring",
                "Another directory inherited a job");

            vrmBox.Text = a;
            RequireStatus(swayCheck.Checked && twoSidedCheck.Checked, "New VRM defaults");
            string sig = BuildPreviewSig();
            File.WriteAllText(SigFile(), sig.Replace("|spring-v3|", "|spring-v2|"));
            RequireStatus(!IsPreviewFresh(), "Old partial spring count was reused");
            RequireStatus(SavePreviewSig(sig), "Cannot cache preview");
            RequireStatus(!BuiltHeadSway("{\"sway_intensity\":\"normal\",\"_built_head_sway\":false}"),
                "Physics requested but no head motion built");
            RequireStatus(BuiltHeadSway("{\"sway_intensity\":\"normal\",\"_built_head_sway\":true}"),
                "Built head motion missed");
            RequireStatus(BuiltHeadSway("{\"sway_intensity\":\"normal\"}") && !BuiltHeadSway("{}"),
                "Legacy build compatibility");
            string status = Path.Combine(first, "converted", "sway_support.txt");
            ExpectStatus("SwayUnknown");
            foreach (Lang lang in Enum.GetValues(typeof(Lang)))
            {
                ApplyLanguage(lang);
                foreach (string bad in new string[] { "0", "10", "-1", "unknown", "" })
                {
                    File.WriteAllText(status, bad);
                    ExpectStatus("SwayUnknown");
                }
                File.WriteAllText(status, "empty");
                ExpectStatus("SwayEmpty");
                File.WriteAllText(status, "incompatible");
                ExpectStatus("SwayIncompatible");
                File.WriteAllText(status, "2");
                swayCheck.Checked = false;
                ExpectStatus("SwaySupportedOffFormat", 2);
                swayCheck.Checked = true;
                ExpectStatus("SwaySupportedOnFormat", 2);
                swayCheck.Checked = false;
            }
            RestoreSettings(Path.Combine(first, "job.json"), true);
            RequireStatus(swayCheck.Checked && licenseConfirmed, "Same avatar must restore settings");
            string disabled = "{\"vrm_path\":\"" + J(a)
                + "\",\"sway_intensity\":\"none\",\"force_two_sided\":false,\"license_confirmed\":true}";
            ApplyRestoredSettings(disabled, first, false, true, null, null);
            RequireStatus(!swayCheck.Checked && !twoSidedCheck.Checked && licenseConfirmed,
                "Do not override saved opt-outs");
            ExpectStatus("SwaySupportedOffFormat", 2);
            vrmBox.Text = b;
            RequireStatus(swayCheck.Checked && twoSidedCheck.Checked && !licenseConfirmed,
                "New input must reset options and license");
            ApplyRestoredSettings(disabled, first, false, true, null, null);
            RequireStatus(swayCheck.Checked && twoSidedCheck.Checked && !licenseConfirmed,
                "Another avatar's options and license leaked");
            RequireStatus(!SavePreviewSig(sig), "Late preview accepted");
            ExpectStatus("SwayUnknown");
            vrmBox.Text = a;
            swayCheck.Checked = twoSidedCheck.Checked = false;
            ApplyRestoredSettings("{\"vrm_path\":\"" + J(a) + "\"}", first, false, true, null, null);
            RequireStatus(swayCheck.Checked && twoSidedCheck.Checked && !licenseConfirmed,
                "Missing options in a legacy VRM job must use the new defaults");
            ExpectStatus("SwaySupportedOnFormat", 2);
            File.AppendAllText(a, "replaced");
            RequireStatus(!IsPreviewFresh() && !SavePreviewSig(sig), "Replaced file accepted");
            ExpectStatus("SwayUnknown");
            vrmBox.Text = fbx;
            RequireStatus(!swayCheck.Checked && twoSidedCheck.Checked, "FBX is not a VRM");
            ExpectStatus("SwayNotVrm");
            vrmBox.Text = a.ToUpperInvariant();
            RequireStatus(swayCheck.Checked, "Case-insensitive VRM extension");
            vrmBox.Text = "";
            RequireStatus(swayStatusLabel.Text.Length == 0, "Stale status");
            Directory.Move(first, first + "-retired");
            RequireStatus(AvatarWorkName(b) == Path.GetFileName(other), "Lost alternate folder");
        }

    }

    internal static class SwayStatusCheck
    {
        [STAThread]
        public static int Main()
        {
            try
            {
                Application.EnableVisualStyles();
                using (var form = new MainForm()) form.TestSwayStatus();
                Console.WriteLine("Sway status OK");
                return 0;
            }
            catch (Exception exc)
            {
                Console.Error.WriteLine(exc);
                return 1;
            }
        }
    }
}
