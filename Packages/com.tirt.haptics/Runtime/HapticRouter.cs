using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Haptics;

namespace Tirt.Haptics
{
    /// <summary>
    /// Generic multi-route haptic controller managing per-route <see cref="HapticMixer"/> instances, motor activation
    /// floor lifting, global intensity scaling, and pause-time UI-only muting.
    /// </summary>
    public sealed class HapticRouter
    {
        private sealed class Route
        {
            public readonly int Id;
            public readonly HapticMixer Mixer = new();
            public readonly List<IHapticOutput> Outputs = new();
            public bool HadNonZeroOutput;

            public Route(int id) => Id = id;
        }

        private readonly Dictionary<int, Route> routes = new();

        public float GlobalIntensity { get; set; } = 1f;
        public float MaximumOutput { get; set; } = 1f;
        public float MotorActivationFloor { get; set; } = 0.12f;

        public void BindOutputs(int routeId, IEnumerable<IHapticOutput> outputs)
        {
            Route route = GetOrCreateRoute(routeId);
            ResetOutputs(route);
            route.Outputs.Clear();
            if (outputs != null)
                route.Outputs.AddRange(outputs);
        }

        public void BindGamepad(int routeId, Gamepad gamepad)
        {
            if (gamepad is IDualMotorRumble rumble)
                BindOutputs(routeId, new IHapticOutput[] { new DualMotorHapticOutput(gamepad, rumble) });
            else
                BindOutputs(routeId, null);
        }

        public void RemoveRoute(int routeId)
        {
            if (!routes.TryGetValue(routeId, out Route route))
                return;

            route.Mixer.StopAll();
            ResetOutputs(route);
            routes.Remove(routeId);
        }

        public HapticHandle Play(int routeId, IHapticProfile profile, float strength = 1f, float? now = null)
        {
            if (profile == null || GlobalIntensity <= 0f)
                return HapticHandle.Invalid;

            Route route = GetOrCreateRoute(routeId);
            int effectId = route.Mixer.Add(profile, strength, now ?? Time.unscaledTime);
            return effectId >= 0 ? new HapticHandle(routeId, effectId) : HapticHandle.Invalid;
        }

        public HapticHandle StartContinuous(int routeId, IHapticProfile profile, float strength = 1f, float? now = null)
        {
            if (profile == null || GlobalIntensity <= 0f)
                return HapticHandle.Invalid;

            Route route = GetOrCreateRoute(routeId);
            int effectId = route.Mixer.StartContinuous(profile, strength, now ?? Time.unscaledTime);
            return effectId >= 0 ? new HapticHandle(routeId, effectId) : HapticHandle.Invalid;
        }

        public bool UpdateContinuous(HapticHandle handle, float strength) =>
            handle.IsValid
            && routes.TryGetValue(handle.RouteId, out Route route)
            && route.Mixer.UpdateContinuous(handle.EffectId, strength);

        public bool Stop(HapticHandle handle, float? now = null) =>
            handle.IsValid
            && routes.TryGetValue(handle.RouteId, out Route route)
            && route.Mixer.Stop(handle.EffectId, now ?? Time.unscaledTime);

        public void StopAll()
        {
            foreach (Route route in routes.Values)
            {
                route.Mixer.StopAll();
                ResetOutputs(route);
            }
        }

        public void Tick(float now, bool uiOnly = false)
        {
            float scale = Mathf.Clamp01(GlobalIntensity) * Mathf.Clamp01(MaximumOutput);
            foreach (Route route in routes.Values)
            {
                Vector2 raw = scale > 0f ? route.Mixer.Evaluate(now, uiOnly) : Vector2.zero;
                float low = LiftMotor(raw.x * scale, MotorActivationFloor);
                float high = LiftMotor(raw.y * scale, MotorActivationFloor);

                bool isNonZero = low > 0.001f || high > 0.001f;
                if (!isNonZero && !route.HadNonZeroOutput)
                    continue;

                route.HadNonZeroOutput = isNonZero;
                for (int i = 0; i < route.Outputs.Count; i++)
                {
                    if (isNonZero)
                        route.Outputs[i].SetMotorSpeeds(low, high);
                    else
                        route.Outputs[i].Reset();
                }
            }
        }

        public static float LiftMotor(float level, float activationFloor)
        {
            if (level <= 0.001f)
                return 0f;

            float floor = Mathf.Clamp(activationFloor, 0f, 0.4f);
            return Mathf.Clamp01(Mathf.Lerp(floor, 1f, Mathf.Clamp01(level)));
        }

        private Route GetOrCreateRoute(int routeId)
        {
            if (!routes.TryGetValue(routeId, out Route route))
            {
                route = new Route(routeId);
                routes.Add(routeId, route);
            }

            return route;
        }

        private static void ResetOutputs(Route route)
        {
            route.HadNonZeroOutput = false;
            for (int i = 0; i < route.Outputs.Count; i++)
                route.Outputs[i].Reset();
        }
    }
}
