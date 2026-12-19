using BepInEx;

namespace LegendaryLovers;

[BepInPlugin(Plugin.Id, "LEGENDARY LOVERS", "0.6.1")]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Id = "legendarylovers.aurel";

    public Plugin() => LoverRuntime.ScheduleStartup(Config, Logger);
}
