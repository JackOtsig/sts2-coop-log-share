namespace Sts2Loc;

/// <summary>Simplified Chinese (zhs) text for Sts2LogShare. Keys are the exact English passed to L.T / L.F.</summary>
/// <remarks>The on-screen messages and the SSMM page. The log files themselves stay English.</remarks>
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
        ["{0} has turned off sharing their full log."] = "{0}已关闭完整日志共享。",

        // SSMM: settings and Control Panel
        ["What you share"] =
            "你共享的内容",
        ["Share my log while playing"] =
            "游戏时共享我的日志",
        ["When it's off, you still get the others' logs. Turning it back on also sends what they missed."] =
            "关闭后，你仍会收到其他玩家的日志。重新开启时，也会补发他们错过的部分。",
        ["Let others get my full log"] =
            "允许其他玩家获取我的完整日志",
        ["They can ask for it at any time during the lobby. You see a message when it's sent."] =
            "他们在房间中随时可以索取。发送时你会看到提示。",
        ["Only share the current lobby"] =
            "只共享当前房间",
        ["When it's off, the others also get everything since you started the game, with solo play and earlier lobbies, and your full log comes with the one from before your last restart. Change it before you host or join."] =
            "关闭后，其他玩家还会收到你启动游戏以来的所有内容，包括单人游戏和之前的房间；获取你的完整日志时，也会附上你上次重启前的日志。请在创建或加入房间之前更改。",
        ["Include co-op details"] =
            "包含联机细节",
        ["Actions, turn changes and connection events. Most desyncs can't be found without them. They're about four fifths of the shared log, and always in the full log."] =
            "行动、回合变化和连接事件。没有它们，大多数不同步问题都无法查明。它们约占共享日志的五分之四，并且始终包含在完整日志中。",
        ["Full logs"] =
            "完整日志",
        ["Key to get everyone's full log"] =
            "获取所有人完整日志的按键",
        ["Speed for sending mine (KB per second)"] =
            "发送我的日志的速度（KB/秒）",
        ["Lower it if the game lags while your full log is being sent."] =
            "如果发送完整日志时游戏卡顿，请调低。",
        ["On this computer"] =
            "在这台电脑上",
        ["Show messages on screen"] =
            "在屏幕上显示提示",
        ["The lines at the top of the screen when a full log is asked for, sent or saved."] =
            "索取、发送或保存完整日志时，屏幕顶部显示的文字。",
        ["Delete old shared logs"] =
            "删除旧的共享日志",
        ["Checked once each time you start the game, when you enter your first co-op run."] =
            "每次启动游戏后，进入第一局多人游戏时检查一次。",
        ["Never"] =
            "从不",
        ["After a week"] =
            "一周后",
        ["After a month"] =
            "一个月后",
        ["After 3 months"] =
            "三个月后",

        ["Get everyone's full log"] =
            "获取所有人的完整日志",
        ["Asks every player in your lobby who has this mod for their log of this lobby. The key in the settings does the same."] =
            "向房间里每位装有本模组的玩家索取本房间的日志。设置中的按键效果相同。",
        ["No partner with this mod is connected right now."] =
            "当前没有安装了此模组的队友在线。",
        ["Open the shared logs folder"] =
            "打开共享日志文件夹",
        ["No logs have been shared yet."] =
            "还没有共享过日志。",
        ["Delete earlier shared logs"] =
            "删除之前的共享日志",
        ["This deletes the shared logs of every earlier session, yours and the other players'. Logs from since you started the game are kept."] =
            "这会删除之前每次游戏的共享日志，包括你和其他玩家的。本次启动游戏以来的日志会保留。",
        ["Update SSMM to use this."] =
            "请更新 SSMM 后再使用。",
        ["Deleted the logs of {0} session(s)."] =
            "已删除{0}次游戏的日志。",
        ["There are no logs from earlier sessions."] =
            "没有之前游戏的日志。",
    };
}
