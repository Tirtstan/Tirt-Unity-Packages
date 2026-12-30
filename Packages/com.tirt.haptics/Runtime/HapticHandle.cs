using System;

namespace Tirt.Haptics
{
    public readonly struct HapticHandle : IEquatable<HapticHandle>
    {
        public readonly int RouteId;
        public readonly int EffectId;

        public HapticHandle(int routeId, int effectId)
        {
            RouteId = routeId;
            EffectId = effectId;
        }

        public bool IsValid => RouteId >= 0 && EffectId >= 0;

        public bool Equals(HapticHandle other) => RouteId == other.RouteId && EffectId == other.EffectId;

        public override bool Equals(object obj) => obj is HapticHandle other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(RouteId, EffectId);

        public static bool operator ==(HapticHandle left, HapticHandle right) => left.Equals(right);

        public static bool operator !=(HapticHandle left, HapticHandle right) => !left.Equals(right);

        public static HapticHandle Invalid => new(-1, -1);
    }
}
