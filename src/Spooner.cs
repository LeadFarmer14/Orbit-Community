using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Orbit {
    const string SpoonerAction = "Spooner Systems";
    const string SpoonerExe = "SpoonerSystems.exe";
    const string SpoonerSite = "https://systems.citizenspooner.com/";

    // This is a local file lookup, not an installer or a telemetry provider.
    static IEnumerable<string> FindSpooner() {
        string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return FindSpooner(new[] {
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            user.Length == 0 ? "" : Path.Combine(user, "Downloads"),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        });
    }

    static IEnumerable<string> FindSpooner(IEnumerable<string> roots) {
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots.Distinct(StringComparer.OrdinalIgnoreCase)) {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
            foreach (var dir in new[] {root}.Concat(SpoonerFolders(root).SelectMany(
                sub => new[] {sub}.Concat(SpoonerFolders(sub))))) {
                foreach (var candidate in new[] {
                    Path.Combine(dir, "bin", SpoonerExe), Path.Combine(dir, SpoonerExe)
                }) {
                    string path = ValidSpoonerPath(candidate);
                    if (path != null && found.Add(path)) yield return path;
                }
            }
        }
    }

    static string[] SpoonerFolders(string root) {
        try { return Directory.EnumerateDirectories(root, "Spooner*", SearchOption.TopDirectoryOnly).Take(32).ToArray(); }
        catch (UnauthorizedAccessException) { return new string[0]; }
        catch (IOException) { return new string[0]; }
        catch (System.Security.SecurityException) { return new string[0]; }
    }

    static string ValidSpoonerPath(string file) {
        if (string.IsNullOrWhiteSpace(file)) return null;
        try {
            // Do not accept relative paths (including C:foo), UNC paths or executables on mapped shares.
            if (file.Length < 3 || !char.IsLetter(file[0]) || file[1] != ':' ||
                (file[2] != Path.DirectorySeparatorChar && file[2] != Path.AltDirectorySeparatorChar)) return null;
            string path = Path.GetFullPath(file);
            if (!string.Equals(Path.GetFileName(path), SpoonerExe, StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(path) || new DriveInfo(Path.GetPathRoot(path)).DriveType == DriveType.Network) return null;
            return path;
        } catch (ArgumentException) { return null; }
          catch (NotSupportedException) { return null; }
          catch (IOException) { return null; }
          catch (UnauthorizedAccessException) { return null; }
          catch (System.Security.SecurityException) { return null; }
    }

    static void OpenSpoonerDownload() {
        using (Process.Start(new ProcessStartInfo(SpoonerSite) { UseShellExecute = true })) { }
    }

    void LaunchSpooner(Tile tile) {
        string path = ValidSpoonerPath(tile.target);
        if (path == null) {
            if (MessageBox.Show(this,
                "No usable Spooner Systems copy is configured. Right-click or edit this button to detect or browse for it.\n\nOpen CitizenSpooner's official download page?",
                SpoonerAction, MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                OpenSpoonerDownload();
            return;
        }
        string dir = Path.GetDirectoryName(path);
        if (string.Equals(Path.GetFileName(dir), "bin", StringComparison.OrdinalIgnoreCase))
            dir = Path.GetDirectoryName(dir);
        var started = Process.Start(new ProcessStartInfo(path) { WorkingDirectory = dir, UseShellExecute = false });
        if (started != null) ShowSpoonerReturn(started);
        Notify(tile.label);
    }
}
