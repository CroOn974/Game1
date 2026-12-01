using UnityEngine;

namespace Greffe.Core
{
    /// <summary>
    /// Camp d'une entité. Sert de filtre à TOUS les dégâts du jeu :
    /// les automates ne se blessent plus entre eux, et les explosions des corps abandonnés
    /// par le joueur ne blessent que les ennemis.
    /// </summary>
    public enum Team
    {
        /// <summary>Automates pilotés par l'IA.</summary>
        Enemy,
        /// <summary>Corps possédé par le Parasite, et corps qu'il vient d'abandonner (pendant leur surcharge).</summary>
        Player,
        /// <summary>Machines du décor non possédées : invulnérables et greffables.</summary>
        Neutral
    }

    public static class Teams
    {
        /// <summary>Vrai si une attaque du camp <paramref name="attacker"/> doit blesser le camp <paramref name="target"/>.</summary>
        public static bool AreHostile(Team attacker, Team target)
        {
            return (attacker == Team.Player && target == Team.Enemy)
                || (attacker == Team.Enemy && target == Team.Player);
        }
    }

    /// <summary>
    /// Valeurs de référence du « game feel », validées dans le prototype web (prototype/game.js).
    /// Conversion : 1 mètre Unity = 40 pixels du prototype.
    /// Les composants exposent ces valeurs dans l'Inspector (champs sérialisés) : ceci n'est que la source commune.
    /// </summary>
    public static class GreffeBalance
    {
        public const float BulletTimeScale = 0.16f;      // vitesse du monde pendant la visée
        public const float AimMaxFromHost = 1.0f;        // durée max de la visée depuis un châssis (temps réel)
        public const float AimMaxFromGround = 0.7f;      // ... depuis le sol
        public const float VitalMax = 4.5f;              // survie du Cœur à nu (temps réel)
        public const float CrawlSpeed = 6.75f;           // m/s
        public const float FlightSpeed = 28.75f;         // m/s
        public const float FlightRange = 10f;            // m
        public const float GraftHpFloor = 0.55f;         // une greffe restaure au moins 55 % d'intégrité
        public const float CriticalHeat = 85f;           // au-delà, le châssis se consume
        public const float CriticalHeatDrainPerSec = 0.09f; // fraction des PV max perdue par seconde en surchauffe critique
        public const float DefaultBreachThreshold = 0.40f;  // le thorax s'ouvre sous 40 % d'intégrité
        public const float EmergencyInvulnerability = 0.7f; // invulnérabilité après une éjection d'urgence

        /// <summary>Distance horizontale (le jeu se joue sur le plan XZ).</summary>
        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Direction horizontale normalisée de a vers b (Vector3.zero si confondus).</summary>
        public static Vector3 FlatDirection(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            d.y = 0f;
            return d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.zero;
        }
    }
}
