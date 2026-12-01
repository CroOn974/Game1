using UnityEngine;

namespace Greffe.Core
{
    /// <summary>
    /// SEUL endroit du projet qui écrit Time.timeScale.
    /// Priorités : pause (0) > arrêt sur image « hit-stop » (quasi 0) > bullet-time > vitesse normale.
    /// Évite que plusieurs scripts se disputent la vitesse du temps (bug classique des jeux à ralenti).
    /// </summary>
    public static class GreffeTime
    {
        private const float BaseFixedDelta = 0.02f;
        private const float HitStopScale = 0.02f;

        public static bool Paused { get; private set; }
        public static float BulletScale { get; private set; } = 1f;
        public static bool InHitStop => _hitStopTimer > 0f;

        private static float _hitStopTimer;
        private static int _lastTickFrame = -1;

        public static void SetPaused(bool paused)
        {
            Paused = paused;
            Apply();
        }

        public static void SetBulletTime(float scale)
        {
            BulletScale = Mathf.Clamp(scale, 0.01f, 1f);
            Apply();
        }

        public static void ClearBulletTime()
        {
            BulletScale = 1f;
            Apply();
        }

        /// <summary>Gèle brièvement l'action (impact d'une greffe, d'une explosion...).</summary>
        public static void HitStop(float seconds)
        {
            _hitStopTimer = Mathf.Max(_hitStopTimer, seconds);
            Apply();
        }

        /// <summary>
        /// Fait avancer le hit-stop (temps réel). Appelé par GreffeGameManager ET par ParasiteCore :
        /// seul le premier appel de chaque image compte, la scène fonctionne donc même sans GreffeGameManager.
        /// </summary>
        public static void Tick(float unscaledDeltaTime)
        {
            int frame = Time.frameCount;
            if (frame == _lastTickFrame) return;
            _lastTickFrame = frame;
            if (_hitStopTimer <= 0f) return;
            if (!Paused) _hitStopTimer -= unscaledDeltaTime;
            if (_hitStopTimer <= 0f)
            {
                _hitStopTimer = 0f;
                Apply();
            }
        }

        public static void ResetAll()
        {
            Paused = false;
            BulletScale = 1f;
            _hitStopTimer = 0f;
            Apply();
        }

        private static void Apply()
        {
            float scale = Paused ? 0f : (_hitStopTimer > 0f ? HitStopScale : BulletScale);
            Time.timeScale = scale;
            if (scale > 0f) Time.fixedDeltaTime = BaseFixedDelta * scale;
        }

        // Remise à zéro même si le « Domain Reload » est désactivé (Enter Play Mode Options).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Paused = false;
            BulletScale = 1f;
            _hitStopTimer = 0f;
            _lastTickFrame = -1;
        }
    }
}
