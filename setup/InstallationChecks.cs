using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Folder = System.Environment.SpecialFolder;

namespace Speck
{
    // This suite changes real per-user Windows settings. Only run on a fresh hosted runner.
    internal static class InstallationChecks
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Speck";

        static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        static string PathIn(Folder folder, string name)
        {
            string root = Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);
            Check(Path.IsPathRooted(root), "Missing shell folder " + folder);
            return Path.Combine(root, name);
        }

        static void Absent(string path)
        {
            Check(!File.Exists(path) && !Directory.Exists(path), "Unexpected existing path " + path);
        }

        static void CheckLink(string path, string target, string args, bool create = false)
        {
            if (!create) Check(File.Exists(path), "Missing " + path);
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            try {
                dynamic link = shell.CreateShortcut(path);
                try {
                    if (create) {
                        link.TargetPath = target;
                        link.Arguments = args;
                        link.Save();
                    }
                    Check(String.Equals((string)link.TargetPath, target, StringComparison.OrdinalIgnoreCase)
                        && (string)link.Arguments == args, "Incorrect shortcut " + path);
                } finally { Marshal.ReleaseComObject((object)link); }
            } finally { Marshal.ReleaseComObject((object)shell); }
        }

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length != 1 || args[0] != "/test" || Environment.OSVersion.Platform != PlatformID.Win32NT ||
                !Environment.Is64BitProcess || Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true" ||
                Environment.GetEnvironmentVariable("RUNNER_OS") != "Windows" ||
                Environment.GetEnvironmentVariable("SPECK_TEST_RUNNER") != "github-hosted") {
                Console.Error.WriteLine("Installation checks require /test on a disposable GitHub-hosted Windows runner.");
                return 2;
            }

            string root = PathIn(Folder.LocalApplicationData, @"Programs\Speck");
            string exe = Path.Combine(root, "Speck.exe"), remove = Path.Combine(root, "Uninstall.exe");
            string prefs = PathIn(Folder.LocalApplicationData, "Speck");
            string menu = PathIn(Folder.Programs, "Speck.lnk");
            string startup = PathIn(Folder.Startup, "Speck.lnk");
            string desktop = PathIn(Folder.DesktopDirectory, "Speck.lnk");
            foreach (string path in new[] { root, prefs, menu, startup, desktop, PathIn(Folder.Startup, "SmoothZoom.lnk") })
                Absent(path);
            using (var entry = Registry.CurrentUser.OpenSubKey(Key)) Check(entry == null, "Existing registration");

            WindowChecks.Run(exe, remove);
            // Exercise the backend a second time with a versioned stand-in for the uninstaller.
            // This pass checks file handling without running either installed executable.
            string stub = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Uninstall.exe");
            File.Copy(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SpeckSetup.exe"), stub);
            new Installation().Install(false, false);
            Check(new Installation().Installed && File.Exists(exe) && File.Exists(remove), "Clean install");
            using (var entry = Registry.CurrentUser.OpenSubKey(Key))
                Check(entry != null && (string)entry.GetValue("UninstallString") == "\"" + remove + "\"", "Uninstall registration");
            CheckLink(menu, exe, "/menu");
            Absent(startup);
            Absent(desktop);

            Directory.CreateDirectory(prefs);
            string settings = Path.Combine(prefs, "preferences.ini");
            File.WriteAllText(settings, "speed=2");
            File.Delete(menu);
            File.Delete(exe);
            new Installation().Install(true, true);
            var repaired = new Installation();
            Check(repaired.Installed && repaired.StartupEnabled && repaired.DesktopEnabled, "Repair with shortcuts");
            CheckLink(menu, exe, "/menu");
            CheckLink(desktop, exe, "/menu");
            CheckLink(startup, exe, "/background");
            Check(File.ReadAllText(settings) == "speed=2", "Repair changed preferences");

            string other = Path.Combine(root, "unrelated.txt");
            File.WriteAllText(other, "keep");
            string foreign = typeof(InstallationChecks).Assembly.Location;
            CheckLink(desktop, foreign, "", true);
            bool refused = false;
            try { new Installation().Install(false, true); }
            catch (IOException) { refused = true; }
            Check(refused, "Setup accepted a conflicting desktop link");
            CheckLink(desktop, foreign, "");
            CheckLink(startup, exe, "/background");
            CheckLink(menu, exe, "/menu");

            new Installation().Uninstall();
            Check(!new Installation().Installed, "Still installed");
            foreach (string path in new[] { exe, remove, startup, menu }) Absent(path);
            using (var entry = Registry.CurrentUser.OpenSubKey(Key)) Check(entry == null, "Still registered");
            CheckLink(desktop, foreign, "");
            Check(File.ReadAllText(settings) == "speed=2", "Uninstall changed preferences");
            Check(File.ReadAllText(other) == "keep", "Uninstall removed unrelated data");
            File.Delete(desktop);
            File.Delete(other);
            File.Delete(settings);
            Directory.Delete(root);
            Directory.Delete(prefs);
            File.Delete(stub);
            Console.WriteLine("Speck installation checks passed.");
            return 0;
        }
    }
}
