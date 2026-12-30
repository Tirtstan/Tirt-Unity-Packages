using Unity.Cinemachine;
using UnityEngine;

namespace Tirt.ScreenShake
{
    /// <summary>
    /// Fires its impulse source with a random direction and/or force through <see cref="ScreenShakeCinemachine"/>.
    /// </summary>
    [RequireComponent(typeof(CinemachineImpulseSource))]
    public class ImpulseSourceForceRandom : MonoBehaviour
    {
        [Header("Mix")]
        [SerializeField]
        [Tooltip("Which screen-shake mix channel this impulse plays on.")]
        private ScreenShakeChannel channel = ScreenShakeChannel.Presentation;

        [Header("Configs")]
        [SerializeField]
        private bool randomizeDirection = true;

        [SerializeField]
        private Vector3 direction = Vector3.forward;

        [SerializeField]
        private bool randomizeForce = true;

        [SerializeField]
        [Tooltip("Force to apply to the impulse source. If randomizeForce is true, this is the maximum force.")]
        [Min(0f)]
        private float force = 1f;

        [SerializeField]
        [Tooltip("Duration of the impulse.")]
        [Range(0f, 3f)]
        private float duration = 0.2f;

        private CinemachineImpulseSource impulseSource;

        private void Awake() => impulseSource = GetComponent<CinemachineImpulseSource>();

        public void GenerateImpulse()
        {
            Vector3 resolvedDir = direction;
            if (randomizeDirection)
            {
                resolvedDir = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f));
                resolvedDir.Normalize();
            }

            float resolvedForce = randomizeForce ? Random.Range(0f, force) : force;
            ScreenShakeCinemachine.Play(channel, impulseSource, resolvedDir * resolvedForce, duration);
        }
    }
}
