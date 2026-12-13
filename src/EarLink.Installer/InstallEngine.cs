using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using Microsoft.Win32;

namespace EarLink.Installer;

public sealed class InstallOptions
{
    public string InstallDir { get; }
    public bool CreateDesktopShortcut { get; }
    public bool EnableAutostart { get; }

    public InstallOptions(string installDir, bool createDesktopShortcut, bool enableAutostart)
    {
        InstallDir = installDir;
        CreateDesktopShortcut = createDesktopShortcut;
        EnableAutostart = enableAutostart;
    }
}

public static class InstallEngine
{
    private const string PayloadResourceName = "EarLink.Installer.payload.zip";
    private const string AppVersion = "1.1.0";
    private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string UninstallKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\EarLink";

    public static string DefaultInstallDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EarLink", "App");

    public static async Task<string> InstallAsync(
        InstallOptions options,
        IProgress<(int Percent, string Status)> progress,
        CancellationToken cancellationToken = default)
    {
        return await Task.Run(() =>
        {
            progress.Report((4, "Завершение запущенных процессов EarLink…"));
            StopRunningEarLink();

            var assembly = Assembly.GetExecutingAssembly();
            using var stream = assembly.GetManifestResourceStream(PayloadResourceName)
                ?? throw new InvalidOperationException("Встроенный архив приложения (payload.zip) не найден.");

            Directory.CreateDirectory(options.InstallDir);

            progress.Report((12, "Подготовка файлов…"));
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            var fileEntries = archive.Entries.Where(e => !string.IsNullOrEmpty(e.Name)).ToList();
            int total = Math.Max(1, fileEntries.Count);
            long totalBytes = 0;

            string rootFull = Path.GetFullPath(options.InstallDir);
            if (!rootFull.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                rootFull += Path.DirectorySeparatorChar;

            for (int i = 0; i < fileEntries.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var entry = fileEntries[i];
                string destPath = Path.GetFullPath(Path.Combine(options.InstallDir, entry.FullName));
                if (!destPath.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Некорректный путь в архиве.");

                string? destDir = Path.GetDirectoryName(destPath);
                if (!string.IsNullOrEmpty(destDir))
                    Directory.CreateDirectory(destDir);

                entry.ExtractToFile(destPath, overwrite: true);
                totalBytes += entry.Length;

                if (i == fileEntries.Count - 1 || i % 10 == 0)
                {
                    int pct = 15 + (int)((i + 1) * 70.0 / total);
                    progress.Report((pct, $"Копирование файлов ({i + 1}/{total})…"));
                }
            }

            string exePath = Path.Combine(options.InstallDir, "EarLink.exe");
            if (!File.Exists(exePath))
                throw new FileNotFoundException("После распаковки не найден EarLink.exe.", exePath);

            progress.Report((90, "Создание ярлыков…"));
            string startMenuPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                "EarLink.lnk");
            CreateShortcut(startMenuPath, exePath, "EarLink — BLE battery monitor & Bluetooth audio companion");

            string desktopPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                "EarLink.lnk");
            if (options.CreateDesktopShortcut)
                CreateShortcut(desktopPath, exePath, "EarLink");
            else if (File.Exists(desktopPath))
                TryDelete(desktopPath);

            progress.Report((95, "Регистрация в системе…"));
            SetAutostart(exePath, options.EnableAutostart);
            RegisterUninstallEntry(options.InstallDir, exePath, totalBytes);

            progress.Report((100, "Установка завершена"));
            return exePath;
        }, cancellationToken);
    }

    private static void StopRunningEarLink()
    {
        foreach (var proc in Process.GetProcessesByName("EarLink"))
        {
            try
            {
                proc.Kill();
                proc.WaitForExit(3000);
            }
            catch { }
            finally
            {
                proc.Dispose();
            }
        }
        Thread.Sleep(250);
    }

    private static void SetAutostart(string exePath, bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
            if (key is null) return;
            if (enabled)
                key.SetValue("EarLink", $"\"{exePath}\"");
            else
                key.DeleteValue("EarLink", throwOnMissingValue: false);
        }
        catch { }
    }

    private static void RegisterUninstallEntry(string installDir, string exePath, long totalBytes)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(UninstallKeyPath, writable: true);
            if (key is null) return;

            int estimatedKb = (int)Math.Max(1024, totalBytes / 1024);
            key.SetValue("DisplayName", "EarLink");
            key.SetValue("DisplayVersion", AppVersion);
            key.SetValue("Publisher", "GRAVES1TE");
            key.SetValue("DisplayIcon", $"\"{exePath}\",0");
            key.SetValue("InstallLocation", installDir);
            key.SetValue("UninstallString", $"\"{exePath}\" --uninstall");
            key.SetValue("EstimatedSize", estimatedKb, RegistryValueKind.DWord);
            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            key.SetValue("URLInfoAbout", "https://github.com/GRAVES1TE/EarLink");
        }
        catch { }
    }

    private static void CreateShortcut(string shortcutPath, string targetExePath, string description)
    {
        try
        {
            string? dir = Path.GetDirectoryName(shortcutPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var link = (IShellLinkW)new ShellLinkComObject();
            try
            {
                link.SetPath(targetExePath);
                link.SetWorkingDirectory(Path.GetDirectoryName(targetExePath) ?? string.Empty);
                link.SetDescription(description);
                link.SetIconLocation(targetExePath, 0);
                ((IPersistFile)link).Save(shortcutPath, true);
            }
            finally
            {
                Marshal.ReleaseComObject(link);
            }
        }
        catch { }
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); } catch { }
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLinkComObject { }

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cchMaxPath, nint pfd, uint fFlags);
        void GetIDList(out nint ppidl);
        void SetIDList(nint pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cchMaxName);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cchMaxPath);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cchMaxPath);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cchIconPath, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
        void Resolve(nint hwnd, uint fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }
}
