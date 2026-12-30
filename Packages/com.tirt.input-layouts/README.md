# Tirt Input Layouts (`com.tirt.input-layouts`)

Drop-in Unity Input System controller layouts for gamepads that Unity doesn't automatically map as `<Gamepad>` on macOS.

## Why Use It

Some popular third-party controllers connect on macOS as generic HID joysticks instead of gamepads — which breaks `<Gamepad>` Input Actions, automatic control-scheme switching, and Xbox button prompts. Installing this package registers the missing layouts automatically at startup with **zero references in your game code** (you can remove it anytime).

### Included Layouts

- **8BitDo Ultimate 2C Wireless (Bluetooth BLE)** — `VID 0x2DC8`, `PID 0x301B` (`EightBitDoUltimate2CBluetoothHID : XInputController`). Maps D-pad, both sticks, analog triggers, `A`/`B`/`X`/`Y`, `LB`/`RB`, `L3`/`R3`, `View`, and `Menu`.
- **Wired / Virtual Xbox 360 HID on macOS** — `Microsoft GamePad-*` (`VID 0x045E`, `PID 0x028E`, 14-byte HID report, used by wired XInput controllers routed through macOS Xbox 360 HID bridges). Maps onto Unity's built-in `XboxGamepadMacOS` layout.

**Skip it if:** You aren't targeting macOS with gamepad support, or your target controllers are already recognized natively.

## Install

Add to `Packages/manifest.json` (requires `com.unity.inputsystem`):

```json
"com.tirt.input-layouts": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.input-layouts#input-layouts-v1.0.1"
```

## Usage

No setup required — layouts register automatically on Editor load and before the first scene loads in player builds.

## License

[MIT](LICENSE.md) © Tirt
