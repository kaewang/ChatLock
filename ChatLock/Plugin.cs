using System;
using System.Collections.Generic;
using Dalamud.Game.Command;
using Dalamud.Hooking;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.Shell;

namespace ChatLock;

public sealed unsafe class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] internal static IGameInteropProvider GameInterop { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    private const string OnCommand = "/chatlockon";
    private const string OffCommand = "/chatlockoff";

    /// <summary>
    /// Text commands that send a message to another player / channel.
    /// Any of these followed by text is blocked. Used alone (e.g. "/p") they only
    /// switch the active chat channel, which is harmless, so they are allowed.
    /// </summary>
    private static readonly HashSet<string> ChatChannelCommands = new(StringComparer.OrdinalIgnoreCase)
    {
        "/say", "/s",
        "/yell", "/y",
        "/shout", "/sh",
        "/tell", "/t",
        "/reply", "/r",
        "/party", "/p",
        "/alliance", "/a",
        "/freecompany", "/fc",
        "/novice", "/beginner", "/n",
        "/pvpteam",
        "/emote", "/em",
        "/linkshell1", "/linkshell2", "/linkshell3", "/linkshell4",
        "/linkshell5", "/linkshell6", "/linkshell7", "/linkshell8",
        "/l1", "/l2", "/l3", "/l4", "/l5", "/l6", "/l7", "/l8",
        "/cwlinkshell1", "/cwlinkshell2", "/cwlinkshell3", "/cwlinkshell4",
        "/cwlinkshell5", "/cwlinkshell6", "/cwlinkshell7", "/cwlinkshell8",
        "/cwl1", "/cwl2", "/cwl3", "/cwl4", "/cwl5", "/cwl6", "/cwl7", "/cwl8",
    };

    private readonly Configuration configuration;

    // ShellCommandModule.ExecuteCommandInner is the single funnel for everything
    // entered in the chat box *and* every macro line: plain text (sent to the
    // active channel), channel commands like "/p hello", and regular commands.
    private readonly Hook<ShellCommandModule.Delegates.ExecuteCommandInner> executeCommandHook;

    public Plugin()
    {
        configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

        executeCommandHook = GameInterop.HookFromAddress<ShellCommandModule.Delegates.ExecuteCommandInner>(
            ShellCommandModule.Addresses.ExecuteCommandInner.Value,
            ExecuteCommandDetour);
        executeCommandHook.Enable();

        CommandManager.AddHandler(OnCommand, new CommandInfo(OnEnableCommand)
        {
            HelpMessage = "Block all outgoing chat messages (they are dropped and an error is shown).",
        });
        CommandManager.AddHandler(OffCommand, new CommandInfo(OnDisableCommand)
        {
            HelpMessage = "Stop blocking outgoing chat messages.",
        });

        if (configuration.Enabled)
            Log.Information("Chat Lock is enabled: outgoing chat messages will be blocked.");
    }

    public void Dispose()
    {
        CommandManager.RemoveHandler(OnCommand);
        CommandManager.RemoveHandler(OffCommand);
        executeCommandHook.Dispose();
    }

    private void OnEnableCommand(string command, string args) => SetEnabled(true);

    private void OnDisableCommand(string command, string args) => SetEnabled(false);

    private void SetEnabled(bool enabled)
    {
        configuration.Enabled = enabled;
        configuration.Save();

        if (enabled)
            ChatGui.PrintError("[Chat Lock] ON — outgoing chat messages will be blocked. Use /chatlockoff to allow them again.");
        else
            ChatGui.Print("[Chat Lock] OFF — chat messages will be sent normally.");
    }

    private void ExecuteCommandDetour(ShellCommandModule* thisPtr, Utf8String* message, UIModule* uiModule)
    {
        try
        {
            if (configuration.Enabled && message != null && IsOutgoingChatMessage(message->ToString()))
            {
                ChatGui.PrintError("[Chat Lock] Message blocked — chat lock is on. Use /chatlockoff to send messages again.");
                return; // Drop the message: never hand it to the game.
            }
        }
        catch (Exception ex)
        {
            // Never let an exception escape into game code. Fail closed while enabled.
            Log.Error(ex, "Error while inspecting outgoing chat message.");
            if (configuration.Enabled)
            {
                ChatGui.PrintError("[Chat Lock] Message blocked (internal error while checking it).");
                return;
            }
        }

        executeCommandHook.Original(thisPtr, message, uiModule);
    }

    /// <summary>
    /// Returns true if the text would be sent to other players: either plain text
    /// (goes to the currently selected chat channel) or a chat-channel command with a message.
    /// Other commands (/echo, emotes, /gearset, plugin commands like /chatlockoff, ...) are allowed.
    /// </summary>
    internal static bool IsOutgoingChatMessage(string text)
    {
        var trimmed = text.TrimStart();
        if (trimmed.Length == 0)
            return false;

        // Plain text without a leading slash is sent to the active chat channel.
        if (trimmed[0] != '/')
            return true;

        var spaceIndex = trimmed.IndexOfAny([' ', '　', '\t']);
        if (spaceIndex < 0)
            return false; // e.g. "/p" alone just switches channel.

        var command = trimmed[..spaceIndex];
        var rest = trimmed[(spaceIndex + 1)..].Trim();
        return rest.Length > 0 && ChatChannelCommands.Contains(command);
    }
}
