# Co-op Log Share

A mod for Slay the Spire 2. [Get it on the Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3835786375).

Built for tracking down co-op bugs. If something breaks, please leave a comment.

When something goes wrong in co-op, the useful half of the story is usually in the other player's log, and getting that file off their computer afterwards rarely happens. With this mod, your games send each other their logs while you play. It's optional: people without it can still play with you.

## What you get

Each co-op session gets its own folder, `logs/coop/<date and time>`, inside the game's data folder. It holds one file for each player who has the mod, yours marked "(me)", with every line timestamped in UTC so the files line up even across time zones.

- The shared lines are the useful ones: everything the game logs as info, warnings and errors, plus the co-op sync details (actions, turn changes, connection events). Most of the debug noise is left out.
- If someone drops and comes back, their game catches up on the lines that were missed.
- Press **F8** to fetch your partner's complete log of the current lobby, debug lines included. It arrives in the same folder after a few seconds.

The game's data folder is `%AppData%\SlayTheSpire2` on Windows and `~/Library/Application Support/SlayTheSpire2` on a Mac.

## Good to know

- Logs contain Steam names and IDs, the cards and choices from your run, and file paths. Your user folder is replaced with ~ in normal file paths. Only use this with people you'd send your log to anyway.
- Only the current lobby is shared, unless you change that in the settings. Solo play and earlier lobbies stay on your computer. If you drop out and rejoin the same run, that still counts as the same lobby.
- Your partner can press F8 to get your full log of the lobby without asking first. You see a message when that happens, and you can turn it off in the settings.
- Nothing here changes the game, so it can't cause a desync.
- Sending is throttled so it doesn't get in the way of the game's own traffic.
- The mod's own text is in English or Simplified Chinese, following the game's language setting (Traditional Chinese too).

## Settings

The settings are in **SSMM** (Slay the Spire Mod Menu). It's optional, and without it the mod uses its defaults.

- Stop sharing your log while you play, or stop others from getting your full log. You still get theirs.
- Share more than the current lobby: everything since you started the game, plus the log from before your last restart. Off unless you choose it.
- Leave out the co-op details, for a much smaller log.
- Change the F8 key, or how fast your full log is sent.
- Hide the messages on screen.
- Delete old shared logs after a week, a month or three months. They're kept by default.

Each player's settings only affect what that player sends and keeps.

**Co-op:** nobody has to have this mod to join, even if the host does. Logs are only shared between players who have it, and the host has to be one of them. Players without it aren't sent anything, and their logs aren't shared.

![](docs/image.png)

![](docs/01-ssmm-logshare-toast.png)

![](docs/02-ssmm-ssmm-sts2logshare.png)

## Building

You need the .NET 9 SDK. Run `dotnet build -c Release`. It uses your installed copy of the game if it finds one, and public reference assemblies if it doesn't. The mod is `bin/Release/net9.0/Sts2LogShare.dll` plus `Sts2LogShare.json`.

Built for game version 0.111.1. Some code comments mention `docs/`, `research/` and `tools/` files from my own workspace. They aren't in this repo and you don't need them to build.

## License

The code in this repo is under the [MIT license](LICENSE). This is an unofficial fan mod. Slay the Spire 2 belongs to Mega Crit, and none of the game's files are included.

## 简体中文

用于排查多人游戏中的问题，遇到问题请留言。

游戏过程中，安装了本模组的玩家会互相发送游戏日志，保存在游戏数据文件夹的 `logs/coop/<日期时间>` 中，每位玩家一个文件，时间统一为 UTC。按 **F8** 可以获取队友在当前房间中的完整日志。

日志包含 Steam 名称和 ID、你这局游戏的内容以及文件路径；常规文件路径中的用户文件夹会替换为 ~。只共享当前房间的日志，单人游戏和之前的房间不会共享；掉线后重新加入同一局游戏仍算同一个房间。队友按 F8 获取你的完整日志时不会先询问，但你会看到提示。请只和你愿意分享日志的人一起使用。

多人游戏中本模组是可选的：即使房主安装了，其他玩家没有安装也可以加入。日志只在安装了本模组的玩家之间共享，并且房主必须安装。

设置在 SSMM（Slay the Spire Mod Menu）中，可以选择共享哪些内容、是否允许他人获取你的完整日志、更改 F8 按键，以及自动删除旧日志。SSMM 不是必需的，没有它时本模组使用默认设置。

本模组的界面文字支持简体中文和繁體中文，跟随游戏的语言设置。
