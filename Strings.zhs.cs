namespace Sts2Loc;

/// <summary>Simplified Chinese (zhs) text for Sts2LogShare. Keys are the exact English passed to L.T / L.F.</summary>
/// <remarks>Only the on-screen toasts. The log files themselves stay English.</remarks>
internal static partial class L
{
    private static readonly Dictionary<string, string> Zhs = new()
    {
        ["Co-op Log Share: no partner with this mod is connected right now."] =
            "联机日志共享：当前没有安装了此模组的队友在线。",
        ["Asking {0} for their full log..."] = "正在向{0}索取完整日志……",
        [" and "] = "、",
        ["Sending your game log to {0}..."] = "正在将你的游戏日志发送给{0}……",
        ["Finished sending your game log to {0}."] = "你的游戏日志已发送给{0}。",
        ["Saved {0}'s {1} to {2}"] = "已将{0}的{1}保存到{2}",

        // SSMM: settings and Control Panel
        ["Get everyone's full log"] =
            "获取所有人的完整日志",
        ["The same as pressing F8. Asks every player in your lobby who has this mod for their log of this lobby."] =
            "与按F8相同。向房间里每位装有本模组的玩家索取本房间的日志。",
        ["Open the shared logs folder"] =
            "打开共享日志文件夹",
        ["No logs have been shared yet."] =
            "还没有共享过日志。",
    };
}
