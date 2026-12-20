using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Speck Setup")]
[assembly: AssemblyProduct("Speck")]
[assembly: AssemblyDescription("Install or remove Speck for the current Windows user")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]

namespace Speck
{
    internal sealed class Setup : WelcomeWindow
    {
        readonly Installation installation = new Installation();
        readonly bool removing, update;
        int result = 2;

        Setup(bool uninstall) : base(uninstall ? "Uninstall Speck" : "Speck Setup")
        {
            removing = uninstall;
            update = installation.Installed;
            if (removing) {
                Page("Remove Speck?", "This removes Speck and its shortcuts. Your settings stay here.",
                    "Uninstall Speck", "", false, null, "Keep Speck");
                Illustrate(.45, false, false);
            } else {
                Startup.Checked = installation.StartupEnabled;
                Desktop.Checked = installation.DesktopEnabled;
                Page(update ? "Welcome back." : "Meet Speck.",
                    update ? "Refresh Speck and keep your shortcuts and settings." :
                             "Zoom your whole screen with a key and a scroll.",
                    update ? "Update Speck" : "Install Speck",
                    "Just for this Windows account. No admin access needed.", true);
            }
        }

        protected override void Proceed()
        {
            if (result == 0) { Close(); return; }
            Enabled = false;
            UseWaitCursor = true;
            try {
                if (removing) installation.Uninstall();
                else installation.Install(Startup.Checked, Desktop.Checked);
                result = 0;
            } catch (Exception e) {
                MessageBox.Show(this, e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            } finally {
                UseWaitCursor = false;
                Enabled = true;
            }
            if (removing) {
                Page("See you around.", "Speck has been removed from this account.",
                    "Done", "Your preferences are saved for next time.");
                Illustrate(.25, true, false);
                return;
            }
            try {
                using (Process.Start(new ProcessStartInfo(installation.Executable, update ? "/menu" : "/guide") {
                    WorkingDirectory = Path.GetDirectoryName(installation.Executable), UseShellExecute = false
                })) {}
            } catch (Exception e) {
                MessageBox.Show(this, "Speck is installed. Open it from Start to finish.\n\n" + e.Message,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            Close();
        }

        [STAThread]
        static int Main(string[] args)
        {
            try {
                bool created;
                using (var mutex = new Mutex(true, @"Local\Speck.Setup.{829C59C3-5F41-4FB0-BDB6-61493C489A5D}", out created)) {
                    if (!created) throw new InvalidOperationException("Speck Setup is already open.");
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                    Application.EnableVisualStyles();
                    using (var window = new Setup(args.Length == 1 && args[0] == "/uninstall")) {
                        Application.Run(window);
                        return window.result;
                    }
                }
            } catch (Exception e) {
                MessageBox.Show(e.Message, "Speck Setup", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 1;
            }
        }
    }
}
