using UnityEngine;
using Greffe.Hosts;
using Greffe.Core;
using Greffe.Combat;

namespace Greffe.Organs
{
    /// <summary>
    /// VENTRICULE VOLTAÏQUE (emplacement Ventricule) — organe natif de la Sentinelle Arbalète.
    /// Chaque attaque lance un arc électrique sur l'ENNEMI le plus proche, quel que soit le corps possédé.
    /// Corrigé : ne touche plus que les ennemis (filtre de camp) et vise le plus proche, pas « le premier trouvé ».
    /// </summary>
    [CreateAssetMenu(fileName = "Organ_VoltaicVentricle", menuName = "Greffe/Organs/Voltaic Ventricle")]
    public class VoltaicVentricleOrganSO : OrganModuleSO
    {
        [Header("Paramètres Voltaïques")]
        public float arcRadius = 7f;
        public float arcDamage = 12f;
        [Tooltip("Délai minimal entre deux arcs (s) : évite qu'une arme rapide (Foreuse, Tourelle) en abuse.")]
        public float arcCooldown = 0.28f;
        [Tooltip("Bonus de dégâts à 100 % de chaleur (0.75 = +75 %).")]
        public float heatBonus = 0.75f;

        [System.NonSerialized] private float _lastArcTime = -999f;

        protected virtual void Reset()
        {
            organName = "Ventricule Voltaïque";
            slotType = OrganSlotType.Ventricle;
            effectDescription = "Chaque attaque lance un arc électrique sur l'ennemi le plus proche.";
            uiColor = new Color(0.72f, 0.64f, 1f);
        }

        public override void OnHostAttack(ParasiteCore core, HostVessel currentHost, Vector3 aimDirection)
        {
            float now = Time.time;
            // (now < _lastArcTime) : valeur restée d'une session précédente de l'éditeur.
            if (now - _lastArcTime < arcCooldown && now >= _lastArcTime) return;

            HostVessel target = CombatUtils.NearestHostile(currentHost.transform.position, arcRadius, Team.Player, currentHost);
            if (target == null) return;

            _lastArcTime = now;
            float damage = arcDamage * (1f + currentHost.NormalizedHeat * heatBonus);
            target.TakeDamage(damage, currentHost.transform.position, true);
            GreffeFx.Lightning(currentHost.transform.position + Vector3.up * 0.8f, target.transform.position + Vector3.up * 0.8f, uiColor);
        }
    }
}
