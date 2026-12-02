using System.Collections.Generic;
using UnityEngine;
using Greffe.Core;
using Greffe.Hosts;

namespace Greffe.Combat
{
    /// <summary>
    /// Requêtes de combat centralisées. Toutes passent par le filtre de camp (Teams.AreHostile) :
    ///  - les automates ne se blessent plus entre eux ;
    ///  - les explosions des corps abandonnés par le joueur ne blessent que les ennemis.
    /// Les hôtes sont lus dans le registre HostVessel.All (aucun calque physique à configurer).
    /// Les murs / piliers sont détectés par la physique en ignorant tout ce qui est un hôte ou le Cœur.
    /// </summary>
    public static class CombatUtils
    {
        /// <summary>
        /// Copie NEUVE du registre à chaque appel : on peut infliger des dégâts (et détruire des hôtes) en la parcourant,
        /// même en cas de réaction en chaîne (coup ennemi → châssis du joueur détruit → explosion d'urgence → nouvelle requête).
        /// Une liste statique partagée serait modifiée pendant son parcours (InvalidOperationException).
        /// </summary>
        private static List<HostVessel> Snapshot()
        {
            return new List<HostVessel>(HostVessel.All);
        }

        /// <summary>Hôtes hostiles au camp <paramref name="attackerTeam"/> dans un rayon (nouvelle liste).</summary>
        public static List<HostVessel> HostilesInRadius(Vector3 center, float radius, Team attackerTeam, HostVessel exclude)
        {
            var result = new List<HostVessel>();
            foreach (HostVessel h in Snapshot())
            {
                if (h == null || h == exclude || !h.IsTargetable || !Teams.AreHostile(attackerTeam, h.Team)) continue;
                if (GreffeBalance.FlatDistance(center, h.transform.position) <= radius + h.Radius) result.Add(h);
            }
            return result;
        }

        /// <summary>Hôte hostile le plus proche (null si aucun dans <paramref name="maxRange"/>).</summary>
        public static HostVessel NearestHostile(Vector3 position, float maxRange, Team attackerTeam, HostVessel exclude)
        {
            HostVessel best = null;
            float bestDistance = maxRange;
            foreach (HostVessel h in HostVessel.All)
            {
                if (h == null || h == exclude || !h.IsTargetable || !Teams.AreHostile(attackerTeam, h.Team)) continue;
                float d = GreffeBalance.FlatDistance(position, h.transform.position) - h.Radius;
                if (d <= bestDistance)
                {
                    bestDistance = d;
                    best = h;
                }
            }
            return best;
        }

        /// <summary>Dégâts de zone. Si l'attaquant est ennemi, peut aussi tuer le Cœur à nu.</summary>
        public static int DamageRadius(Vector3 center, float radius, float damage, Team attackerTeam,
                                       HostVessel exclude = null, bool ignoreShield = false, string killerText = null)
        {
            int count = 0;
            foreach (HostVessel h in HostilesInRadius(center, radius, attackerTeam, exclude))
            {
                h.TakeDamage(damage, center, ignoreShield);
                count++;
            }
            if (attackerTeam == Team.Enemy && TryHitExposedCore(center, radius, killerText)) count++;
            return count;
        }

        /// <summary>Dégâts dans un cône horizontal (mêlée). <paramref name="hitsOut"/> (optionnel) reçoit les châssis touchés.</summary>
        public static int DamageCone(Vector3 origin, Vector3 direction, float range, float halfAngleDeg, float damage,
                                     Team attackerTeam, HostVessel exclude = null, string killerText = null,
                                     List<HostVessel> hitsOut = null)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return 0;
            direction.Normalize();
            int count = 0;
            foreach (HostVessel h in Snapshot())
            {
                if (h == null || h == exclude || !h.IsTargetable || !Teams.AreHostile(attackerTeam, h.Team)) continue;
                if (!InCone(origin, direction, h.transform.position, range + h.Radius, halfAngleDeg)) continue;
                h.TakeDamage(damage, origin);
                if (hitsOut != null) hitsOut.Add(h);
                count++;
            }
            if (attackerTeam == Team.Enemy)
            {
                ParasiteCore core = ParasiteCore.Instance;
                if (core != null && core.IsVulnerable && InCone(origin, direction, core.transform.position, range + core.CoreRadius, halfAngleDeg))
                {
                    core.TakeExposedHit(killerText);
                    count++;
                }
            }
            return count;
        }

        public static bool InCone(Vector3 origin, Vector3 direction, Vector3 point, float range, float halfAngleDeg)
        {
            Vector3 to = point - origin;
            to.y = 0f;
            float d = to.magnitude;
            if (d > range) return false;
            if (d < 0.35f) return true; // collé à l'attaquant
            return Vector3.Angle(direction, to) <= halfAngleDeg;
        }

        /// <summary>Le Cœur à nu est-il dans la zone ? Si oui, il meurt (un seul coup suffit).</summary>
        public static bool TryHitExposedCore(Vector3 center, float radius, string killerText)
        {
            ParasiteCore core = ParasiteCore.Instance;
            if (core == null || !core.IsVulnerable) return false;
            if (GreffeBalance.FlatDistance(center, core.transform.position) > radius + core.CoreRadius) return false;
            core.TakeExposedHit(killerText);
            return true;
        }

        /// <summary>Un collider de décor (mur, pilier...) : ni hôte, ni Cœur, ni déclencheur.</summary>
        public static bool IsWorldCollider(Collider c)
        {
            if (c == null || c.isTrigger) return false;
            if (c.GetComponentInParent<HostVessel>() != null) return false;
            if (c.GetComponentInParent<ParasiteCore>() != null) return false;
            return true;
        }

        /// <summary>Balayage d'une sphère contre le décor uniquement. Renvoie l'impact le plus proche.</summary>
        public static bool SweepWorld(Vector3 origin, Vector3 delta, float radius, out RaycastHit closest)
        {
            closest = default;
            float distance = delta.magnitude;
            if (distance < 0.0001f) return false;
            RaycastHit[] hits = Physics.SphereCastAll(origin, radius, delta / distance, distance, ~0, QueryTriggerInteraction.Ignore);
            bool found = false;
            float best = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                if (!IsWorldCollider(hits[i].collider)) continue;
                // Collider déjà chevauché au départ (distance 0, point nul) : ignoré, sinon on resterait collé.
                // Le confinement à l'arène (GreffeGameManager.ClampToArena) sert de filet de sécurité.
                if (hits[i].distance <= 0f && hits[i].point == Vector3.zero) continue;
                if (hits[i].distance < best)
                {
                    best = hits[i].distance;
                    closest = hits[i];
                    found = true;
                }
            }
            return found;
        }

        /// <summary>Ligne de vue dégagée (seul le décor bloque ; les hôtes et le Cœur sont ignorés).</summary>
        public static bool HasLineOfSight(Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            if (distance < 0.01f) return true;
            RaycastHit[] hits = Physics.RaycastAll(from, delta / distance, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (IsWorldCollider(hits[i].collider)) return false;
            }
            return true;
        }
    }
}
