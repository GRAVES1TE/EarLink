using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace EarLink.App.Services;

/// <summary>
/// Регистрация и удаление ярлыка EarLink в пользовательском меню «Пуск»
/// (%AppData%\Microsoft\Windows\Start Menu\Programs\EarLink.lnk) без прав администратора.
/// Обеспечивает поиск в Windows и возможность закрепить приложение в «Пуске» и на панели задач.
/// </summary>
public static class StartMenuShortcutService
{
    private static string ShortcutPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Programs),
        "EarLink.lnk");

    public static bool Exists() => File.Exists(ShortcutPath);

    /// <summary>
    /// Автоматически создаёт или обновляет ярлык, если запущен сам EarLink.exe (а не dotnet.exe).
    /// </summary>
    public static bool EnsureShortcutForCurrentExe()
    {
        string? exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
            return false;

        string fileName = Path.GetFileName(exePath);
        if (!fileName.Equals("EarLink.exe", StringComparison.OrdinalIgnoreCase))
            return false;

        return CreateOrUpdate(exePath);
    }

    public static bool SetEnabled(bool enabled)
    {
        if (!enabled)
            return Remove();

        string? exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
            return false;

        return CreateOrUpdate(exePath);
    }

    public static bool CreateOrUpdate(string targetExePath)
    {
        try
        {
            var dir = Path.GetDirectoryName(ShortcutPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var link = (IShellLinkW)new ShellLinkComObject();
            try
            {
                link.SetPath(targetExePath);
                link.SetWorkingDirectory(Path.GetDirectoryName(targetExePath) ?? string.Empty);
                link.SetDescription("EarLink — BLE battery monitor & Bluetooth audio companion");
                link.SetIconLocation(targetExePath, 0);

                var file = (IPersistFile)link;
                file.Save(ShortcutPath, true);
                return true;
            }
            finally
            {
                Marshal.ReleaseComObject(link);
            }
        }
        catch
        {
            return false;
        }
    }

    public static bool Remove()
    {
        try
        {
            if (File.Exists(ShortcutPath))
                File.Delete(ShortcutPath);
            return true;
        }
        catch
        {
            return false;
        }
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLinkComObject
    {
    }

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
