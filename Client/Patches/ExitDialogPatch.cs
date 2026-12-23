using System.Reflection;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace GeneratorOffOnExit.Client.Patches;

// The overload every message window goes through, so the button is also hidden again for any other message.
public class ExitDialogPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.ShowMessageWindow),
            new[]
            {
                typeof(MessageWindow), typeof(string), typeof(Il2CppSystem.Action), typeof(Il2CppSystem.Action), typeof(string),
                typeof(float), typeof(bool), typeof(bool), typeof(bool)
            });

    [PatchPrefix]
    public static void PatchPrefix(ref string description, ref Il2CppSystem.Action acceptAction, string caption, out bool __state)
    {
        __state = GeneratorExit.PrepareDialog(caption, ref description, ref acceptAction);
    }

    [PatchPostfix]
    public static void PatchPostfix(MessageWindow windowTemplate, bool __state)
    {
        GeneratorExit.UpdateButton(windowTemplate, __state);
    }
}
