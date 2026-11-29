# Chat Lock

A [Dalamud](https://dalamud.dev/api/) plugin for FINAL FANTASY XIV that stops you from sending chat messages.

| Command        | Effect |
| -------------- | ------ |
| `/chatlockon`  | Turn the lock on. Any outgoing chat message is dropped and an error is printed to your chat log. |
| `/chatlockoff` | Turn the lock off. Messages are sent normally. |

The on/off state is saved, so it survives game and plugin restarts.

## What gets blocked

While the lock is on, the plugin drops:

- Plain text typed into the chat box (it would go to your active channel).
- A chat-channel command followed by a message: `/say` `/s`, `/yell` `/y`, `/shout` `/sh`,
  `/tell` `/t`, `/reply` `/r`, `/party` `/p`, `/alliance` `/a`, `/freecompany` `/fc`,
  `/novice` `/beginner` `/n`, `/pvpteam`, `/emote` `/em`, `/linkshell1-8` `/l1-8`,
  `/cwlinkshell1-8` `/cwl1-8`.
- The same lines when a macro runs them.

Everything else still works: other commands (`/echo`, standard emotes like `/wave`, `/gearset`, `/ac`, plugin
commands such as `/chatlockoff`), and switching channel with a bare `/p`, `/fc` and so on.

## How it works

The plugin hooks `ShellCommandModule.ExecuteCommandInner` (through FFXIVClientStructs and
`IGameInteropProvider`). Every line entered in the chat box, and every macro line, passes through
this function. When the lock is on and the line would send a message, the hook prints an error
with `IChatGui.PrintError` and returns without calling the original function, so the game never
sends the line.

## Limitations

- Chat commands are matched by their English names. These work on every client language. Localised
  aliases on non-English clients, such as Japanese command names, are not recognised. Plain text is
  always blocked.
- Messages that other plugins send through other game paths that skip `ExecuteCommandInner` are not
  covered.

## Releasing

1. Bump `<Version>` in `ChatLock/ChatLock.csproj` (e.g. `1.0.1.0`) and push to `main`.
2. Publish a GitHub release with a matching tag (`v1.0.1.0`), either from the Releases page or with
   `gh release create v1.0.1.0 --generate-notes`.

The *Release* workflow then builds the plugin and attaches `latest.zip` and `ChatLock.json` to the release.
It fails if the tag does not match the project version.

## Building

Requirements: the .NET 10 SDK and a Dalamud dev install (XIVLauncher installs one, or set `DALAMUD_HOME`).

```sh
dotnet build -c Release
```

The output is `ChatLock/bin/Release/ChatLock/` (`ChatLock.json` + `latest.zip`). To load it locally, open
`/xlsettings` → Experimental, add the full path to `ChatLock/bin/Release/ChatLock.dll` under
*Dev Plugin Locations*, then enable it in `/xlplugins` → Dev Tools.
