#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.XInput;

namespace Tirt.InputLayouts
{
    /// <summary>
    /// Matches macOS 14-byte Xbox 360 HID reports exposed as <c>Microsoft GamePad-*</c> (<c>VID 0x045E</c>,
    /// <c>PID 0x028E</c>, <c>inputReportSize 14</c>) — for example wired XInput controllers (including the 8BitDo
    /// Ultimate 2C Wireless over USB) routed through a macOS Xbox 360 virtual HID bridge — onto Unity's built-in
    /// <see cref="XboxGamepadMacOS"/> (<see cref="XInputController"/>) layout.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class MacOSVirtualXbox360Matcher
    {
        private const int MicrosoftVendorId = 0x045E;
        private const int Xbox360ControllerProductId = 0x028E;
        private const int Xbox360ReportSizeBytes = 14;

        private static bool registered;

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#else
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#endif
        private static void RegisterMatcher()
        {
            if (registered)
                return;

            registered = true;
            InputSystem.RegisterLayoutMatcher<XboxGamepadMacOS>(
                new InputDeviceMatcher()
                    .WithInterface("HID")
                    .WithManufacturer("Microsoft")
                    .WithProduct("GamePad-.*")
                    .WithCapability("vendorId", MicrosoftVendorId)
                    .WithCapability("productId", Xbox360ControllerProductId)
                    .WithCapability("inputReportSize", Xbox360ReportSizeBytes)
            );
        }
    }
}
#endif
