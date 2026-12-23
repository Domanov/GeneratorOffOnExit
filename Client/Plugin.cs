using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using GeneratorOffOnExit.Client.Patches;
using static GeneratorOffOnExit.Client.Constants.Plugin;

namespace GeneratorOffOnExit.Client;

[BepInPlugin(Guid, Name, Version)]
[BepInDependency(GuidSptCore, BepInDependency.DependencyFlags.HardDependency)]
public class Plugin : BasePlugin
{
    public const string Guid = "com.dmnv.generatoroffonexit";
    public const string Name = "Dmnv-GeneratorOffOnExit";
    public const string Version = "1.0.0";

    internal static new ManualLogSource Log;

    public override void Load()
    {
        Log = base.Log;
        new ExitDialogPatch().Enable();
        new EnterKeyPatch().Enable();
        Log.LogInfo($"{Name} {Version} loaded");
    }
}
