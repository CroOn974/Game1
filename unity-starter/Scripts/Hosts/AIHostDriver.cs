using UnityEngine;
using Greffe.Core;
using Greffe.Combat;

namespace Greffe.Hosts
{
    /// <summary>
    /// Pilote automatiquement un HostVessel tant que le Parasite du joueur n'est pas greffé dedans.
    /// Dès que le corps est possédé (ou abandonné, ou s'il s'agit d'une machine du décor), l'IA se met en sommeil.
    ///
    /// Quatre comportements, choisis d'après le style d'attaque de l'archétype (valeurs du prototype) :
    ///  - Chase  (MeleeDrill) : fonce au contact et fore ;
    ///  - Kite   (Projectile) : garde sa distance, mitraille en se décalant latéralement, tire si la ligne de vue est dégagée ;
    ///  - Bruiser(Slam)       : avance lentement, ne frappe que s'il fait face à sa cible, puis reste planté (contre-attaque) ;
    ///  - Orbit  (Dash)       : tourne autour de la cible puis charge en ligne droite (télégraphe rouge).
    /// Les automates ne visent QUE le joueur : son châssis actuel, ou le Cœur à nu.
    /// </summary>
    [RequireComponent(typeof(HostVessel))]
    public class AIHostDriver : MonoBehaviour
    {
        public enum Behaviour { Auto, Chase, Kite, Bruiser, Orbit }

        [Tooltip("Auto : déduit du style d'attaque de l'archétype.")]
        public Behaviour behaviour = Behaviour.Auto;
        [Tooltip("Au-delà de cette distance, l'automate attend (m).")]
        public float aggroRange = 60f;
        [Tooltip("Distance de tir maximale des tireurs (m). 720 px du prototype = 18 m.")]
        public float maxShootDistance = 18f;
        [Tooltip("Distance maximale à laquelle un Écorcheur déclenche sa charge (m).")]
        public float maxDashTriggerDistance = 10.75f;

        private HostVessel _vessel;
        private float _strafeSign = 1f;
        private float _strafeTimer;

        private void Awake()
        {
            _vessel = GetComponent<HostVessel>();
            _strafeSign = Random.value < 0.5f ? -1f : 1f;
            _strafeTimer = Random.Range(0.8f, 1.6f);
        }

        private void Update()
        {
            if (GreffeTime.Paused || _vessel == null || _vessel.archetype == null) return;
            if (_vessel.IsDead || _vessel.IsPossessed || _vessel.Team != Team.Enemy || _vessel.IsOverloading || _vessel.IsSpawning) return;
            if (_vessel.IsDisabled) return;

            ParasiteCore core = ParasiteCore.Instance;
            if (core == null || core.IsDead) return;

            Vector3 target = core.TargetPosition;
            float targetRadius = core.TargetRadius;
            Vector3 toTarget = target - transform.position;
            toTarget.y = 0f;
            float d = toTarget.magnitude;
            if (d > aggroRange) return;
            Vector3 dir = d > 0.001f ? toTarget / d : transform.forward;

            float dt = Time.deltaTime;
            _strafeTimer -= dt;

            // Pendant le télégraphe : on suit la cible (visée figée juste avant l'impact), on ne se déplace plus.
            if (_vessel.IsWindingUp)
            {
                _vessel.TrackAITarget(target);
                _vessel.DriveAim(dir);
                return;
            }
            if (_vessel.IsAttacking) return; // ruée ou récupération en cours

            float slow = _vessel.IsBreached ? 0.55f : 1f; // thorax fracturé : il ralentit (fenêtre de greffe)

            switch (ResolveBehaviour())
            {
                case Behaviour.Chase: UpdateChase(target, targetRadius, d, dir, slow); break;
                case Behaviour.Kite: UpdateKite(target, d, dir, slow); break;
                case Behaviour.Bruiser: UpdateBruiser(target, targetRadius, d, dir, slow); break;
                case Behaviour.Orbit: UpdateOrbit(target, d, dir, slow); break;
            }
        }

        private Behaviour ResolveBehaviour()
        {
            if (behaviour != Behaviour.Auto) return behaviour;
            switch (_vessel.archetype.attackStyle)
            {
                case HostAttackStyle.Projectile: return Behaviour.Kite;
                case HostAttackStyle.Slam: return Behaviour.Bruiser;
                case HostAttackStyle.Dash: return Behaviour.Orbit;
                default: return Behaviour.Chase;
            }
        }

        // --- Larve-Foreuse : au contact ---------------------------------------------
        private void UpdateChase(Vector3 target, float targetRadius, float d, Vector3 dir, float slow)
        {
            float reach = _vessel.Radius + _vessel.archetype.aiAttackReach + targetRadius;
            _vessel.DriveAim(dir);
            if (d > reach - 0.15f) _vessel.DriveMove(dir, slow);
            if (d <= reach + 0.1f && _vessel.AttackReady) _vessel.BeginAIAttack(target);
        }

        // --- Sentinelle Arbalète : à distance -----------------------------------------
        private void UpdateKite(Vector3 target, float d, Vector3 dir, float slow)
        {
            float preferred = _vessel.archetype.aiPreferredDistance > 0f ? _vessel.archetype.aiPreferredDistance : 8.25f;
            Vector3 move;
            if (d < preferred - 1.75f) move = -dir;                                        // trop près : recule
            else if (d > preferred + 2.25f) move = dir;                                    // trop loin : avance
            else move = new Vector3(-dir.z, 0f, dir.x) * _strafeSign;                      // à bonne distance : se décale
            if (_strafeTimer <= 0f)
            {
                _strafeTimer = Random.Range(1.2f, 2.6f);
                if (Random.value < 0.5f) _strafeSign = -_strafeSign;
            }
            _vessel.DriveAim(dir);
            _vessel.DriveMove(move, slow);

            if (_vessel.AttackReady && d < maxShootDistance && CombatUtils.HasLineOfSight(EyePosition(), target + Vector3.up * 0.7f))
                _vessel.BeginAIAttack(target);
        }

        // --- Porteur d'Enclume : lent, frontal ----------------------------------------
        private void UpdateBruiser(Vector3 target, float targetRadius, float d, Vector3 dir, float slow)
        {
            float reach = _vessel.Radius + _vessel.archetype.aiAttackReach + targetRadius;
            _vessel.DriveAim(dir);
            if (d > reach - 0.25f) _vessel.DriveMove(dir, slow);
            bool facing = Vector3.Angle(transform.forward, dir) < 29f; // ne frappe que de face : on peut le contourner
            if (d < reach + 0.6f && facing && _vessel.AttackReady) _vessel.BeginAIAttack(target);
        }

        // --- Écorcheur d'Horloge : orbite puis charge --------------------------------
        private void UpdateOrbit(Vector3 target, float d, Vector3 dir, float slow)
        {
            float orbit = _vessel.archetype.aiPreferredDistance > 0f ? _vessel.archetype.aiPreferredDistance : 4.75f;
            float radial = Mathf.Clamp((d - orbit) / 3f, -1f, 1f);
            Vector3 tangent = new Vector3(-dir.z, 0f, dir.x) * _strafeSign;
            Vector3 move = (tangent + dir * radial).normalized;
            if (_strafeTimer <= 0f)
            {
                _strafeTimer = Random.Range(1.5f, 3f);
                if (Random.value < 0.4f) _strafeSign = -_strafeSign;
            }
            _vessel.DriveAim(dir);
            _vessel.DriveMove(move, slow);

            if (_vessel.AttackReady && d < maxDashTriggerDistance && CombatUtils.HasLineOfSight(EyePosition(), target + Vector3.up * 0.7f))
                _vessel.BeginAIAttack(target);
        }

        private Vector3 EyePosition()
        {
            return transform.position + Vector3.up * 0.7f;
        }
    }
}
