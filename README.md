# Co-op Log Share

A mod for Slay the Spire 2. [Get it on the Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3835786375).

**New and untested.** Built for tracking down co-op bugs. Please leave a comment if anything breaks.

When something goes wrong in co-op, the useful half of the story is usually in the other player's log, and getting that file off their computer afterwards rarely happens. With this mod, everyone's game sends its log to the other players while you play.

## What you get

Each co-op session gets its own folder, `logs/coop/<date and time>`, inside the game's data folder. It holds one file per player, yours marked "(me)", with every line timestamped in UTC so the files line up even across time zones.

- The shared lines are the useful ones: everything the game logs as info, warnings and errors, plus the co-op sync details (actions, turn changes, connection events). Most of the debug noise is left out.
- If someone drops and comes back, their game catches up on the lines that were missed.
- Press **F8** to fetch your partner's complete log files: the current one and the one before it, in case they restarted the game after the problem. They arrive in the same folder after a few seconds.

The game's data folder is `%AppData%\SlayTheSpire2` on Windows and `~/Library/Application Support/SlayTheSpire2` on a Mac.

## Good to know

- Logs contain Steam names and IDs, the cards and choices from your run, and file paths. Your user folder is replaced with ~ in normal file paths. Only use this with people you'd send your log to anyway.
- Sharing starts from when you launched the game, so it can include solo play or an earlier lobby, with those players' names and IDs.
- Your partner can press F8 to get your full logs without asking first. You see a message when that happens. The older file can be from a different session.
- Nothing here changes the game, so it can't cause a desync. It does add its own network messages, which is why everyone needs it.
- Sending is throttled so it doesn't get in the way of the game's own traffic.
- The mod's own text is in English or Simplified Chinese, following the game's language setting (Traditional Chinese too).

**Co-op:** everyone in the lobby needs the same version of this mod, or the game won't let them join.

## Building

You need the .NET 9 SDK. Run `dotnet build -c Release`. It uses your installed copy of the game if it finds one, and public reference assemblies if it doesn't. The mod is `bin/Release/net9.0/Sts2LogShare.dll` plus `Sts2LogShare.json`.

Built for game version 0.111.1. Some code comments mention `docs/`, `research/` and `tools/` files from my own workspace. They aren't in this repo and you don't need them to build.

## License

The code in this repo is under the [MIT license](LICENSE). This is an unofficial fan mod. Slay the Spire 2 belongs to Mega Crit, and none of the game's files are included.

## 简体中文

**较新，尚未经过测试。**用于排查多人游戏中的问题。

游戏过程中，每位玩家的游戏日志会发送给其他玩家，保存在游戏数据文件夹的 `logs/coop/<日期时间>` 中，每位玩家一个文件，时间统一为 UTC。按 **F8** 可以获取队友完整的日志文件。

日志包含 Steam 名称和 ID、你这局游戏的内容以及文件路径；常规文件路径中的用户文件夹会替换为 ~。共享内容从你启动游戏时开始，因此可能包含单人游戏或之前的多人游戏，以及那些玩家的名称和 ID。队友按 F8 获取你的完整日志时不会先询问，但你会看到提示；其中较旧的文件可能来自另一次游戏。请只和你愿意分享日志的人一起使用。

多人游戏中，所有玩家都需要安装相同版本的本模组，否则无法加入。

本模组的界面文字支持简体中文和繁體中文，跟随游戏的语言设置。
