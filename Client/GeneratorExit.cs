using System;
using System.Linq;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.Hideout;
using EFT.UI;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPTushonka.Reflection.Utils;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static GeneratorOffOnExit.Client.Constants.GeneratorExit;
using Object = UnityEngine.Object;

namespace GeneratorOffOnExit.Client;

internal static class GeneratorExit
{
    private const int ToggleTimeoutMs = 5000;

    private static DefaultUIButton _button;
    private static MessageWindow _window;
    private static float _originalWidth = -1f;

    private static bool _turnOffRequested;
    private static bool _turningOff;

    public static bool PrepareDialog(string caption, ref string description, ref Il2CppSystem.Action acceptAction)
    {
        if (caption != LocaleKeyExitCaption.Localized((string)null) || !PrepareDescription(ref description))
        {
            return false;
        }

        _turnOffRequested = false;
        Il2CppSystem.Action exit = acceptAction;
        acceptAction = new Action(() => OnAccepted(exit));
        return true;
    }

    private static bool PrepareDescription(ref string description)
    {
        string warning = LocaleKeyGeneratorWarning.Localized((string)null);
        if (description != null && description.Contains(warning))
        {
            return true;
        }

        if (Singleton<HideoutRepresentation>.Instantiated || !IsGeneratorOnInProfile())
        {
            return false;
        }

        description += $"\n<color=\"red\">{warning}</color>";
        return true;
    }

    public static void UpdateButton(MessageWindow window, bool visible)
    {
        if (!visible && (_button == null || window != _window))
        {
            return;
        }

        if (_button == null)
        {
            _button = CreateButton(window);
        }

        _button.gameObject.SetActive(visible);
        if (visible)
        {
            _button.SetHeaderText(LabelTurnOffAndExit, window._acceptButton.HeaderSize);
        }

        ResizeWindow(window, visible);
    }

    public static bool TryConfirm(BaseMessageWindow window)
    {
        if (!IsButtonActiveOn(window))
        {
            return false;
        }

        Confirm();
        return true;
    }

    private static async void OnAccepted(Il2CppSystem.Action exit)
    {
        if (_turningOff)
        {
            return;
        }

        // UI Fixes accepts dialogs on Enter by itself, without going through EnterKeyPatch.
        if (_turnOffRequested || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            _turningOff = true;
            try
            {
                await TurnOff();
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError($"Turning the generator off failed, exiting anyway: {exception}");
            }
            finally
            {
                _turningOff = false;
            }
        }

        exit.Invoke();
    }

    private static bool IsButtonActiveOn(BaseMessageWindow window) =>
        _button != null && window == _window && _button.gameObject.activeInHierarchy;

    private static DefaultUIButton CreateButton(MessageWindow window)
    {
        DefaultUIButton accept = window._acceptButton;
        GameObject clone = Object.Instantiate(accept.gameObject, accept.transform.parent, false);
        clone.name = ObjectTurnOffButton;
        clone.transform.SetSiblingIndex(accept.transform.GetSiblingIndex());

        DefaultUIButton button = clone.GetComponent<DefaultUIButton>();
        button.OnClick.RemoveAllListeners();
        for (int i = 0; i < button.OnClick.GetPersistentEventCount(); i++)
        {
            button.OnClick.SetPersistentListenerState(i, UnityEventCallState.Off);
        }

        button.OnClick.AddListener(new Action(Confirm));
        _window = window;

        return button;
    }

    private static void Confirm()
    {
        _turnOffRequested = true;
        _window.Accept();
    }

    private static void ResizeWindow(MessageWindow window, bool visible)
    {
        RectTransform windowRect = window.WindowTransform;
        if (_originalWidth < 0f)
        {
            _originalWidth = windowRect.sizeDelta.x;
        }

        float width = _originalWidth;
        if (visible)
        {
            RectTransform buttonRect = _button.transform.Cast<RectTransform>();
            LayoutRebuilder.ForceRebuildLayoutImmediate(buttonRect);
            float extra = Mathf.Max(LayoutUtility.GetPreferredWidth(buttonRect), buttonRect.rect.width);
            var group = buttonRect.parent.GetComponent<HorizontalOrVerticalLayoutGroup>();
            if (group != null)
            {
                extra += group.spacing;
            }

            width += extra;
        }

        windowRect.sizeDelta = new Vector2(width, windowRect.sizeDelta.y);
        LayoutRebuilder.ForceRebuildLayoutImmediate(windowRect);
        windowRect.SetInCenter();
    }

    private static bool IsGeneratorOnInProfile()
    {
        Il2CppReferenceArray<AreaInfo> areas = ClientAppUtils.GetMainApp()?.GetClientBackEndSession()?.Profile?.Hideout?.Areas;
        return areas != null && areas.Any(a => a.AreaType == EAreaType.Generator && a.Active);
    }

    private static async Task TurnOff()
    {
        IEftSession session = ClientAppUtils.GetMainApp()?.GetClientBackEndSession();
        if (session == null)
        {
            Plugin.Log.LogWarning("No backend session, exiting without turning the generator off");
            return;
        }

        var done = new TaskCompletionSource<bool>();
        // ToggleArea takes no callback of its own and reports to this cached one, so it is swapped only for the call.
        Callback previous = EftClientBackendSession.__c.__9__166_0;
        EftClientBackendSession.__c.__9__166_0 = new Action<IResult>(result => done.TrySetResult(result.Succeed));
        try
        {
            session.ToggleArea(EAreaType.Generator, false);
        }
        finally
        {
            EftClientBackendSession.__c.__9__166_0 = previous;
        }

        Task finished = await Task.WhenAny(done.Task, Task.Delay(ToggleTimeoutMs));
        if (finished != done.Task)
        {
            Plugin.Log.LogWarning("Generator toggle timed out, exiting anyway");
            return;
        }

        if (!done.Task.Result)
        {
            Plugin.Log.LogWarning("Server rejected generator toggle, exiting anyway");
            return;
        }

        AreaInfo area = session.Profile?.Hideout?.Areas?.FirstOrDefault(a => a.AreaType == EAreaType.Generator);
        if (area != null)
        {
            area.Active = false;
        }

        Plugin.Log.LogInfo("Generator turned off");
    }
}
