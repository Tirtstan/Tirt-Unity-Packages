using System.Runtime.InteropServices;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.InputSystem.XInput;

namespace Tirt.InputLayouts
{
    /// <summary>
    /// Raw 11-byte Bluetooth HID report (reportId 1) for the 8BitDo Ultimate 2C Wireless (VID 0x2DC8, PID 0x301B).
    /// Matches the SDL GameControllerDB <c>05000000c82d00001b30000001000000</c> mapping so Unity exposes it as an
    /// <see cref="XInputController"/> / <see cref="Gamepad"/> instead of a generic HID <see cref="Joystick"/>.
    /// </summary>
    [StructLayout(LayoutKind.Explicit, Size = 11)]
    public struct EightBitDoUltimate2CBluetoothState : IInputStateTypeInfo
    {
        public FourCC format => new('H', 'I', 'D');

        [FieldOffset(0)]
        public byte reportId;

        [InputControl(name = "dpad", format = "BIT", layout = "Dpad", sizeInBits = 4, defaultState = 8)]
        [InputControl(
            name = "dpad/up",
            format = "BIT",
            layout = "DiscreteButton",
            parameters = "minValue=7,maxValue=1,nullValue=8,wrapAtValue=7",
            bit = 0,
            sizeInBits = 4,
            defaultState = 8
        )]
        [InputControl(
            name = "dpad/right",
            format = "BIT",
            layout = "DiscreteButton",
            parameters = "minValue=1,maxValue=3",
            bit = 0,
            sizeInBits = 4,
            defaultState = 8
        )]
        [InputControl(
            name = "dpad/down",
            format = "BIT",
            layout = "DiscreteButton",
            parameters = "minValue=3,maxValue=5",
            bit = 0,
            sizeInBits = 4,
            defaultState = 8
        )]
        [InputControl(
            name = "dpad/left",
            format = "BIT",
            layout = "DiscreteButton",
            parameters = "minValue=5,maxValue=7",
            bit = 0,
            sizeInBits = 4,
            defaultState = 8
        )]
        [FieldOffset(1)]
        public byte dpad;

        [InputControl(name = "leftStick", layout = "Stick", format = "VC2B")]
        [InputControl(
            name = "leftStick/x",
            offset = 0,
            format = "BYTE",
            defaultState = 128,
            parameters = "normalize,normalizeMin=0,normalizeMax=1,normalizeZero=0.5"
        )]
        [InputControl(
            name = "leftStick/left",
            offset = 0,
            format = "BYTE",
            defaultState = 128,
            parameters = "normalize,normalizeMin=0,normalizeMax=1,normalizeZero=0.5,clamp=1,clampMin=0,clampMax=0.5,invert"
        )]
        [InputControl(
            name = "leftStick/right",
            offset = 0,
            format = "BYTE",
            defaultState = 128,
            parameters = "normalize,normalizeMin=0,normalizeMax=1,normalizeZero=0.5,clamp=1,clampMin=0.5,clampMax=1"
        )]
        [InputControl(
            name = "leftStick/y",
            offset = 1,
            format = "BYTE",
            defaultState = 128,
            parameters = "invert,normalize,normalizeMin=0,normalizeMax=1,normalizeZero=0.5"
        )]
        [InputControl(
            name = "leftStick/up",
            offset = 1,
            format = "BYTE",
            defaultState = 128,
            parameters = "normalize,normalizeMin=0,normalizeMax=1,normalizeZero=0.5,clamp=1,clampMin=0,clampMax=0.5,invert"
        )]
        [InputControl(
            name = "leftStick/down",
            offset = 1,
            format = "BYTE",
            defaultState = 128,
            parameters = "normalize,normalizeMin=0,normalizeMax=1,normalizeZero=0.5,clamp=1,clampMin=0.5,clampMax=1"
        )]
        [FieldOffset(2)]
        public byte leftStickX;

        [FieldOffset(3)]
        public byte leftStickY;

        [InputControl(name = "rightStick", layout = "Stick", format = "VC2B")]
        [InputControl(
            name = "rightStick/x",
            offset = 0,
            format = "BYTE",
            defaultState = 128,
            parameters = "normalize,normalizeMin=0,normalizeMax=1,normalizeZero=0.5"
        )]
        [InputControl(
            name = "rightStick/left",
            offset = 0,
            format = "BYTE",
            defaultState = 128,
            parameters = "normalize,normalizeMin=0,normalizeMax=1,normalizeZero=0.5,clamp=1,clampMin=0,clampMax=0.5,invert"
        )]
        [InputControl(
            name = "rightStick/right",
            offset = 0,
            format = "BYTE",
            defaultState = 128,
            parameters = "normalize,normalizeMin=0,normalizeMax=1,normalizeZero=0.5,clamp=1,clampMin=0.5,clampMax=1"
        )]
        [InputControl(
            name = "rightStick/y",
            offset = 1,
            format = "BYTE",
            defaultState = 128,
            parameters = "invert,normalize,normalizeMin=0,normalizeMax=1,normalizeZero=0.5"
        )]
        [InputControl(
            name = "rightStick/up",
            offset = 1,
            format = "BYTE",
            defaultState = 128,
            parameters = "normalize,normalizeMin=0,normalizeMax=1,normalizeZero=0.5,clamp=1,clampMin=0,clampMax=0.5,invert"
        )]
        [InputControl(
            name = "rightStick/down",
            offset = 1,
            format = "BYTE",
            defaultState = 128,
            parameters = "normalize,normalizeMin=0,normalizeMax=1,normalizeZero=0.5,clamp=1,clampMin=0.5,clampMax=1"
        )]
        [FieldOffset(4)]
        public byte rightStickX;

        [FieldOffset(5)]
        public byte rightStickY;

        [InputControl(name = "rightTrigger", format = "BYTE", defaultState = 0)]
        [FieldOffset(6)]
        public byte rightTrigger;

        [InputControl(name = "leftTrigger", format = "BYTE", defaultState = 0)]
        [FieldOffset(7)]
        public byte leftTrigger;

        [InputControl(name = "buttonSouth", bit = 0, displayName = "A")]
        [InputControl(name = "buttonEast", bit = 1, displayName = "B")]
        [InputControl(name = "buttonWest", bit = 3, displayName = "X")]
        [InputControl(name = "buttonNorth", bit = 4, displayName = "Y")]
        [InputControl(name = "leftShoulder", bit = 6, displayName = "LB")]
        [InputControl(name = "rightShoulder", bit = 7, displayName = "RB")]
        [FieldOffset(8)]
        public byte buttons1;

        [InputControl(name = "select", bit = 2, displayName = "View")]
        [InputControl(name = "start", bit = 3, displayName = "Menu")]
        [InputControl(name = "leftStickPress", bit = 5)]
        [InputControl(name = "rightStickPress", bit = 6)]
        [FieldOffset(9)]
        public byte buttons2;

        [FieldOffset(10)]
        public byte battery;
    }

    /// <summary>
    /// Unity Input System <see cref="XInputController"/> layout for the 8BitDo Ultimate 2C Wireless in Bluetooth BLE
    /// mode (<c>VID 0x2DC8</c>, <c>PID 0x301B</c>).
    /// </summary>
    [InputControlLayout(
        stateType = typeof(EightBitDoUltimate2CBluetoothState),
        displayName = "8BitDo Ultimate 2C Wireless (Bluetooth)"
    )]
    [NoAutoStaticsCleanup]
    public sealed class EightBitDoUltimate2CBluetoothHID : XInputController
    {
        private const int EightBitDoVendorId = 0x2DC8;
        private const int Ultimate2CBluetoothProductId = 0x301B;

        private static bool registered;

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#else
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#endif
        private static void RegisterLayout()
        {
            if (registered)
                return;

            registered = true;
            InputSystem.RegisterLayout<EightBitDoUltimate2CBluetoothHID>(
                matches: new InputDeviceMatcher()
                    .WithInterface("HID")
                    .WithCapability("vendorId", EightBitDoVendorId)
                    .WithCapability("productId", Ultimate2CBluetoothProductId)
            );
        }
    }
}
