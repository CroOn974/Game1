using UnityEngine;
using Greffe.Hosts;
using Greffe.Core;
using Greffe.Combat;

namespace Greffe.Organs
{
    /// <summary>
    /// LIQUIDE CRYO-VISQUEUX (emplacement Glande Thermique) — organe natif du Porteur d'Enclume.
    /// -25 % de chaleur générée, et chaque greffe libère une onde de givre qui GÈLE les ennemis proches.
    /// Exemple d'organe qui combine un modificateur passif et un crochet (OnGraftedIntoHost).
    /// </summary>
    [CreateAssetMenu(fileName = "Organ_CryoViscous", menuName = "Greffe/Organs/Cryo Viscous")]
    public class CryoViscousOrganSO : OrganModuleSO
    {
        [Header("Onde de givre à la greffe")]
        public float freezeRadius = 5.5f;
        public float freezeDuration = 1.5f;
        public float freezeDamage = 12f;

        protected virtual void Reset()
        {
            organName = "Liquide Cryo-Visqueux";
            slotType = OrganSlotType.ThermalGland;
            effectDescription = "Chaque greffe gèle les ennemis proches (1,5 s). -25 % de chaleur générée.";
            uiColor = new Color(0.61f, 0.91f, 1f);
            heatGenerationMultiplier = 0.75f;
        }

        public override void OnGraftedIntoHost(ParasiteCore core, HostVessel newHost)
        {
            Vector3 center = newHost.transform.position;
            foreach (HostVessel enemy in CombatUtils.HostilesInRadius(center, freezeRadius, Team.Player, newHost))
            {
                enemy.Freeze(freezeDuration);
                enemy.TakeDamage(freezeDamage, center, true);
            }
            GreffeFx.Shockwave(center, freezeRadius, uiColor);
        }
    }
}
