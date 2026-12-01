using UnityEngine;
using Greffe.Core;

namespace Greffe.Hosts
{
    /// <summary>
    /// Point de départ d'un châssis placé à la main dans la scène (machines du décor, corps de départ du joueur).
    /// Le châssis est fabriqué au lancement par HostFactory : la scène ne contient aucun matériau généré à la volée.
    /// </summary>
    public class HostSpawnPoint : MonoBehaviour
    {
        public HostArchetypeSO archetype;
        public bool elite = false;
        [Tooltip("Le Cœur du joueur démarre greffé dans ce châssis (greffe silencieuse).")]
        public bool possessedByPlayerAtStart = false;
        [Tooltip("Thorax déjà fracturé : greffable immédiatement (scènes de test).")]
        public bool startBreached = false;

        public HostVessel Spawned { get; private set; }

        private void Start()
        {
            Spawned = HostFactory.Create(archetype, transform.position, transform.rotation, elite);
            if (Spawned == null) return;
            if (startBreached) Spawned.ForceBreach();
            if (possessedByPlayerAtStart)
            {
                ParasiteCore core = ParasiteCore.Instance != null ? ParasiteCore.Instance : FindAnyObjectByType<ParasiteCore>();
                if (core != null) core.GraftInto(Spawned, true);
            }
        }

        private void OnDrawGizmos()
        {
            float r = archetype != null ? archetype.collisionRadius : 0.5f;
            Gizmos.color = possessedByPlayerAtStart ? new Color(1f, 0.18f, 0.3f) : (archetype != null && archetype.isFixture ? new Color(1f, 0.7f, 0.28f) : new Color(0.8f, 0.8f, 0.8f));
            Gizmos.DrawWireSphere(transform.position + Vector3.up * r, r);
            Gizmos.DrawLine(transform.position + Vector3.up * r, transform.position + Vector3.up * r + transform.forward * (r + 0.6f));
        }
    }
}
