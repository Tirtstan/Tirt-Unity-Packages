using Unity.Cinemachine;
using UnityEngine;

namespace Tirt.ScreenShake
{
    /// <summary>
    /// UnityEvent-friendly bridge component for <see cref="CinemachineImpulseSource"/> routed through
    /// <see cref="ScreenShakeCinemachine"/> and <see cref="ScreenShakeMixer"/>.
    /// </summary>
    [RequireComponent(typeof(CinemachineImpulseSource))]
    public class CinemachineImpulseTrigger : MonoBehaviour
    {
        public enum ImpulseDirectionMode
        {
            ImpulseSourceDefault,
            Fixed,
            Random3D,
            Random2D_XY,
            Random2D_XZ,
        }

        [Header("Impulse Source Reference")]
        [SerializeField]
        private CinemachineImpulseSource impulseSource;

        [Header("Mix")]
        [SerializeField]
        [Tooltip("Which screen-shake mix channel these impulses play on.")]
        private ScreenShakeChannel channel = ScreenShakeChannel.Presentation;

        [Header("Default Force Settings")]
        [SerializeField]
        [Tooltip("Default force applied when calling parameterless GenerateImpulse().")]
        [Min(0f)]
        private float defaultForce = 1f;

        [SerializeField]
        [Tooltip("Default min (X) and max (Y) force range used when calling GenerateRandomImpulse().")]
        private Vector2 defaultForceRange = new(0.5f, 1.5f);

        [Header("Direction Settings")]
        [SerializeField]
        [Tooltip("How impulse direction is resolved when generating directional impulses.")]
        private ImpulseDirectionMode directionMode = ImpulseDirectionMode.ImpulseSourceDefault;

        [SerializeField]
        [Tooltip("Fixed direction vector used when directionMode is set to Fixed.")]
        private Vector3 defaultDirection = Vector3.forward;

        [Header("Duration Override (Optional)")]
        [SerializeField]
        [Tooltip("Whether to override the impulse definition duration on trigger.")]
        private bool overrideDuration;

        [SerializeField]
        [Tooltip("Duration in seconds for the impulse.")]
        [Range(0.01f, 5f)]
        private float customDuration = 0.2f;

        private void Reset()
        {
            if (impulseSource == null)
                impulseSource = GetComponent<CinemachineImpulseSource>();
        }

        private void Awake()
        {
            if (!EnsureImpulseSource())
                enabled = false;
        }

        public void GenerateImpulse() => GenerateImpulseWithForce(defaultForce);

        public void GenerateRandomImpulse()
        {
            float min = Mathf.Min(defaultForceRange.x, defaultForceRange.y);
            float max = Mathf.Max(defaultForceRange.x, defaultForceRange.y);
            GenerateImpulseWithForce(Random.Range(min, max));
        }

        public void GenerateImpulse(float force) => GenerateImpulseWithForce(force);

        public void GenerateImpulseWithForce(float force)
        {
            if (!EnsureImpulseSource())
                return;

            Vector3 direction =
                directionMode == ImpulseDirectionMode.ImpulseSourceDefault
                    ? impulseSource.DefaultVelocity
                    : ResolveDirection();
            Play(direction * force);
        }

        public void GenerateImpulseWithRandomForce(float maxForce) =>
            GenerateImpulseWithForce(Random.Range(0f, Mathf.Max(0f, maxForce)));

        public void GenerateImpulseWithForceRange(Vector2 minMaxRange)
        {
            float min = Mathf.Min(minMaxRange.x, minMaxRange.y);
            float max = Mathf.Max(minMaxRange.x, minMaxRange.y);
            GenerateImpulseWithForce(Random.Range(min, max));
        }

        public void GenerateImpulseRandomRange(Vector2 minMaxRange) => GenerateImpulseWithForceRange(minMaxRange);

        public void GenerateImpulse2D(Vector2 directionAndForce)
        {
            if (!EnsureImpulseSource())
                return;

            Play(new Vector3(directionAndForce.x, directionAndForce.y, 0f));
        }

        public void GenerateImpulseDirection2D(Vector2 direction) =>
            GenerateImpulseDirection(new Vector3(direction.x, direction.y, 0f).normalized);

        public void GenerateImpulseDirection(Vector3 direction)
        {
            if (!EnsureImpulseSource())
                return;

            Vector3 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            Play(dir * defaultForce);
        }

        public void GenerateImpulseWithVelocity(Vector3 velocity)
        {
            if (!EnsureImpulseSource())
                return;

            Play(velocity);
        }

        public void GenerateImpulseBetween(float minForce, float maxForce)
        {
            float min = Mathf.Min(minForce, maxForce);
            float max = Mathf.Max(minForce, maxForce);
            GenerateImpulseWithForce(Random.Range(min, max));
        }

        private Vector3 ResolveDirection() =>
            directionMode switch
            {
                ImpulseDirectionMode.Fixed => defaultDirection.sqrMagnitude > 0.0001f
                    ? defaultDirection.normalized
                    : Vector3.forward,
                ImpulseDirectionMode.Random3D => Random.onUnitSphere,
                ImpulseDirectionMode.Random2D_XY => GetRandomUnitCircleXY(),
                ImpulseDirectionMode.Random2D_XZ => GetRandomUnitCircleXZ(),
                _ => Vector3.forward,
            };

        private static Vector3 GetRandomUnitCircleXY()
        {
            Vector2 circle = Random.insideUnitCircle.normalized;
            if (circle.sqrMagnitude < 0.0001f)
                circle = Vector2.up;
            return new Vector3(circle.x, circle.y, 0f);
        }

        private static Vector3 GetRandomUnitCircleXZ()
        {
            Vector2 circle = Random.insideUnitCircle.normalized;
            if (circle.sqrMagnitude < 0.0001f)
                circle = Vector2.up;
            return new Vector3(circle.x, 0f, circle.y);
        }

        private void Play(Vector3 velocity)
        {
            if (overrideDuration)
                ScreenShakeCinemachine.Play(channel, impulseSource, velocity, customDuration);
            else
                ScreenShakeCinemachine.Play(channel, impulseSource, velocity);
        }

        private bool EnsureImpulseSource()
        {
            if (impulseSource != null)
                return true;

            Debug.LogError(
                $"{name} ({nameof(CinemachineImpulseTrigger)}) expected {nameof(impulseSource)} to be assigned in the Inspector; actual: null.",
                this
            );
            return false;
        }
    }
}
