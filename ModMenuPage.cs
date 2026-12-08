using System.ComponentModel;
using Godot;
using Sts2Loc;

namespace Sts2LogShare;

/// <summary>
/// Co-op Log Share in SSMM.
/// SSMM (Slay the Spire Mod Menu) finds this class by its name, so nothing here needs it: public
/// properties are settings, and methods with a DisplayName are buttons in its Control Panel.
/// Without SSMM, the settings keep the values below.
/// </summary>
internal static class ModMenuPage
{
    [DisplayName("Get everyone's full log")]
    [Description("The same as pressing F8. Asks every player in your lobby who has this mod for their log of this lobby.")]
    public static string GetFullLogs() => FullLog.Request();

    [DisplayName("Open the shared logs folder")]
    public static string? OpenFolder()
    {
        string folder = Path.GetDirectoryName(Files.Folder)!;
        if (!Directory.Exists(folder)) return L.T("No logs have been shared yet.");
        OS.ShellOpen(folder);
        return null;
    }

    internal static string Translate(string english) => L.T(english);
}
