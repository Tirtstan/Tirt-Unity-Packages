using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Haptics;

namespace Tirt.Haptics
{
    public interface IHapticOutput
    {
        bool IsValid { get; }
        void SetMotorSpeeds(float lowFrequency, float highFrequency);
        void Reset();
    }

    public sealed class DualMotorHapticOutput : IHapticOutput
    {
        private readonly IDualMotorRumble rumble;
        private readonly InputDevice device;

        public DualMotorHapticOutput(InputDevice device, IDualMotorRumble rumble)
        {
            this.device = device;
            this.rumble = rumble;
        }

        public bool IsValid => device != null && device.enabled && rumble != null;

        public void SetMotorSpeeds(float lowFrequency, float highFrequency)
        {
            if (!IsValid)
                return;

            rumble.SetMotorSpeeds(lowFrequency, highFrequency);
        }

        public void Reset()
        {
            if (rumble != null)
                rumble.ResetHaptics();
        }
    }
}
