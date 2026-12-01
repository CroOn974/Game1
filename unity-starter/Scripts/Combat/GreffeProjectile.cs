using UnityEngine;
using Greffe.Core;
using Greffe.Hosts;

namespace Greffe.Combat
{
    /// <summary>
    /// Projectile en ligne droite (carreau, balle de tourelle, éclat de surcharge).
    /// Aucun Rigidbody ni calque requis : déplacement manuel + tests de distance sur le registre des hôtes,
    /// balayage physique uniquement contre le décor. Ne blesse que le camp adverse.
    /// </summary>
    public class GreffeProjectile : MonoBehaviour
    {
        public Team team = Team.Enemy;
        public float damage = 10f;
        public Vector3 velocity;
        public float radius = 0.15f;
        public float lifetime = 1.2f;
        [Tooltip("Nombre d'ennemis supplémentaires traversés.")]
        public int pierce = 0;
        public string killerText = "Cloué au sol par un carreau de Sentinelle.";
        public HostVessel source;

        private readonly System.Collections.Generic.HashSet<HostVessel> _alreadyHit = new System.Collections.Generic.HashSet<HostVessel>();

        /// <summary>Crée un projectile procédural (sphère étirée dans le sens du tir).</summary>
        public static GreffeProjectile Spawn(Vector3 position, Vector3 velocity, float damage, Team team, HostVessel source,
                                             Color color, float size = 0.18f, int pierce = 0, float lifetime = 1.2f,
                                             string killerText = null)
        {
            GameObject go = GreffeFx.CreateVisual(PrimitiveType.Sphere, "Projectile", color);
            go.transform.position = position;
            if (velocity.sqrMagnitude > 0.0001f) go.transform.rotation = Quaternion.LookRotation(velocity.normalized, Vector3.up);
            go.transform.localScale = new Vector3(size, size, size * 3.2f);
            GreffeProjectile p = go.AddComponent<GreffeProjectile>();
            p.velocity = velocity;
            p.damage = damage;
            p.team = team;
            p.source = source;
            p.radius = size * 0.8f;
            p.pierce = pierce;
            p.lifetime = lifetime;
            if (!string.IsNullOrEmpty(killerText)) p.killerText = killerText;
            return p;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 step = velocity * dt;

            // 1. Le décor arrête le projectile
            if (CombatUtils.SweepWorld(transform.position, step, radius, out RaycastHit wall))
            {
                transform.position += step.normalized * wall.distance;
                Impact();
                return;
            }
            transform.position += step;

            // 2. Hôtes hostiles
            foreach (HostVessel h in HostVessel.All)
            {
                if (h == null || h == source || !h.IsTargetable || !Teams.AreHostile(team, h.Team)) continue;
                if (_alreadyHit.Contains(h)) continue;
                if (GreffeBalance.FlatDistance(transform.position, h.transform.position) > h.Radius + radius) continue;
                _alreadyHit.Add(h);
                h.TakeDamage(damage, transform.position - velocity.normalized);
                if (pierce-- <= 0)
                {
                    Impact();
                    return;
                }
                break; // la liste a pu changer (hôte détruit) : on reprendra à l'image suivante
            }

            // 3. Le Cœur à nu (seuls les tirs ennemis le menacent)
            if (team == Team.Enemy && CombatUtils.TryHitExposedCore(transform.position, radius, killerText))
            {
                Impact();
                return;
            }

            lifetime -= dt;
            if (lifetime <= 0f) Destroy(gameObject);
        }

        private void Impact()
        {
            GreffeFx.Explosion(transform.position - Vector3.up * 0.5f, 0.25f, new Color(1f, 0.83f, 0.54f, 0.9f));
            Destroy(gameObject);
        }
    }
}
