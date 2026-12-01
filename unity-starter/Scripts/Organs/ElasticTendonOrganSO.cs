using UnityEngine;

namespace Greffe.Organs
{
    /// <summary>
    /// TENDON ÉLASTIQUE (emplacement Ganglion) — organe natif de l'Écorcheur d'Horloge.
    /// Modifie l'éjection balistique : +40 % de portée, +15 % de vitesse, un rebond sur les murs,
    /// et le Cœur lacère les ennemis qu'il traverse pendant le vol (lu par ParasiteCore).
    /// </summary>
    [CreateAssetMenu(fileName = "Organ_ElasticTendon", menuName = "Greffe/Organs/Elastic Tendon")]
    public class ElasticTendonOrganSO : OrganModuleSO
    {
        protected virtual void Reset()
        {
            organName = "Tendon Élastique";
            slotType = OrganSlotType.Ganglion;
            effectDescription = "Saut balistique : +40 % de portée, rebondit sur les murs et lacère les ennemis traversés.";
            uiColor = new Color(1f, 0.18f, 0.3f);
            flightRangeMultiplier = 1.4f;
            flightSpeedMultiplier = 1.15f;
            extraWallBounces = 1;
            flightContactDamage = 18f;
        }
    }
}
