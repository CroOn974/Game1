using UnityEngine;
using Greffe.Hosts;

namespace Greffe.Core
{
    /// <summary>
    /// Caméra isométrique / plongeante du prototype, sans dépendance externe (remplaçable par Cinemachine plus tard) :
    ///  - suit le Parasite (son châssis, ou le Cœur à nu) avec un amorti exponentiel ;
    ///  - anticipe vers la direction de visée pendant le bullet-time, et vers l'avant du châssis sinon ;
    ///  - secousse procédurale (Perlin) proportionnelle à trauma² (GreffeFeedback) ;
    ///  - se déplace en temps RÉEL : le bullet-time ralentit le monde, pas la caméra ;
    ///  - reste dans les limites de l'arène.
    /// À placer sur la caméra principale.
    /// </summary>
    [DefaultExecutionOrder(200)]
    [DisallowMultipleComponent]
    public class GreffeCameraRig : MonoBehaviour
    {
        [Tooltip("Cible imposée (sinon : le Parasite).")]
        public Transform overrideTarget;

        [Header("Cadrage")]
        [Range(30f, 89f)] public float pitch = 55f;
        public float yaw = 0f;
        public float distance = 27f;
        [Tooltip("Plus la valeur est haute, plus la caméra colle à la cible.")]
        public float followSharpness = 9f;

        [Header("Anticipation (m)")]
        public float moveLookAhead = 1.6f;
        public float aimLookAhead = 3.5f;
        public float flightLookAhead = 2.5f;

        [Header("Secousse")]
        public float maxShakeOffset = 0.55f;
        public float maxShakeRoll = 2.2f;
        public float shakeFrequency = 22f;

        [Header("Limites")]
        public bool clampToArena = true;
        [Tooltip("Marge laissée entre le centre de l'écran et les murs (m).")]
        public Vector2 arenaMargin = new Vector2(12f, 7f);

        private Vector3 _focus;
        private bool _initialized;

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            GreffeFeedback.Decay(Time.unscaledDeltaTime); // sans effet si GreffeGameManager l'a déjà fait cette image
            Vector3 desired = ComputeFocus();
            if (!_initialized)
            {
                _focus = desired;
                _initialized = true;
            }
            if (!GreffeTime.Paused) _focus = Vector3.Lerp(_focus, desired, 1f - Mathf.Exp(-followSharpness * dt));

            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 position = _focus - rotation * Vector3.forward * distance;

            float trauma = GreffeFeedback.Trauma;
            float shake = trauma * trauma;
            if (shake > 0.0001f && !GreffeTime.Paused)
            {
                float t = Time.unscaledTime * shakeFrequency;
                float x = (Mathf.PerlinNoise(t, 0.31f) - 0.5f) * 2f;
                float y = (Mathf.PerlinNoise(0.73f, t) - 0.5f) * 2f;
                float roll = (Mathf.PerlinNoise(t, t * 0.5f) - 0.5f) * 2f;
                position += rotation * new Vector3(x, y, 0f) * (maxShakeOffset * shake);
                rotation *= Quaternion.Euler(0f, 0f, roll * maxShakeRoll * shake);
            }
            transform.SetPositionAndRotation(position, rotation);
        }

        /// <summary>Recentre instantanément (après un rechargement, une téléportation...).</summary>
        public void SnapToTarget()
        {
            _focus = ComputeFocus();
            _initialized = true;
        }

        private Vector3 ComputeFocus()
        {
            Vector3 p = Vector3.zero;
            ParasiteCore core = ParasiteCore.Instance;
            if (overrideTarget != null)
            {
                p = overrideTarget.position;
            }
            else if (core != null)
            {
                p = core.CurrentWorldPosition;
                if (!core.IsDead)
                {
                    if (core.IsAiming) p += core.AimDirection * aimLookAhead;
                    else if (core.IsAirborne) p += core.transform.forward * flightLookAhead;
                    else if (core.IsInsideHost) p += FlatForward(core.CurrentHost.transform) * moveLookAhead;
                }
            }

            GreffeGameManager gm = GreffeGameManager.Instance;
            if (clampToArena && gm != null)
            {
                float hx = Mathf.Max(0f, gm.arenaHalfExtents.x - arenaMargin.x);
                float hz = Mathf.Max(0f, gm.arenaHalfExtents.y - arenaMargin.y);
                p.x = Mathf.Clamp(p.x, gm.arenaCenter.x - hx, gm.arenaCenter.x + hx);
                p.z = Mathf.Clamp(p.z, gm.arenaCenter.z - hz, gm.arenaCenter.z + hz);
            }
            p.y = 0f;
            return p;
        }

        private static Vector3 FlatForward(Transform t)
        {
            Vector3 f = t.forward;
            f.y = 0f;
            return f.sqrMagnitude > 0.0001f ? f.normalized : Vector3.zero;
        }
    }
}
