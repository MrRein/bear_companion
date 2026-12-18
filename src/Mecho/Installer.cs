using System;
using System.Diagnostics;
using System.IO;

namespace Mecho;

/// <summary>
/// Пуснат от флашка (подаръкът): мечокът се „настанява“ сам, без въпроси и без админ права.
/// Копира се в %LocalAppData%\Programs\Mecho (обичайното място за такива програми), слага
/// се в менюто „Старт“, пуска се оттам и копието от флашката се затваря. Пускането с
/// Windows го записва вече инсталираният (при първото си пускане, виж TrayIcon).
/// Пуснат пак от флашката: ако там версията е по-нова – първо обновява, иначе само отваря
/// инсталирания. От друга папка (не флашка) нищо не прави – работи си, където е.
/// </summary>
public static class Installer
{
    public static string InstallDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Mecho");

    private static string InstalledExe => Path.Combine(InstallDir, "Mecho.exe");

    /// <summary>true – инсталира/пусна инсталирания и това копие трябва да спре.</summary>
    public static bool MaybeInstallFromUsb()
    {
        try
        {
            if (Environment.ProcessPath is not string exe) return false;
            string from = Path.GetDirectoryName(exe)!;
            if (!OnRemovableDrive(from) || SamePath(from, InstallDir)) return false;

            bool running = System.Threading.Mutex.TryOpenExisting("Mecho.SingleInstance", out var m);
            m?.Dispose();
            if (running) return true;   // вече си живее на компютъра – флашката няма какво да прави

            if (InstalledVersion() < Updater.CurrentVersion || !File.Exists(InstalledExe))
            {
                Directory.CreateDirectory(InstallDir);
                File.Copy(exe, InstalledExe, overwrite: true);   // и да е преименуван на флашката („Мечо.exe“)
                string assets = Path.Combine(from, "assets");
                if (Directory.Exists(assets)) CopyDir(assets, Path.Combine(InstallDir, "assets"));
                string list = Path.Combine(from, "files.txt");
                if (File.Exists(list)) File.Copy(list, Path.Combine(InstallDir, "files.txt"), overwrite: true);
                StartMenuShortcut();
            }
            Process.Start(new ProcessStartInfo(InstalledExe) { WorkingDirectory = InstallDir, UseShellExecute = true });
            return true;
        }
        catch (Exception ex)
        {
            // Не стана (няма място, антивирусна…): по-добре да тръгне от флашката, отколкото никак.
            CrashLog.Write(ex);
            return false;
        }
    }

    private static bool OnRemovableDrive(string dir)
    {
        string? root = Path.GetPathRoot(dir);
        return root != null && new DriveInfo(root).DriveType == DriveType.Removable;
    }

    private static bool SamePath(string a, string b) =>
        string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    private static int InstalledVersion()
    {
        if (!File.Exists(InstalledExe)) return 0;
        try { return FileVersionInfo.GetVersionInfo(InstalledExe).FileBuildPart; }
        catch (Exception) { return 0; }
    }

    private static void CopyDir(string from, string to)
    {
        var dir = Directory.CreateDirectory(to);
        dir.Attributes &= ~FileAttributes.Hidden;   // на флашката „assets“ е скрита, тук – не
        foreach (var f in Directory.GetFiles(from))
        {
            string dest = Path.Combine(to, Path.GetFileName(f));
            File.Copy(f, dest, overwrite: true);
            File.SetAttributes(dest, File.GetAttributes(dest) & ~(FileAttributes.Hidden | FileAttributes.ReadOnly));
        }
        foreach (var d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
    }

    /// <summary>„Мечо“ в менюто „Старт“ (без иконка на работния плот).</summary>
    private static void StartMenuShortcut()
    {
        try
        {
            string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Мечо.lnk");
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return;
            object shell = Activator.CreateInstance(shellType)!;
            object sc = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnk })!;
            var t = sc.GetType();
            t.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { InstalledExe });
            t.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { InstallDir });
            t.InvokeMember("IconLocation", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { InstalledExe + ",0" });
            t.InvokeMember("Description", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { "Мечо" });
            t.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, sc, null);
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex);
        }
    }
}
