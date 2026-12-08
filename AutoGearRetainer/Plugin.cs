using AutoGearRetainer.Gear;
using AutoGearRetainer.Windows;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace AutoGearRetainer;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IChatGui Chat { get; private set; } = null!;
    [PluginService] internal static ITextureProvider TextureProvider { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    private const string CommandName = "/autogear";

    public Configuration Configuration { get; }
    public GearPlanner Planner { get; }
    public EquipQueue Equipper { get; }

    public readonly WindowSystem WindowSystem = new("AutoGearRetainer");
    public PreviewWindow PreviewWindow { get; }
    public ConfigWindow ConfigWindow { get; }
    private readonly RetainerButtonOverlay overlay;

    public Plugin()
    {
        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

        Planner = new GearPlanner(Configuration);
        Equipper = new EquipQueue();

        PreviewWindow = new PreviewWindow(this);
        ConfigWindow = new ConfigWindow(this);
        overlay = new RetainerButtonOverlay(this);

        WindowSystem.AddWindow(PreviewWindow);
        WindowSystem.AddWindow(ConfigWindow);
        WindowSystem.AddWindow(overlay);

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Show recommended gear for the retainer whose gear window is open. '/autogear config' opens settings.",
        });

        PluginInterface.UiBuilder.Draw += WindowSystem.Draw;
        PluginInterface.UiBuilder.OpenConfigUi += ConfigWindow.Toggle;
        PluginInterface.UiBuilder.OpenMainUi += OpenPreview;
        Framework.Update += Equipper.OnUpdate;
    }

    public void Dispose()
    {
        Framework.Update -= Equipper.OnUpdate;
        PluginInterface.UiBuilder.Draw -= WindowSystem.Draw;
        PluginInterface.UiBuilder.OpenConfigUi -= ConfigWindow.Toggle;
        PluginInterface.UiBuilder.OpenMainUi -= OpenPreview;
        WindowSystem.RemoveAllWindows();
        CommandManager.RemoveHandler(CommandName);
        Equipper.Abort("plugin unloaded");
    }

    private void OnCommand(string command, string args)
    {
        if (args.Trim().Equals("config", System.StringComparison.OrdinalIgnoreCase))
            ConfigWindow.Toggle();
        else
            OpenPreview();
    }

    /// <summary>Recompute the plan for the open retainer and show it, like the game's Recommended Gear dialog.</summary>
    public void OpenPreview()
    {
        PreviewWindow.Refresh();
        PreviewWindow.IsOpen = true;
    }
}
