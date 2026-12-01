using System.Collections.Generic;
using UnityEngine;
using Greffe.Core;

namespace Greffe.Hosts
{
    /// <summary>
    /// Lisibilité visuelle d'un châssis greybox (couleurs pilotées par l'état de HostVessel, sans aucun asset) :
    ///  - flash blanc à l'impact, éclat doré quand le bouclier frontal bloque ;
    ///  - teinte orange avec la chaleur, clignotement de plus en plus rapide pendant la surcharge (bombe) ;
    ///  - bleu glacier quand il est gelé, gris sombre hors ligne ;
    ///  - THORAX : cyan pulsé = greffable, violet = organe mûr, rouge = possédé, ambre = machine du décor greffable ;
    ///  - anneau au sol : rouge sous le corps du joueur, cyan sous la cible verrouillée pendant la visée ;
    ///  - zone rouge au sol pendant le télégraphe d'une attaque de l'IA.
    /// </summary>
    [DisallowMultipleComponent]
    public class HostVisuals : MonoBehaviour
    {
        [SerializeField] private List<Renderer> bodyRenderers = new List<Renderer>();
        [SerializeField] private List<Renderer> trimRenderers = new List<Renderer>();
        [SerializeField] private Renderer thoraxRenderer;
        [SerializeField] private Renderer statusRing;
        [SerializeField] private Renderer telegraph;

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

        public void AddBody(Renderer r) { if (r != null) bodyRenderers.Add(r); }
        public void AddTrim(Renderer r) { if (r != null) trimRenderers.Add(r); }
        public void SetThorax(Renderer r) { thoraxRenderer = r; }
        public void SetStatusRing(Renderer r) { statusRing = r; }
        public void SetTelegraph(Renderer r) { telegraph = r; }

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
