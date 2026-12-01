using UnityEngine;
using UnityEngine.Serialization;
using Greffe.Organs;

namespace Greffe.Hosts
{
    public enum HostWeightClass
    {
        Light,
        Medium,
        Heavy,
        Fixture // Éléments fixes ou sur rail (tourelles, grues, presses)
    }

    /// <summary>Façon dont le châssis frappe (qu'il soit piloté par l'IA ou par le joueur).</summary>
    public enum HostAttackStyle
    {
        MeleeDrill, // contact continu à courte portée, en cône (Larve-Foreuse)
        Projectile, // carreau / balle (Sentinelle Arbalète, Tourelle-Rail)
        Slam,       // coup de zone frontal après une préparation (Porteur d'Enclume, Presse)
        Dash        // charge éclair qui lacère tout sur sa trajectoire (Écorcheur d'Horloge)
    }

    /// <summary>Silhouette générée par HostFactory pour la greybox (remplaçable par un vrai modèle 3D).</summary>
    public enum HostGreyboxShape
    {
        Drill,      // Larve-Foreuse : corps trapu + mèche conique
        Crossbow,   // Sentinelle Arbalète : fût fin + arc transversal
        Anvil,      // Porteur d'Enclume : bloc massif + bouclier frontal
        Flayer,     // Écorcheur d'Horloge : corps effilé + lames latérales
        RailTurret, // Tourelle-Rail : socle + canon
        Press       // Presse hydraulique : bloc + plateau
    }

    /// <summary>Comportement du corps abandonné quand le Parasite s'en arrache (valeurs stables : ne pas réordonner).</summary>
    public enum EjectionOverloadType
    {
        RadialBlast = 0,       // explose sur place après une courte mèche
        ForwardTorpedo = 1,    // fonce droit devant puis explose au contact d'un ennemi
        ShrapnelNova = 2,      // projette une couronne d'éclats à 360°
        MagneticImplosion = 3, // aspire les ennemis proches avant d'imploser
        MoltenPool = 4,        // explose et laisse une flaque de métal en fusion
        SawWhirl = 5           // tournoie comme une scie circulaire, puis explose
    }

    /// <summary>
    /// Statistiques d'un châssis mécanique (ennemi ou machine du décor).
    /// Créer via : Clic droit > Create > Greffe > Host Archetype
    /// (le menu « Greffe > Construire la scène » crée automatiquement les 6 châssis du prototype).
    /// Unités : mètres, secondes. Conversion depuis le prototype web : 1 m = 40 px.
    /// </summary>
    [CreateAssetMenu(fileName = "NewHostArchetype", menuName = "Greffe/Host Archetype")]
    public class HostArchetypeSO : ScriptableObject
    {
        [Header("Identité")]
        public string chassisName = "Larve-Foreuse";
        [TextArea(2, 4)]
        public string description = "Châssis minier léger. Devient une torpille instable à l'éjection.";
        public HostWeightClass weightClass = HostWeightClass.Light;
        public HostGreyboxShape greyboxShape = HostGreyboxShape.Drill;
        [Tooltip("Rayon de la capsule de collision (m). 0,55 m = 22 px du prototype.")]
        public float collisionRadius = 0.55f;
        [Tooltip("Couleur du châssis en greybox.")]
        public Color bodyColor = new Color(0.48f, 0.31f, 0.16f);
        [Tooltip("Couleur des garnitures (mèche, lames, canon...).")]
        public Color trimColor = new Color(0.79f, 0.52f, 0.23f);
        [Tooltip("Phrase de l'écran de fin si ce châssis tue le Cœur à nu.")]
        public string killerText = "Broyé par une Larve-Foreuse pendant que le Cœur était à nu.";

        [Header("Intégrité & Brèche")]
        [Tooltip("Points de structure maximum du châssis.")]
        public float maxIntegrity = 110f;
        [Tooltip("Fraction de vie sous laquelle le thorax s'ouvre et devient parasitable (0.40 = 40 %).")]
        [Range(0.1f, 1f)]
        public float breachHealthThreshold = 0.40f;
        [Tooltip("Machine du décor : greffable à tout moment, invulnérable tant qu'elle n'est pas possédée, " +
                 "mise HORS LIGNE (et non détruite) après une éjection ou si elle est détruite.")]
        [FormerlySerializedAs("alwaysGraftable")]
        public bool isFixture = false;
        [Tooltip("Durée hors ligne d'une machine du décor après une éjection (s). Réparée entre les vagues.")]
        public float fixtureOfflineTime = 9f;
        [Tooltip("Bouclier frontal : les coups venant de face sont presque annulés (Porteur d'Enclume).")]
        public bool hasFrontalShield = false;
        [Range(0f, 180f)]
        public float shieldHalfAngle = 60f;

        [Header("Locomotion")]
        [Tooltip("Vitesse quand l'IA pilote (m/s).")]
        [FormerlySerializedAs("moveSpeed")]
        public float aiMoveSpeed = 3.75f;
        [Tooltip("Vitesse quand le joueur pilote (m/s).")]
        public float playerMoveSpeed = 5.9f;
        [Tooltip("Vitesse de rotation quand le joueur pilote (degrés/s).")]
        public float turnSpeed = 1375f;
        [Tooltip("Vitesse de rotation quand l'IA pilote (degrés/s). Lente = contournable (Porteur d'Enclume : 126).")]
        public float aiTurnSpeed = 515f;
        public bool isStationary = false;
        [Tooltip("Le châssis ne pivote jamais (Presse : frappe toujours droit devant).")]
        public bool fixedRotation = false;
        [Tooltip("Ne se déplace que le long de son axe X local d'origine (tourelle sur rail).")]
        public bool moveOnRailOnly = false;
        public float railHalfLength = 14f;

        [Header("Attaque — quand le JOUEUR pilote")]
        public HostAttackStyle attackStyle = HostAttackStyle.MeleeDrill;
        [FormerlySerializedAs("baseAttackDamage")]
        public float attackDamage = 7f;
        public float attackCooldown = 0.09f;
        [Tooltip("Portée du cône de mêlée (MeleeDrill).")]
        public float attackRange = 1.55f;
        [Tooltip("Demi-angle du cône de mêlée (degrés).")]
        public float meleeHalfAngle = 46f;
        [Tooltip("Préparation avant l'impact (Slam) quand le joueur pilote (s).")]
        public float playerWindup = 0f;
        [Tooltip("Chaleur générée par chaque attaque quand possédé (0..100).")]
        public float heatPerAttack = 1.9f;
        public float projectileSpeed = 28.75f;
        [Tooltip("Dispersion aléatoire des tirs (degrés).")]
        public float projectileSpread = 0f;
        [Tooltip("Rayon du coup de zone quand le JOUEUR pilote (Slam).")]
        public float playerSlamRadius = 2.875f;
        [Tooltip("Distance entre le bord du châssis et le centre de l'impact (Slam).")]
        public float slamForwardOffset = 1f;
        public float dashSpeed = 33.75f;
        public float dashDuration = 0.12f;

        [Header("Attaque — quand l'IA pilote")]
        public float aiAttackDamage = 11f;
        public float aiAttackCooldown = 0.85f;
        [Tooltip("Télégraphe avant l'attaque (s) : fenêtre de lecture pour le joueur.")]
        public float aiWindup = 0.3f;
        [Tooltip("Distance d'engagement en plus des rayons (m).")]
        public float aiAttackReach = 0.75f;
        [Tooltip("> 0 : l'IA garde cette distance et tire (Arbalète). Pour un Dash : rayon d'orbite.")]
        public float aiPreferredDistance = 0f;
        public float aiProjectileSpeed = 15f;
        [Tooltip("Rayon du coup de zone quand l'IA pilote (Slam).")]
        public float slamRadius = 2.5f;
        public float aiDashSpeed = 31.25f;
        public float aiDashDuration = 0.22f;

        [Header("Thermodynamique (Surcadence parasitaire)")]
        [Tooltip("Refroidissement par seconde quand le joueur n'attaque plus depuis 0,45 s.")]
        [FormerlySerializedAs("passiveCoolingPerSec")]
        public float idleCoolingPerSec = 17f;
        [Tooltip("Refroidissement par seconde pendant que le joueur attaque.")]
        public float firingCoolingPerSec = 4f;

        [Header("Surcharge lors de l'éjection (Rip-Out)")]
        public EjectionOverloadType overloadType = EjectionOverloadType.ForwardTorpedo;
        [Tooltip("Délai avant la détonation (s) : laisse le temps de VOIR la bombe partir.")]
        public float overloadFuse = 0.85f;
        [FormerlySerializedAs("overloadBaseDamage")]
        public float overloadDamage = 70f;
        public float overloadRadius = 3.1f;
        [Tooltip("ForwardTorpedo : vitesse de la torpille (m/s).")]
        public float torpedoSpeed = 14f;
        [Tooltip("ShrapnelNova : nombre d'éclats et dégâts par éclat.")]
        public int shrapnelCount = 14;
        public float shrapnelDamage = 24f;
        [Tooltip("MoltenPool : flaque laissée au sol.")]
        public float moltenRadius = 3.25f;
        public float moltenDps = 30f;
        public float moltenDuration = 3.5f;
        [Tooltip("SawWhirl : rayon et dégâts par tic (4 tics/s).")]
        public float whirlRadius = 2.4f;
        public float whirlTickDamage = 13f;

        [Header("Récompense d'assimilation")]
        [Tooltip("Organe extrait si le joueur synchronise ce châssis à 100 % puis s'en arrache.")]
        public OrganModuleSO nativeOrganReward;
        [Tooltip("Durée de synchronisation en combat actif (s). Environ 1,7× plus lente sans attaquer.")]
        public float syncDurationActive = 7.7f;
    }
}
