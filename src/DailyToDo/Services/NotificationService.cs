using Microsoft.Win32;

namespace DailyToDo.Services;

/// <summary>
/// Sends Windows Action Center toasts (unpackaged desktop app, AUMID registered in HKCU).
/// Fails silently when the platform can't display toasts.
/// </summary>
public class NotificationService
{
    public const string Aumid = "DailyToDo.App";

    private bool _ready;

    public void Initialize()
    {
        try
        {
            RegisterAumid();
            _ready = true;
        }
        catch
        {
            _ready = false;
        }
    }

    private static void RegisterAumid()
    {
        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\AppUserModelId\" + Aumid);
        key?.SetValue("DisplayName", "DailyToDo 每日任务");
    }

    public bool Show(string title, string message, string tag)
    {
        if (!_ready) return false;
        try
        {
            var doc = new Windows.Data.Xml.Dom.XmlDocument();
            doc.LoadXml(
                $"<toast><visual><binding template='ToastGeneric'>" +
                $"<text>{Escape(title)}</text><text>{Escape(message)}</text>" +
                $"</binding></visual></toast>");
            var toast = new Windows.UI.Notifications.ToastNotification(doc) { Tag = tag };
            Windows.UI.Notifications.ToastNotificationManager.CreateToastNotifier(Aumid).Show(toast);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string Escape(string s) =>
        s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
}
