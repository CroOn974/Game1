using UnityEngine;

namespace Greffe.Organs
{
    /// <summary>
    /// MÈCHE HÉLICOÏDALE (emplacement Ventricule) — organe natif de la Larve-Foreuse.
    /// Purement passif : +30 % de dégâts sur tous les corps, et les thorax ennemis se fracturent dès 55 %
    /// d'intégrité (au lieu de 40 %). Exemple d'organe SANS code : tout passe par les modificateurs de la base.
    /// </summary>
    [CreateAssetMenu(fileName = "Organ_HelicalDrill", menuName = "Greffe/Organs/Helical Drill")]
    public class HelicalDrillOrganSO : OrganModuleSO
    {
        protected virtual void Reset()
        {
            organName = "Mèche Hélicoïdale";
            slotType = OrganSlotType.Ventricle;
            effectDescription = "+30 % de dégâts. Les thorax se fracturent dès 55 % d'intégrité.";
            uiColor = new Color(0.79f, 0.52f, 0.23f);
            attackDamageMultiplier = 1.3f;
            breachThresholdOverride = 0.55f;
        }
    }
}
