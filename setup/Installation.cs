using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using Folder = System.Environment.SpecialFolder;

namespace Speck
{
    // Both setup and removal run from an extracted, temporary directory.
    internal sealed class Installation
    {
        const string Entry = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Speck";
        const string InstanceId = ".{829C59C3-5F41-4FB0-BDB6-61493C489A5D}";

        static string In(Folder folder, string name)
        {
            string root = Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);
            if (String.IsNullOrEmpty(root)) throw new IOException("Windows couldn't locate the " + folder + " folder.");
            return Path.Combine(root, name);
        }

        static string Home { get { return In(Folder.LocalApplicationData, @"Programs\Speck"); } }
        internal string Executable { get { return Path.Combine(Home, "Speck.exe"); } }
        static string Uninstaller { get { return Path.Combine(Home, "Uninstall.exe"); } }
        internal bool Installed { get { try { return ProductVersion(Executable) != null; } catch { return false; } } }
        internal bool DesktopEnabled { get { return HasLink(Folder.DesktopDirectory); } }
        internal bool StartupEnabled { get { return HasLink(Folder.Startup); } }

        static bool Same(string a, string b)
        {
            return String.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        static Version ProductVersion(string path)
        {
            if (!File.Exists(path)) return null;
            FileVersionInfo file = FileVersionInfo.GetVersionInfo(path);
            if (file.ProductName != "Speck" || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Setup won't replace or remove an unrecognized file. Check " + path);
            return new Version(file.FileMajorPart, file.FileMinorPart, file.FileBuildPart, file.FilePrivatePart);
        }

        bool HasLink(Folder folder)
        {
            try {
                string path = In(folder, "Speck.lnk");
                return File.Exists(path) && Same(Shortcut(path), Executable);
            } catch { return false; } // Recheck and report errors when the user clicks Install.
        }

        // With no arguments, inspect an existing shortcut without saving it.
        string Shortcut(string path, string arguments = null)
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            try {
                dynamic link = shell.CreateShortcut(path);
                try {
                    if (arguments == null) return (string)link.TargetPath;
                    link.TargetPath = Executable;
                    link.Arguments = arguments;
                    link.WorkingDirectory = Home;
                    link.Description = "Speck";
                    link.Save();
                    return Executable;
                } finally { Marshal.ReleaseComObject((object)link); }
            } finally { Marshal.ReleaseComObject((object)shell); }
        }

        static Exception OldStartup(string path)
        {
            return new IOException("Turn off Start with Windows in the old copy and exit it. " +
                "If that copy is gone, check the old shortcut in shell:startup.\n" + Path.GetFileName(path));
        }

        void SetLink(Changes changes, Folder folder, bool wanted, bool removing)
        {
            string path = In(folder, "Speck.lnk");
            if (File.Exists(path) && !Same(Shortcut(path), Executable)) {
                if (!removing && folder == Folder.Startup) throw OldStartup(path);
                if (wanted) throw new IOException("A different shortcut already exists. Rename it and try again.\n" + path);
                return;
            }
            if (wanted) {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                changes.Replace(path, temp => Shortcut(temp, folder == Folder.Startup ? "/background" : "/menu"));
            } else changes.Replace(path, null);
        }

        static Mutex Reserve(string product)
        {
            // Keep the name reserved so another launch can't race an update.
            bool created;
            var guard = new Mutex(false, @"Local\" + product + InstanceId, out created);
            if (created) return guard;
            guard.Dispose();
            throw new IOException(product + " is running. Right-click its system tray icon, choose Exit, then try again.");
        }

        internal void Install(bool startup, bool desktop)
        {
            using (Reserve("Speck"))
            using (Reserve("SmoothZoom")) {
                string old = In(Folder.Startup, "SmoothZoom.lnk");
                if (File.Exists(old)) {
                    string name = Path.GetFileName(Shortcut(old));
                    if (Same(name, "SmoothZoom.exe") || Same(name, "Speck.exe")) throw OldStartup(old);
                }
                Apply(false, startup, desktop);
            }
        }

        internal void Uninstall()
        {
            using (Reserve("Speck")) Apply(true, false, false);
        }

        void Apply(bool removing, bool startup, bool desktop)
        {
            bool hadHome = Directory.Exists(Home);
            if (hadHome && (File.GetAttributes(Home) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("The Speck folder is redirected. Check " + Home);
            Version current = ProductVersion(Executable);
            ProductVersion(Uninstaller);
            string payload = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Speck.exe");
            string helper = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Uninstall.exe");
            Version version = null;
            if (!removing) {
                version = ProductVersion(payload);
                if (version == null || ProductVersion(helper) == null)
                    throw new IOException("Setup is incomplete. Download a fresh copy of Speck Setup.");
            }
            bool registered;
            using (var entry = Registry.CurrentUser.OpenSubKey(Entry)) {
                registered = entry != null;
                if (registered) {
                    if (!Same(entry.GetValue("UninstallString") as string, "\"" + Uninstaller + "\""))
                        throw new IOException("A different copy is registered. Check Speck in Windows Settings > Apps.");
                    Version recorded;
                    if (Version.TryParse(entry.GetValue("DisplayVersion") as string, out recorded) &&
                        (current == null || recorded > current))
                        current = recorded;
                }
            }
            if (!removing && current != null && current > version)
                throw new IOException("A newer version is already installed. Download the latest Speck Setup.");

            var changes = new Changes();
            try {
                if (!removing) {
                    Directory.CreateDirectory(Home);
                    changes.Replace(Executable, temp => File.Copy(payload, temp));
                    changes.Replace(Uninstaller, temp => File.Copy(helper, temp));
                }
                SetLink(changes, Folder.Programs, !removing, removing);
                SetLink(changes, Folder.DesktopDirectory, desktop, removing);
                SetLink(changes, Folder.Startup, startup, removing);
                if (removing) {
                    changes.Replace(Uninstaller, null);
                    changes.Replace(Executable, null);
                    if (registered) Registry.CurrentUser.DeleteSubKey(Entry);
                } else {
                    changes.Register(registered, new Dictionary<string, object> {
                        { "DisplayName", "Speck" }, { "DisplayVersion", version.ToString(3) },
                        { "InstallLocation", Home }, { "DisplayIcon", "\"" + Executable + "\",0" },
                        { "UninstallString", "\"" + Uninstaller + "\"" },
                        { "URLInfoAbout", "https://haider0072.github.io/Speck/" },
                        { "NoModify", 1 }, { "NoRepair", 1 }
                    });
                }
            } catch (Exception error) {
                if (!changes.RollBack())
                    throw new IOException(error.Message + "\nSome changes couldn't be reversed. Run setup again to repair Speck.", error);
                throw;
            } finally {
                // Never remove user data. Directory.Delete only succeeds for an empty folder.
                changes.CleanUp();
                try { if (removing || (!hadHome && !File.Exists(Executable))) Directory.Delete(Home); }
                catch (IOException) {} catch (UnauthorizedAccessException) {}
            }
        }

        // Stage in each destination folder so moves also work on redirected desktops.
        sealed class Changes
        {
            readonly Stack<Action> undo = new Stack<Action>();
            readonly List<string> leftovers = new List<string>();

            internal void Replace(string path, Action<string> write)
            {
                string prefix = Path.Combine(Path.GetDirectoryName(path), Guid.NewGuid().ToString("N"));
                string temp = prefix + Path.GetExtension(path);
                if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0)
                    throw new IOException("This file is read-only. Check its permissions and try again.\n" + path);
                if (write != null) {
                    leftovers.Add(temp);
                    write(temp);
                }
                if (File.Exists(path)) {
                    string backup = prefix + ".bak";
                    File.Move(path, backup);
                    leftovers.Add(backup);
                    undo.Push(delegate { File.Move(backup, path); });
                }
                if (write != null) {
                    File.Move(temp, path);
                    undo.Push(delegate { File.Delete(path); });
                }
            }

            internal void Register(bool existed, Dictionary<string, object> fields)
            {
                using (var key = Registry.CurrentUser.CreateSubKey(Entry)) {
                    if (!existed) undo.Push(delegate { Registry.CurrentUser.DeleteSubKey(Entry, false); });
                    foreach (var field in fields) {
                        if (existed) {
                            string name = field.Key;
                            object previous = key.GetValue(name);
                            undo.Push(delegate {
                                using (var old = Registry.CurrentUser.OpenSubKey(Entry, true)) {
                                    if (previous == null) old.DeleteValue(name, false);
                                    else old.SetValue(name, previous);
                                }
                            });
                        }
                        key.SetValue(field.Key, field.Value);
                    }
                }
            }

            internal bool RollBack()
            {
                bool restored = true;
                while (undo.Count != 0) {
                    try { undo.Pop()(); }
                    catch { restored = false; }
                }
                if (!restored) leftovers.Clear(); // Keep backups for manual recovery.
                return restored;
            }

            internal void CleanUp()
            {
                foreach (string path in leftovers) {
                    try { File.Delete(path); }
                    catch (IOException) {} catch (UnauthorizedAccessException) {}
                }
            }
        }
    }
}
