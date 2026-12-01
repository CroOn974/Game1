using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Greffe.Core
{
    /// <summary>
    /// Lecture des commandes, compatible avec les DEUX systèmes d'Unity :
    ///  - le nouvel « Input System » (actif par défaut dans les projets Unity 6) ;
    ///  - l'ancien « Input Manager » (si Active Input Handling = Input Manager (Old)).
    /// Clavier/souris : ZQSD / WASD / flèches, souris pour viser, clic gauche = attaque,
    ///                  clic droit / Espace maintenu = bullet-time, relâché = éjection-greffe.
    /// Manette (nouvel Input System uniquement) : stick gauche = bouger, stick droit = viser,
    ///                  RT / RB = attaque, LT / A / LB = éjection, Start = pause.
    /// Avec le nouvel Input System, les touches sont PHYSIQUES : ZQSD (AZERTY) == WASD (QWERTY).
    /// </summary>
    public static class GreffeInput
    {
        /// <summary>Vrai si la dernière action vient de la manette (la visée suit alors le stick droit).</summary>
        public static bool UsingGamepad { get; private set; }

        private static Vector2 _lastMousePosition;

        /// <summary>Déplacement (x = droite, y = haut de l'écran), longueur ≤ 1.</summary>
        public static Vector2 Move()
        {
            Vector2 v = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            Keyboard k = Keyboard.current;
            if (k != null)
            {
                if (k.wKey.isPressed || k.upArrowKey.isPressed) v.y += 1f;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) v.y -= 1f;
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x -= 1f;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1f;
                if (v != Vector2.zero) UsingGamepad = false;
            }
            Gamepad g = Gamepad.current;
            if (g != null)
            {
                Vector2 stick = g.leftStick.ReadValue();
                if (stick.sqrMagnitude > 0.05f)
                {
                    v += stick;
                    UsingGamepad = true;
                }
            }
#else
            // Ancien Input Manager : KeyCode dépend de la disposition, on accepte donc ZQSD ET WASD.
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.Z) || Input.GetKey(KeyCode.UpArrow)) v.y += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v.y -= 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.LeftArrow)) v.x -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) v.x += 1f;
#endif
            return Vector2.ClampMagnitude(v, 1f);
        }

        /// <summary>Position de la souris en pixels écran (origine en bas à gauche, comme Input.mousePosition).</summary>
        public static Vector2 MouseScreenPosition()
        {
            Vector2 pos;
#if ENABLE_INPUT_SYSTEM
            Mouse m = Mouse.current;
            pos = m != null ? m.position.ReadValue() : _lastMousePosition;
#else
            pos = Input.mousePosition;
#endif
            if ((pos - _lastMousePosition).sqrMagnitude > 4f) UsingGamepad = false;
            _lastMousePosition = pos;
            return pos;
        }

        /// <summary>Direction de visée à la manette (stick droit, sinon stick gauche). Vector2.zero si aucune.</summary>
        public static Vector2 GamepadAim()
        {
#if ENABLE_INPUT_SYSTEM
            Gamepad g = Gamepad.current;
            if (g == null) return Vector2.zero;
            Vector2 right = g.rightStick.ReadValue();
            if (right.sqrMagnitude > 0.12f)
            {
                UsingGamepad = true;
                return right.normalized;
            }
            Vector2 left = g.leftStick.ReadValue();
            if (left.sqrMagnitude > 0.05f) return left.normalized;
#endif
            return Vector2.zero;
        }

        public static bool AttackHeld()
        {
#if ENABLE_INPUT_SYSTEM
            Mouse m = Mouse.current;
            if (m != null && m.leftButton.isPressed) { UsingGamepad = false; return true; }
            Gamepad g = Gamepad.current;
            if (g != null && (g.rightTrigger.isPressed || g.rightShoulder.isPressed)) { UsingGamepad = true; return true; }
            return false;
#else
            return Input.GetMouseButton(0);
#endif
        }

        /// <summary>Début du geste d'éjection (cette image-ci).</summary>
        public static bool RipPressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard k = Keyboard.current;
            Mouse m = Mouse.current;
            Gamepad g = Gamepad.current;
            if ((k != null && k.spaceKey.wasPressedThisFrame) || (m != null && m.rightButton.wasPressedThisFrame))
            {
                UsingGamepad = false;
                return true;
            }
            if (g != null && (g.leftTrigger.wasPressedThisFrame || g.buttonSouth.wasPressedThisFrame || g.leftShoulder.wasPressedThisFrame))
            {
                UsingGamepad = true;
                return true;
            }
            return false;
#else
            return Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(1);
#endif
        }

        /// <summary>Le bouton d'éjection est-il toujours maintenu ? (relâcher = lancer le saut)</summary>
        public static bool RipHeld()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard k = Keyboard.current;
            Mouse m = Mouse.current;
            Gamepad g = Gamepad.current;
            return (k != null && k.spaceKey.isPressed)
                || (m != null && m.rightButton.isPressed)
                || (g != null && (g.leftTrigger.isPressed || g.buttonSouth.isPressed || g.leftShoulder.isPressed));
#else
            return Input.GetKey(KeyCode.Space) || Input.GetMouseButton(1);
#endif
        }

        public static bool PausePressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            return (k != null && (k.pKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame))
                || (g != null && g.startButton.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        /// <summary>R : relance (n'est accepté qu'en pause ou après la mort — R est voisin de Z en AZERTY).</summary>
        public static bool RestartPressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard k = Keyboard.current;
            return k != null && k.rKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.R);
#endif
        }

        /// <summary>Entrée / Start / A : valider (écran de fin de partie).</summary>
        public static bool ConfirmPressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            return (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame))
                || (g != null && (g.startButton.wasPressedThisFrame || g.buttonSouth.wasPressedThisFrame));
#else
            return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
        }
    }
}
