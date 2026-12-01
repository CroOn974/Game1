using UnityEngine;
using UnityEngine.Serialization;
using Greffe.Hosts;
using Greffe.Core;

namespace Greffe.Organs
{
    public enum OrganSlotType
    {
        Ventricle = 0,   // Modifie l'attaque principale de tous les hôtes
        Ganglion = 1,    // Modifie l'éjection balistique et la mobilité
        ThermalGland = 2 // Modifie la gestion de surchauffe et les effets de greffe
    }

    /// <summary>
    /// Classe de base des Greffons (Organes) transportés par le Parasite d'un corps à l'autre.
    /// Un organe agit de deux façons :
    ///  1. des MODIFICATEURS passifs (multiplicateurs lus par ParasiteCore et HostVessel) ;
    ///  2. des CROCHETS (hooks) appelés aux moments clés : greffe, attaque, éjection.
    /// Héritez de cette classe pour créer un effet unique sans toucher au code des robots.
    /// Attention : un ScriptableObject est partagé — ne stockez pas d'état de partie dedans
    /// (ou alors en [System.NonSerialized], comme le délai du Ventricule Voltaïque).
    /// </summary>
    public abstract class OrganModuleSO : ScriptableObject
    {
        [Header("Informations du Greffon")]
        public string organName = "Ventricule Voltaïque";
        public OrganSlotType slotType = OrganSlotType.Ventricle;
        [TextArea(2, 4)]
        public string effectDescription = "Chaque attaque lance un arc électrique sur l'ennemi le plus proche.";
        public Color uiColor = new Color(0.72f, 0.64f, 1f);

        [Header("Modificateurs globaux (1 = sans effet)")]
        public float attackDamageMultiplier = 1f;
        public float heatGenerationMultiplier = 1f;
        public float flightRangeMultiplier = 1f;
        [FormerlySerializedAs("ejectionSpeedMultiplier")]
        public float flightSpeedMultiplier = 1f;
        [Tooltip("Rebonds du Cœur sur les murs pendant le vol balistique.")]
        public int extraWallBounces = 0;
        [Tooltip("Dégâts infligés aux ennemis traversés pendant le vol (0 = aucun).")]
        public float flightContactDamage = 0f;
        [Tooltip("Seuil de brèche imposé aux ennemis (0 = sans effet ; 0.55 = les thorax s'ouvrent dès 55 %).")]
        [Range(0f, 1f)]
        public float breachThresholdOverride = 0f;

        /// <summary>Appelé à l'instant où le Parasite s'ancre dans un nouveau châssis.</summary>
        public virtual void OnGraftedIntoHost(ParasiteCore core, HostVessel newHost) { }

        /// <summary>Appelé à chaque attaque déclenchée par le châssis possédé.</summary>
        public virtual void OnHostAttack(ParasiteCore core, HostVessel currentHost, Vector3 aimDirection) { }

        /// <summary>Appelé au moment où le Parasite s'arrache volontairement d'un châssis.</summary>
        public virtual void OnEjectedFromHost(ParasiteCore core, HostVessel abandonedHost, Vector3 launchDirection) { }
    }
}
