using System;
using UnityEngine;

namespace Greffe.Core
{
    /// <summary>
    /// Bus de « juice » : n'importe quel script demande une secousse d'écran ou un texte flottant
    /// sans connaître la caméra ni le HUD.
    ///  - GreffeCameraRig lit et amortit Trauma (secousse ∝ trauma², comme dans le prototype) ;
    ///  - GreffeHUD s'abonne à PopupRequested pour afficher les textes flottants (« GREFFE ! », « HORS LIGNE »...).
    /// </summary>
    public static class GreffeFeedback
    {
        public static float Trauma { get; private set; }
        private static int _lastDecayFrame = -1;

        /// <summary>(texte, position monde, couleur)</summary>
        public static event Action<string, Vector3, Color> PopupRequested;

        public static void Shake(float amount)
        {
            Trauma = Mathf.Clamp01(Trauma + amount);
        }

        /// <summary>Amortit la secousse (appelé par GreffeGameManager et GreffeCameraRig : une seule fois par image).</summary>
        public static void Decay(float unscaledDeltaTime, float perSecond = 1.6f)
        {
            int frame = Time.frameCount;
            if (frame == _lastDecayFrame) return;
            _lastDecayFrame = frame;
            Trauma = Mathf.Max(0f, Trauma - perSecond * unscaledDeltaTime);
        }

        public static void Popup(string text, Vector3 worldPosition, Color color)
        {
            PopupRequested?.Invoke(text, worldPosition, color);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Trauma = 0f;
            _lastDecayFrame = -1;
            PopupRequested = null;
        }
    }
}
