using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Greffe.Combat;
using Greffe.Hosts;
using Greffe.Organs;

namespace Greffe.Core
{
    /// <summary>
    /// Chef d'orchestre d'une partie : statistiques, pause, fin de partie, record, relance.
    /// Seul composant qui « fait avancer » GreffeTime (hit-stop) et GreffeFeedback (secousse).
    /// Commandes : P / Échap / Start = pause ; R = relancer (en pause ou après la mort) ;
    ///             Entrée / A / Start = recommencer sur l'écran de fin.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public class GreffeGameManager : MonoBehaviour
    {
        public static GreffeGameManager Instance { get; private set; }

        [Header("Arène")]
        public Vector3 arenaCenter = Vector3.zero;
        [Tooltip("Demi-dimensions intérieures de l'arène (m) : le Cœur ne peut jamais en sortir.")]
        public Vector2 arenaHalfExtents = new Vector2(23.75f, 14.375f);

        [Header("Références (trouvées automatiquement si vides)")]
        public ParasiteCore player;

        [Header("Fin de partie")]
        [Tooltip("Délai (temps réel) avant d'afficher l'écran de fin et d'accepter une relance.")]
        public float gameOverDelay = 1.5f;

        public int Kills { get; private set; }
        public int Grafts { get; private set; }
        public int OrgansAssimilated { get; private set; }
        public float RunTime { get; private set; }
        public bool IsGameOver { get; private set; }
        public bool GameOverPanelVisible => IsGameOver && _gameOverTimer <= 0f;
        public bool IsPaused => GreffeTime.Paused;
        public int BestWave { get; private set; }
        public int BestKills { get; private set; }
        public bool NewRecord { get; private set; }
        public int CurrentWave => WaveDirector.Instance != null ? WaveDirector.Instance.CurrentWave : 0;

        public event Action OnGameOver;
        public event Action<bool> OnPauseChanged;

        private const string BestWaveKey = "greffe_best_wave";
        private const string BestKillsKey = "greffe_best_kills";
        private float _gameOverTimer;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[GREFFE] Deux GreffeGameManager dans la scène : le second est désactivé.");
                enabled = false;
                return;
            }
            Instance = this;
            GreffeTime.ResetAll();
            BestWave = PlayerPrefs.GetInt(BestWaveKey, 0);
            BestKills = PlayerPrefs.GetInt(BestKillsKey, 0);
        }

        private void Start()
        {
            if (player == null) player = FindAnyObjectByType<ParasiteCore>();
            if (player == null)
            {
                Debug.LogWarning("[GREFFE] Aucun ParasiteCore dans la scène.");
                return;
            }
            player.OnGrafted += HandleGrafted;
            player.OnOrganAssimilated += HandleOrganAssimilated;
            player.OnDeath += HandleDeath;
        }

        private void OnDestroy()
        {
            if (player != null)
            {
                player.OnGrafted -= HandleGrafted;
                player.OnOrganAssimilated -= HandleOrganAssimilated;
                player.OnDeath -= HandleDeath;
            }
            if (Instance == this)
            {
                Instance = null;
                GreffeTime.ResetAll();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Update()
        {
            float rdt = Time.unscaledDeltaTime;
            GreffeTime.Tick(rdt);
            GreffeFeedback.Decay(rdt);

            if (IsGameOver)
            {
                if (_gameOverTimer > 0f) _gameOverTimer -= rdt;
                else if (GreffeInput.ConfirmPressed() || GreffeInput.RestartPressed()) Restart();
                return;
            }

            if (!GreffeTime.Paused) RunTime += Time.deltaTime;
            if (GreffeInput.PausePressed()) SetPaused(!GreffeTime.Paused);
            else if (GreffeTime.Paused && GreffeInput.RestartPressed()) Restart(); // R est voisin de Z (AZERTY) : jamais en pleine partie
        }

        public void SetPaused(bool paused)
        {
            if (IsGameOver || paused == GreffeTime.Paused) return;
            GreffeTime.SetPaused(paused);
            OnPauseChanged?.Invoke(paused);
        }

        /// <summary>Appelé par HostVessel à chaque destruction. Seuls les automates ennemis comptent comme victimes.</summary>
        public void NotifyHostDestroyed(HostVessel host, bool wasEnemy)
        {
            if (wasEnemy && !IsGameOver) Kills++;
        }

        public Vector3 ClampToArena(Vector3 p, float margin)
        {
            float hx = Mathf.Max(0f, arenaHalfExtents.x - margin);
            float hz = Mathf.Max(0f, arenaHalfExtents.y - margin);
            p.x = Mathf.Clamp(p.x, arenaCenter.x - hx, arenaCenter.x + hx);
            p.z = Mathf.Clamp(p.z, arenaCenter.z - hz, arenaCenter.z + hz);
            return p;
        }

        public void Restart()
        {
            GreffeTime.ResetAll();
            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0)
            {
                SceneManager.LoadScene(scene.buildIndex);
                return;
            }
#if UNITY_EDITOR
            // Scène absente des Build Settings : rechargement direct depuis l'éditeur.
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(scene.name);
#endif
        }

        private void HandleGrafted(HostVessel host)
        {
            Grafts++;
        }

        private void HandleOrganAssimilated(OrganModuleSO organ, OrganModuleSO replaced)
        {
            OrgansAssimilated++;
        }

        private void HandleDeath(string cause)
        {
            if (IsGameOver) return;
            IsGameOver = true;
            _gameOverTimer = gameOverDelay;
            if (GreffeTime.Paused) GreffeTime.SetPaused(false);
            SaveBest();
            OnGameOver?.Invoke();
        }

        /// <summary>Record = vague atteinte, puis nombre de victimes. Jamais enregistré sans au moins une victime.</summary>
        private void SaveBest()
        {
            if (Kills < 1) return;
            int wave = CurrentWave;
            if (wave > BestWave || (wave == BestWave && Kills > BestKills))
            {
                NewRecord = true;
                BestWave = wave;
                BestKills = Kills;
                PlayerPrefs.SetInt(BestWaveKey, BestWave);
                PlayerPrefs.SetInt(BestKillsKey, BestKills);
                PlayerPrefs.Save();
            }
        }
    }
}
