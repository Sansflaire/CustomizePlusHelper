using Dalamud.Game.Command;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

using CustomizePlusHelper.Windows;

namespace CustomizePlusHelper;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static IPluginLog              Log             { get; private set; } = null!;
    [PluginService] internal static ICommandManager         CommandManager  { get; private set; } = null!;
    [PluginService] internal static IClientState            ClientState     { get; private set; } = null!;
    [PluginService] internal static IObjectTable            ObjectTable     { get; private set; } = null!;
    [PluginService] internal static ITextureProvider        TextureProvider { get; private set; } = null!;

    private const string Command = "/cphelper";

    internal Configuration      Config { get; }
    internal CustomizePlusIpc   Ipc    { get; }
    private  readonly MainWindow _mainWindow;

    public Plugin()
    {
        Config = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        Ipc    = new CustomizePlusIpc();

        _mainWindow = new MainWindow(this);

        CommandManager.AddHandler(Command, new CommandInfo(OnCommand)
        {
            HelpMessage = "/cphelper — Open the Customize+ Helper window",
        });

        PluginInterface.UiBuilder.Draw      += DrawUI;
        PluginInterface.UiBuilder.OpenMainUi += OnOpenMainUi;

        Log.Info("[CustomizePlusHelper] Loaded.");
    }

    public void Dispose()
    {
        PluginInterface.UiBuilder.Draw      -= DrawUI;
        PluginInterface.UiBuilder.OpenMainUi -= OnOpenMainUi;
        CommandManager.RemoveHandler(Command);
        _mainWindow.Dispose();
        Ipc.Dispose();
        Log.Info("[CustomizePlusHelper] Unloaded.");
    }

    private void OnCommand(string command, string args) => _mainWindow.IsOpen = !_mainWindow.IsOpen;
    private void OnOpenMainUi()                         => _mainWindow.IsOpen = true;
    private void DrawUI()                               => _mainWindow.Draw();

    internal void SaveConfig() => PluginInterface.SavePluginConfig(Config);
}
