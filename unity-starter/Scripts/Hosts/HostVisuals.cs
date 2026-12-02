using System.Collections.Generic;
using UnityEngine;
using Greffe.Core;
using Greffe.Combat;

namespace Greffe.Hosts
{
    /// <summary>
    /// Lisibilité visuelle d'un châssis greybox (couleurs pilotées par l'état de HostVessel, sans aucun asset) :
    ///  - flash blanc à l'impact, éclat doré quand le bouclier frontal bloque ;
    ///  - teinte orange avec la chaleur, clignotement de plus en plus rapide pendant la surcharge (bombe) ;
    ///  - bleu glacier quand il est gelé, gris sombre hors ligne ;
    ///  - THORAX : cyan pulsé = greffable, violet = organe mûr, rouge = possédé, ambre = machine du décor greffable ;
    ///  - anneau au sol : rouge sous le corps du joueur, cyan sous la cible verrouillée pendant la visée ;
    ///  - zone rouge au sol pendant le télégraphe d'une attaque de l'IA ;
    ///  - FOREUSE : la mèche vibre quand elle frappe (et pendant le télégraphe de l'IA) ; sous le corps du joueur,
    ///    un arc au sol montre la portée exacte du coup (discret en permanence, vif à chaque coup).
    /// </summary>
    [DisallowMultipleComponent]
    public class HostVisuals : MonoBehaviour
    {
        [SerializeField] private List<Renderer> bodyRenderers = new List<Renderer>();
        [SerializeField] private List<Renderer> trimRenderers = new List<Renderer>();
        [SerializeField] private Renderer thoraxRenderer;
        [SerializeField] private Renderer statusRing;
        [SerializeField] private Renderer telegraph;
        [SerializeField] private Transform weaponPart;
        [SerializeField] private Vector3 weaponPartRest;

        private LineRenderer _meleeReach;
        private const int ReachArcSegments = 14;

        private HostVessel _vessel;
        private MaterialPropertyBlock _block;

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private static readonly Color HeatColor = new Color(1f, 0.48f, 0.1f);
        private static readonly Color FrostColor = new Color(0.61f, 0.91f, 1f);
        private static readonly Color FlashColor = new Color(1f, 0.95f, 0.77f);
        private static readonly Color ShieldColor = new Color(0.96f, 0.76f, 0.35f);
        private static readonly Color GraftableColor = new Color(0.29f, 0.95f, 0.82f);
        private static readonly Color RipeColor = new Color(0.72f, 0.64f, 1f);
        private static readonly Color PossessedColor = new Color(1f, 0.18f, 0.3f);
        private static readonly Color FixtureColor = new Color(1f, 0.7f, 0.28f);
        private static readonly Color DormantThorax = new Color(0.15f, 0.1f, 0.1f);
        private static readonly Color ReachColor = new Color(1f, 0.83f, 0.54f);

        public void AddBody(Renderer r) { if (r != null) bodyRenderers.Add(r); }
        public void AddTrim(Renderer r) { if (r != null) trimRenderers.Add(r); }
        public void SetThorax(Renderer r) { thoraxRenderer = r; }
        public void SetStatusRing(Renderer r) { statusRing = r; }
        public void SetTelegraph(Renderer r) { telegraph = r; }

        /// <summary>Pièce d'arme animée (la mèche de la foreuse) : elle vibre vers l'avant pendant les coups.</summary>
        public void SetWeaponPart(Transform part)
        {
            weaponPart = part;
            if (part != null) weaponPartRest = part.localPosition;
        }

        private void Awake()
        {
            _vessel = GetComponent<HostVessel>();
            _block = new MaterialPropertyBlock();
        }

        private void LateUpdate()
        {
            if (_vessel == null) _vessel = GetComponent<HostVessel>();
            if (_vessel == null || _vessel.archetype == null) return;
            float t = Time.time;

            Color body = Modulate(_vessel.archetype.bodyColor, t);
            Color trim = Modulate(_vessel.archetype.trimColor, t);
            for (int i = 0; i < bodyRenderers.Count; i++) Paint(bodyRenderers[i], body);
            for (int i = 0; i < trimRenderers.Count; i++) Paint(trimRenderers[i], trim);

            if (thoraxRenderer != null) Paint(thoraxRenderer, ThoraxColor(t));

            if (statusRing != null)
            {
                ParasiteCore core = ParasiteCore.Instance;
                bool locked = core != null && core.IsAiming && core.AimTarget == _vessel;
                bool show = !_vessel.IsDead && (_vessel.IsPossessed || locked);
                statusRing.enabled = show;
                if (show)
                {
                    Color c = locked ? GraftableColor : PossessedColor;
                    c.a = locked ? 0.55f + 0.35f * Mathf.Sin(t * 20f) : 0.45f;
                    Paint(statusRing, c);
                }
            }

            UpdateWeaponPart(t);
            UpdateMeleeReach(t);

            if (telegraph != null)
            {
                bool show = _vessel.IsWindingUp && !_vessel.IsPossessed && _vessel.Team == Team.Enemy;
                telegraph.enabled = show;
                if (show)
                {
                    Color c = new Color(1f, 0.2f, 0.15f, 0.15f + 0.5f * _vessel.WindupProgress);
                    Paint(telegraph, c);
                }
            }
        }

        private bool IsMeleeDrill => _vessel.archetype != null && _vessel.archetype.attackStyle == HostAttackStyle.MeleeDrill;

        private void UpdateWeaponPart(float t)
        {
            if (weaponPart == null) return;
            bool striking = _vessel.IsPossessed ? t - _vessel.LastAttackTime < 0.12f : _vessel.IsWindingUp;
            float thrust = striking && !_vessel.IsDead ? 0.05f + 0.05f * Mathf.Sin(t * 80f) : 0f;
            weaponPart.localPosition = weaponPartRest + Vector3.forward * thrust;
        }

        /// <summary>
        /// Arc de portée de la foreuse du joueur, recalculé chaque image en coordonnées monde avec EXACTEMENT
        /// la géométrie du coup (HostVessel.ExecuteAttack) : rayon = bord du châssis + portée, demi-angle du cône.
        /// </summary>
        private void UpdateMeleeReach(float t)
        {
            bool show = _vessel.IsPossessed && !_vessel.IsDead && IsMeleeDrill;
            if (!show)
            {
                if (_meleeReach != null) _meleeReach.enabled = false;
                return;
            }
            if (_meleeReach == null) _meleeReach = CreateReachLine();
            _meleeReach.enabled = true;

            float since = t - _vessel.LastAttackTime;
            float flash = Mathf.Clamp01(1f - since / 0.15f);
            Color c = ReachColor;
            c.a = 0.16f + 0.6f * flash;
            _meleeReach.startColor = c;
            _meleeReach.endColor = c;
            _meleeReach.widthMultiplier = 0.05f + 0.04f * flash;

            Vector3 origin = _vessel.transform.position;
            Vector3 forward = _vessel.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            forward.Normalize();
            float body = _vessel.Radius;
            float reach = body + _vessel.archetype.attackRange;
            float half = _vessel.archetype.meleeHalfAngle;
            const float y = 0.05f;

            // Contour : bord du châssis -> arc de portée -> bord du châssis (une « part de tarte » devant la foreuse).
            _meleeReach.SetPosition(0, ReachPoint(origin, forward, -half, body, y));
            for (int i = 0; i <= ReachArcSegments; i++)
            {
                float a = Mathf.Lerp(-half, half, i / (float)ReachArcSegments);
                _meleeReach.SetPosition(i + 1, ReachPoint(origin, forward, a, reach, y));
            }
            _meleeReach.SetPosition(ReachArcSegments + 2, ReachPoint(origin, forward, half, body, y));
        }

        private static Vector3 ReachPoint(Vector3 origin, Vector3 forward, float angleDeg, float distance, float y)
        {
            Vector3 p = origin + Quaternion.Euler(0f, angleDeg, 0f) * forward * distance;
            p.y = y;
            return p;
        }

        private LineRenderer CreateReachLine()
        {
            GameObject go = new GameObject("PorteeForeuse");
            go.transform.SetParent(transform, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = ReachArcSegments + 3;
            lr.numCapVertices = 2;
            lr.numCornerVertices = 2;
            lr.sharedMaterial = GreffeFx.GetMaterial(Color.white);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        private Color Modulate(Color baseColor, float t)
        {
            Color c = baseColor;
            if (_vessel.IsOffline) c = Color.Lerp(c, new Color(0.25f, 0.27f, 0.3f), 0.65f);
            if (_vessel.IsPossessed) c = Color.Lerp(c, HeatColor, _vessel.NormalizedHeat * 0.55f);
            if (_vessel.IsFrozen) c = Color.Lerp(c, FrostColor, 0.7f);
            if (_vessel.IsOverloading)
            {
                float k = _vessel.OverloadProgress;
                float blink = Mathf.Sin(t * Mathf.Lerp(10f, 45f, k)) > 0f ? 1f : 0f;
                c = Color.Lerp(c, Color.Lerp(HeatColor, Color.white, k), 0.35f + 0.6f * blink);
            }
            if (t - _vessel.LastShieldBlockTime < 0.1f) c = Color.Lerp(c, ShieldColor, 0.7f);
            else if (t - _vessel.LastDamageTime < 0.09f) c = Color.Lerp(c, FlashColor, 0.85f);
            if (_vessel.IsSpawning) c = Color.Lerp(c, Color.black, 0.4f);
            return c;
        }

        private Color ThoraxColor(float t)
        {
            float pulse = 0.55f + 0.45f * Mathf.Sin(t * 9f);
            if (_vessel.IsPossessed)
            {
                if (_vessel.HasRipeOrgan) return Color.Lerp(PossessedColor, RipeColor, pulse);
                return PossessedColor;
            }
            if (_vessel.CanBeGrafted)
            {
                Color target = _vessel.IsFixture ? FixtureColor : GraftableColor;
                return Color.Lerp(DormantThorax, target, 0.45f + 0.55f * pulse);
            }
            if (_vessel.IsOverloading) return Color.Lerp(HeatColor, Color.white, _vessel.OverloadProgress);
            return DormantThorax;
        }

        private void Paint(Renderer r, Color c)
        {
            if (r == null) return;
            r.GetPropertyBlock(_block);
            _block.SetColor(ColorId, c);
            _block.SetColor(BaseColorId, c);
            r.SetPropertyBlock(_block);
        }
    }
}
