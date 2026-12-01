using System;
using System.Collections.Generic;
using UnityEngine;
using Greffe.Core;
using Greffe.Hosts;

namespace Greffe.Combat
{
    public enum WavePhase
    {
        Intro,    // avant la première vague
        Fighting, // des automates arrivent ou sont en vie
        Cleared   // vague purgée : courte pause, réparation des machines du décor
    }

    /// <summary>
    /// Gestion des vagues de la Strate 1 (Fosse aux Rebuts), identique au prototype web :
    ///  - vagues 1 à 4 scénarisées (tutoriel implicite : Foreuses → Arbalètes → Enclume → Écorcheurs) ;
    ///  - ensuite, un budget de 10 + 2,3 × n points dépensé au hasard pondéré, avec des élites (jusqu'à 35 %) ;
    ///  - au plus min(5 + n, 14) automates en vie, qui arrivent par groupes de 1 à 3 par une trappe éloignée du joueur ;
    ///  - chaque apparition est annoncée 1,1 s à l'avance par un marqueur rouge au sol ;
    ///  - entre deux vagues : 3,2 s de répit et les machines du décor (tourelle, presse) sont réparées.
    /// </summary>
    [DisallowMultipleComponent]
    public class WaveDirector : MonoBehaviour
    {
        public static WaveDirector Instance { get; private set; }

        [Header("Archétypes ennemis")]
        public HostArchetypeSO drill;
        public HostArchetypeSO crossbow;
        public HostArchetypeSO anvil;
        public HostArchetypeSO flayer;

        [Header("Trappes d'apparition")]
        public Transform[] hatches = new Transform[0];
        [Tooltip("Les trappes plus proches du joueur que cette distance sont évitées (m).")]
        public float minHatchDistanceFromPlayer = 13f;

        [Header("Rythme")]
        public float firstWaveDelay = 1.6f;
        public float delayBetweenWaves = 3.2f;
        [Tooltip("Durée du marqueur rouge avant l'apparition (s).")]
        public float spawnTelegraph = 1.1f;
        [Tooltip("Durée pendant laquelle l'automate grossit, inerte et intouchable (s).")]
        public float spawnGrowTime = 0.35f;
        public int maxAliveBase = 5;
        public int maxAliveCap = 14;

        [Header("Démarrage")]
        public bool autoStart = true;

        public int CurrentWave { get; private set; }
        public WavePhase Phase { get; private set; } = WavePhase.Intro;
        public int RemainingToSpawn => _queue.Count + _pending.Count;

        /// <summary>(numéro de vague, phrase d'ambiance)</summary>
        public event Action<int, string> OnWaveStarted;
        public event Action<int> OnWaveCleared;
        public event Action<HostVessel> OnHostSpawned;

        private struct SpawnOrder
        {
            public HostArchetypeSO type;
            public bool elite;
        }

        private class PendingSpawn
        {
            public SpawnOrder order;
            public Vector3 position;
            public float timer;
            public GameObject marker;
        }

        private static readonly string[] WaveLines =
        {
            "",
            "Fracture leurs thorax. Vole leurs corps.",
            "Surchauffe un châssis puis arrache-toi : l'ancien corps explosera.",
            "Porteur d'Enclume : son bouclier frontal encaisse tout. Contourne-le.",
            "Écorcheurs en approche : esquive leurs traits de charge rouges."
        };

        private static readonly string[] Flavor =
        {
            "La Fosse s'emballe…",
            "Les Purificateurs affluent des trappes.",
            "Les engrenages hurlent. Ils savent que tu es là.",
            "Chaque carcasse est une promesse de corps neuf."
        };

        private readonly List<SpawnOrder> _queue = new List<SpawnOrder>();
        private readonly List<PendingSpawn> _pending = new List<PendingSpawn>();
        private float _phaseTimer;
        private float _spawnTimer;
        private bool _running;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            if (autoStart) Begin();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public void Begin()
        {
            _running = true;
            CurrentWave = 0;
            Phase = WavePhase.Intro;
            _phaseTimer = firstWaveDelay;
        }

        private void Update()
        {
            if (!_running) return;
            GreffeGameManager gm = GreffeGameManager.Instance;
            if (gm != null && gm.IsGameOver) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            UpdatePending(dt);

            if (Phase != WavePhase.Fighting)
            {
                _phaseTimer -= dt;
                if (_phaseTimer <= 0f) StartWave(CurrentWave + 1);
                return;
            }

            _spawnTimer -= dt;
            int alive = _pending.Count + CountAliveEnemies();
            int maxAlive = Mathf.Min(maxAliveBase + CurrentWave, maxAliveCap);
            if (_queue.Count > 0 && _spawnTimer <= 0f && alive < maxAlive)
            {
                Vector3 hatch = ChooseHatch();
                int group = Mathf.Min(_queue.Count, Mathf.Min(maxAlive - alive, UnityEngine.Random.Range(1, 4)));
                for (int i = 0; i < group; i++)
                {
                    SpawnOrder order = _queue[0];
                    _queue.RemoveAt(0);
                    float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    float r = UnityEngine.Random.Range(0f, 0.9f);
                    QueueSpawn(order, hatch + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
                }
                _spawnTimer = UnityEngine.Random.Range(1.2f, 2.2f);
            }

            if (_queue.Count == 0 && _pending.Count == 0 && CountAliveEnemies() == 0)
            {
                Phase = WavePhase.Cleared;
                _phaseTimer = delayBetweenWaves;
                RepairFixtures();
                OnWaveCleared?.Invoke(CurrentWave);
            }
        }

        private void StartWave(int n)
        {
            CurrentWave = n;
            Phase = WavePhase.Fighting;
            _queue.Clear();
            _queue.AddRange(ComposeWave(n));
            _spawnTimer = 0.3f;
            string line = n < WaveLines.Length ? WaveLines[n] : Flavor[UnityEngine.Random.Range(0, Flavor.Length)];
            OnWaveStarted?.Invoke(n, line);
        }

        private List<SpawnOrder> ComposeWave(int n)
        {
            var list = new List<SpawnOrder>();
            HostArchetypeSO[][] fixedWaves =
            {
                null,
                new[] { drill, drill, drill, crossbow },
                new[] { drill, crossbow, drill, drill, crossbow, drill },
                new[] { drill, anvil, drill, crossbow, drill, crossbow, drill },
                new[] { flayer, drill, crossbow, drill, anvil, drill, crossbow, flayer },
            };
            if (n < fixedWaves.Length)
            {
                foreach (HostArchetypeSO t in fixedWaves[n])
                {
                    if (t != null) list.Add(new SpawnOrder { type = t, elite = n == 4 && t == anvil });
                }
                if (list.Count > 0) return list;
            }

            // Vagues procédurales : budget pondéré.
            HostArchetypeSO[] types = { drill, crossbow, anvil, flayer };
            float[] costs = { 1f, 1.4f, 3f, 2.2f };
            float[] weights = { 4f, 3f, 1.3f, 1.8f };
            float total = 0f;
            for (int i = 0; i < weights.Length; i++) if (types[i] != null) total += weights[i];
            if (total <= 0f) return list;

            float budget = 10f + n * 2.3f;
            float eliteChance = Mathf.Min(0.35f, 0.08f + (n - 5) * 0.03f);
            int guard = 0;
            while (budget >= 1f && guard++ < 200)
            {
                float roll = UnityEngine.Random.value * total;
                int pick = 0;
                for (int i = 0; i < types.Length; i++)
                {
                    if (types[i] == null) continue;
                    pick = i;
                    roll -= weights[i];
                    if (roll <= 0f) break;
                }
                if (costs[pick] > budget || types[pick] == null) pick = drill != null ? 0 : pick;
                if (types[pick] == null) break;
                list.Add(new SpawnOrder { type = types[pick], elite = UnityEngine.Random.value < eliteChance });
                budget -= costs[pick];
            }
            return list;
        }

        private void QueueSpawn(SpawnOrder order, Vector3 position)
        {
            var p = new PendingSpawn { order = order, position = position, timer = spawnTelegraph };
            // Marqueur d'apparition : disque rouge au sol (le joueur voit d'où viendra la menace).
            p.marker = GreffeFx.CreateVisual(PrimitiveType.Cylinder, "SpawnMarker", new Color(1f, 0.23f, 0.23f, 0.45f));
            p.marker.transform.position = new Vector3(position.x, 0.04f, position.z);
            float size = order.type != null ? order.type.collisionRadius * 2.4f : 1.2f;
            p.marker.transform.localScale = new Vector3(size, 0.01f, size);
            _pending.Add(p);
        }

        private void UpdatePending(float dt)
        {
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                PendingSpawn p = _pending[i];
                p.timer -= dt;
                if (p.marker != null)
                {
                    float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 18f);
                    float k = 1f - Mathf.Clamp01(p.timer / Mathf.Max(0.01f, spawnTelegraph));
                    float size = (p.order.type != null ? p.order.type.collisionRadius * 2.4f : 1.2f) * Mathf.Lerp(0.4f, 1f, k) * pulse;
                    p.marker.transform.localScale = new Vector3(size, 0.01f, size);
                }
                if (p.timer > 0f) continue;
                _pending.RemoveAt(i);
                if (p.marker != null) Destroy(p.marker);
                Spawn(p.order, p.position);
            }
        }

        private void Spawn(SpawnOrder order, Vector3 position)
        {
            if (order.type == null) return;
            ParasiteCore core = ParasiteCore.Instance;
            Vector3 look = core != null ? GreffeBalance.FlatDirection(position, core.CurrentWorldPosition) : Vector3.back;
            if (look == Vector3.zero) look = Vector3.back;
            HostVessel h = HostFactory.Create(order.type, position, Quaternion.LookRotation(look, Vector3.up), order.elite);
            if (h == null) return;
            h.AIDamageMultiplier = 1f + Mathf.Max(0, CurrentWave - 3) * 0.05f;
            h.AISpeedMultiplier = 1f + Mathf.Min(CurrentWave, 12) * 0.015f;
            h.BeginSpawn(spawnGrowTime);
            GreffeFx.Shockwave(position, h.Radius * 2.4f, new Color(1f, 0.23f, 0.23f, 0.7f));
            OnHostSpawned?.Invoke(h);
        }

        private Vector3 ChooseHatch()
        {
            ParasiteCore core = ParasiteCore.Instance;
            Vector3 playerPos = core != null ? core.CurrentWorldPosition : Vector3.zero;
            var far = new List<Transform>();
            var all = new List<Transform>();
            foreach (Transform t in hatches)
            {
                if (t == null) continue;
                all.Add(t);
                if (GreffeBalance.FlatDistance(t.position, playerPos) > minHatchDistanceFromPlayer) far.Add(t);
            }
            List<Transform> pool = far.Count > 0 ? far : all;
            if (pool.Count == 0) return transform.position;
            Vector3 p = pool[UnityEngine.Random.Range(0, pool.Count)].position;
            p.y = 0f;
            return p;
        }

        private static int CountAliveEnemies()
        {
            int n = 0;
            foreach (HostVessel h in HostVessel.All)
            {
                if (h != null && !h.IsDead && h.Team == Team.Enemy) n++;
            }
            return n;
        }

        private static void RepairFixtures()
        {
            foreach (HostVessel h in HostVessel.All)
            {
                if (h != null && h.IsFixture) h.RepairFixture();
            }
        }
    }
}
