using System.Runtime.InteropServices;

namespace EarLink.App.Services;

/// <summary>
/// Проверка полноэкранного режима Windows (игры Direct3D, презентации),
/// чтобы всплывающая карточка кейса не перебивала игру.
/// </summary>
public static class FullscreenDetector
{
    private enum QueryUserNotificationState
    {
        QUNS_NOT_PRESENT = 1,
        QUNS_BUSY = 2,
        QUNS_RUNNING_D3D_FULL_SCREEN = 3,
        QUNS_PRESENTATION_MODE = 4,
        QUNS_ACCEPTS_NOTIFICATIONS = 5,
        QUNS_QUIET_TIME = 6,
        QUNS_APP = 7
    }

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out QueryUserNotificationState pquns);

    public static bool IsFullscreenBusy()
    {
        try
        {
            if (SHQueryUserNotificationState(out var state) == 0)
            {
                return state is QueryUserNotificationState.QUNS_BUSY
                    or QueryUserNotificationState.QUNS_RUNNING_D3D_FULL_SCREEN
                    or QueryUserNotificationState.QUNS_PRESENTATION_MODE;
            }
        }
        catch
        {
            // Fallback: не блокируем показ.
        }

        return false;
    }
}
