using System;
using System.Collections.Generic;
using UnityEngine;
using Greffe.Hosts;
using Greffe.Organs;
using Greffe.Combat;

namespace Greffe.Core
{
    public enum ParasiteState
    {
        ExposedCrawling,  // Cœur à nu au sol (rapide mais meurt en un coup, fluide vital limité)
        AimingRipOut,     // Bullet-time : prépare l'arrachage (depuis un châssis ou depuis le sol)
        BallisticFlight,  // Propulsé comme un harpon organique (invulnérable, traverse les châssis)
        GraftedInHost,    // Ancré dans le thorax d'un HostVessel
        Dead
    }

    /// <summary>
    /// Contrôleur central du joueur : le Cœur-Moteur vivant.
    /// Gère l'éjection balistique, le ralenti tactique (bullet-time), l'aide à la visée, la greffe à chaud,
    /// le fluide vital du Cœur à nu et les Organes (3 emplacements).
    ///
    /// Corrections par rapport à la première version :
    ///  - le Cœur à nu meurt réellement quand son fluide vital est épuisé (4,5 s, temps réel) ;
    ///  - entrées compatibles nouvel Input System / ancien Input Manager (GreffeInput) ;
    ///  - aide à la visée + léger guidage du vol vers l'hôte verrouillé ;
    ///  - le temps est piloté par GreffeTime (pause, hit-stop et bullet-time ne se marchent plus dessus) ;
    ///  - un organe en double est « recyclé » : la greffe suivante restaure 100 % d'intégrité.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public class ParasiteCore : MonoBehaviour
    {
        /// <summary>Le Parasite actif (lu par l'IA, la caméra, le HUD...).</summary>
        public static ParasiteCore Instance { get; private set; }

        [Header("Cœur à nu")]
        public float exposedCrawlSpeed = GreffeBalance.CrawlSpeed;
        [Tooltip("Survie du Cœur hors de tout châssis (s, temps réel : le bullet-time ne la prolonge pas).")]
        public float maxExposedSurvivalTime = GreffeBalance.VitalMax;
        [Tooltip("Rayon de la « hitbox » du Cœur (m).")]
        public float coreRadius = 0.225f;
        [Tooltip("Si décoché, le fluide vital ne s'écoule qu'après la première greffe (pratique dans une scène de test).")]
        public bool vitalDrainBeforeFirstGraft = false;

        [Header("Éjection balistique & greffe (Rip-Out)")]
        public float ballisticLaunchSpeed = GreffeBalance.FlightSpeed;
        public float maxBallisticDistance = GreffeBalance.FlightRange;
        [Tooltip("Marge de capture ajoutée au rayon de l'hôte (m).")]
        public float graftCaptureMargin = 0.3f;
        [Tooltip("Hauteur du vol au-dessus du sol (m).")]
        public float flightHeight = 0.6f;
        [Tooltip("Correction de trajectoire vers l'hôte verrouillé (degrés/s).")]
        public float homingTurnRate = 515f;
        [Range(0.01f, 1f)]
        public float ripOutBulletTimeScale = GreffeBalance.BulletTimeScale;
        [Tooltip("Durée max de la visée depuis un châssis (s, temps réel).")]
        public float maxAimFromHost = GreffeBalance.AimMaxFromHost;
        [Tooltip("Durée max de la visée depuis le sol (s, temps réel).")]
        public float maxAimFromGround = GreffeBalance.AimMaxFromGround;
        [Tooltip("Mémoire tampon de la touche d'éjection (s) : une pression un peu trop tôt n'est pas perdue.")]
        public float inputBufferTime = 0.2f;

        [Header("Aide à la visée")]
        public bool aimAssist = true;
        [Tooltip("Écart angulaire max (degrés) pour verrouiller un hôte qui n'est pas sous le curseur.")]
        public float aimAssistAngle = 20f;
        [Tooltip("Tolérance latérale autour de l'axe de visée (m).")]
        public float aimAssistLateral = 0.65f;
        [Tooltip("Tolérance autour du curseur (m).")]
        public float aimAssistCursor = 0.6f;

        [Header("Build RPG — Greffons (un par emplacement)")]
        public List<OrganModuleSO> equippedOrgans = new List<OrganModuleSO>(3);

        [Header("Références")]
        public Camera gameplayCamera;
        public Renderer coreVisualRenderer;
        [Tooltip("Ligne de visée pendant le bullet-time (créée automatiquement si vide).")]
        public LineRenderer aimLine;
        [Tooltip("Châssis dans lequel le Cœur démarre (greffe silencieuse). Peut rester vide.")]
        public HostVessel startingHost;

        // =============================================================================
        // État public
        // =============================================================================
        public ParasiteState CurrentState { get; private set; } = ParasiteState.ExposedCrawling;
        public HostVessel CurrentHost { get; private set; }
        /// <summary>Hôte verrouillé par l'aide à la visée (null si aucun).</summary>
        public HostVessel AimTarget { get; private set; }
        /// <summary>Direction finale du saut (vers AimTarget s'il existe).</summary>
        public Vector3 AimDirection { get; private set; } = Vector3.forward;
        public float VitalFluid { get; private set; }
        public float VitalNormalized => maxExposedSurvivalTime > 0f ? Mathf.Clamp01(VitalFluid / maxExposedSurvivalTime) : 0f;
        public float AimTimeRemaining { get; private set; }
        public float AimTimeNormalized => Mathf.Clamp01(AimTimeRemaining / Mathf.Max(0.01f, _aimTimeMax));
        /// <summary>Un organe en double a été recyclé : la prochaine greffe restaure 100 % d'intégrité.</summary>
        public bool RecycleCharged { get; private set; }
        public string DeathCause { get; private set; } = "";
        public bool IsDead => CurrentState == ParasiteState.Dead;
        public bool IsInsideHost => CurrentHost != null && (CurrentState == ParasiteState.GraftedInHost || CurrentState == ParasiteState.AimingRipOut);
        public bool IsAiming => CurrentState == ParasiteState.AimingRipOut;
        public bool IsAirborne => CurrentState == ParasiteState.BallisticFlight;
        /// <summary>Cœur hors de tout châssis et au sol (rampe ou vise depuis le sol).</summary>
        public bool IsExposed => !IsDead && !IsInsideHost && !IsAirborne;
        /// <summary>Un seul coup suffit à le tuer.</summary>
        public bool IsVulnerable => IsExposed && _invulnTimer <= 0f;
        public float CoreRadius => coreRadius;
        public Vector3 CurrentWorldPosition => IsInsideHost ? CurrentHost.transform.position : transform.position;
        /// <summary>Point visé par l'IA : le châssis possédé, sinon le Cœur lui-même.</summary>
        public Vector3 TargetPosition => CurrentWorldPosition;
        public float TargetRadius => IsInsideHost ? CurrentHost.Radius : coreRadius;
        public float FlightRange => maxBallisticDistance * FlightRangeMultiplier;

        // --- Modificateurs cumulés des organes ---
        public float DamageMultiplier
        {
            get { float m = 1f; for (int i = 0; i < equippedOrgans.Count; i++) if (equippedOrgans[i] != null) m *= equippedOrgans[i].attackDamageMultiplier; return m; }
        }
        public float HeatMultiplier
        {
            get { float m = 1f; for (int i = 0; i < equippedOrgans.Count; i++) if (equippedOrgans[i] != null) m *= equippedOrgans[i].heatGenerationMultiplier; return m; }
        }
        public float FlightRangeMultiplier
        {
            get { float m = 1f; for (int i = 0; i < equippedOrgans.Count; i++) if (equippedOrgans[i] != null) m *= equippedOrgans[i].flightRangeMultiplier; return m; }
        }
        public float FlightSpeedMultiplier
        {
            get { float m = 1f; for (int i = 0; i < equippedOrgans.Count; i++) if (equippedOrgans[i] != null) m *= equippedOrgans[i].flightSpeedMultiplier; return m; }
        }
        public int ExtraWallBounces
        {
            get { int n = 0; for (int i = 0; i < equippedOrgans.Count; i++) if (equippedOrgans[i] != null) n += equippedOrgans[i].extraWallBounces; return n; }
        }
        public float FlightContactDamage
        {
            get { float d = 0f; for (int i = 0; i < equippedOrgans.Count; i++) if (equippedOrgans[i] != null) d = Mathf.Max(d, equippedOrgans[i].flightContactDamage); return d; }
        }
        /// <summary>Seuil de brèche imposé aux ennemis par les organes (0 = aucun).</summary>
        public float BreachThresholdOverride
        {
            get { float t = 0f; for (int i = 0; i < equippedOrgans.Count; i++) if (equippedOrgans[i] != null) t = Mathf.Max(t, equippedOrgans[i].breachThresholdOverride); return t; }
        }

        // --- Événements (HUD, statistiques, sons...) ---
        public event Action<HostVessel> OnGrafted;                           // greffe réussie (hors greffe silencieuse)
        public event Action<HostVessel> OnRipOut;                            // arrachage volontaire
        public event Action<OrganModuleSO, OrganModuleSO> OnOrganAssimilated; // (nouvel organe, organe remplacé ou null)
        public event Action<OrganModuleSO> OnOrganRecycled;                   // doublon recyclé
        public event Action OnEmergencyEject;                                 // châssis détruit avec le Cœur dedans
        public event Action OnLanded;                                         // fin de vol sans hôte : à nu !
        public event Action<string> OnDeath;                                  // cause de la mort

        // =============================================================================
        // Interne
        // =============================================================================
        private static readonly Color DangerColor = new Color(1f, 0.23f, 0.23f);
        private static readonly Color CoreColor = new Color(1f, 0.18f, 0.3f);
        private static readonly Color VoltColor = new Color(0.72f, 0.64f, 1f);
        private static readonly Color LockColor = new Color(0.29f, 0.95f, 0.82f);

        private CharacterController _controller;
        private float _ripBuffer;
        private float _leapCooldown;
        private float _invulnTimer;
        private float _aimTimeMax = 1f;
        private Vector3 _hopVelocity;
        private float _hopTimer;
        private bool _hasGraftedOnce;

        private Vector3 _rawAimDirection = Vector3.forward;
        private Vector3 _aimPoint;
        private bool _aimFromCursor;

        private Vector3 _flightDir = Vector3.forward;
        private float _flightSpeed;
        private float _flightMaxDistance;
        private float _flightTraveled;
        private int _flightBounces;
        private HostVessel _flightTarget;
        private readonly HashSet<HostVessel> _flightHits = new HashSet<HostVessel>();

        // =============================================================================
        // Cycle de vie
        // =============================================================================
        private void Awake()
        {
            if (Instance != null && Instance != this)
                Debug.LogWarning("[GREFFE] Plusieurs ParasiteCore dans la scène : seul le dernier est suivi par l'IA et la caméra.");
            Instance = this;
            _controller = GetComponent<CharacterController>();
            if (gameplayCamera == null) gameplayCamera = Camera.main;
            VitalFluid = maxExposedSurvivalTime;
            SanitizeOrgans();
            EnsureAimLine();
        }

        private void Start()
        {
            if (startingHost != null && !startingHost.IsDead && CurrentHost == null) GraftInto(startingHost, true);
        }

        private void OnDisable()
        {
            if (CurrentState == ParasiteState.AimingRipOut) GreffeTime.ClearBulletTime();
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

        private void Update()
        {
            GreffeTime.Tick(Time.unscaledDeltaTime); // sans effet si GreffeGameManager l'a déjà fait cette image
            if (IsDead || GreffeTime.Paused)
            {
                if (aimLine != null && IsDead) aimLine.enabled = false;
                return;
            }
            GreffeGameManager gm = GreffeGameManager.Instance;
            if (gm != null && gm.IsGameOver) return;

            float dt = Time.deltaTime;
            float rdt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

            if (GreffeInput.RipPressed()) _ripBuffer = inputBufferTime;
            else _ripBuffer = Mathf.Max(0f, _ripBuffer - rdt);
            _leapCooldown = Mathf.Max(0f, _leapCooldown - dt);
            _invulnTimer = Mathf.Max(0f, _invulnTimer - dt);

            Vector3 move = CameraRelative(GreffeInput.Move());
            ComputeRawAim();

            switch (CurrentState)
            {
                case ParasiteState.GraftedInHost: UpdateGrafted(move); break;
                case ParasiteState.AimingRipOut: UpdateAiming(move, dt, rdt); break;
                case ParasiteState.BallisticFlight: UpdateFlight(dt); break;
                case ParasiteState.ExposedCrawling: UpdateExposed(move, dt); break;
            }
            UpdateAimLine();
        }

        // =============================================================================
        // États
        // =============================================================================
        private void UpdateGrafted(Vector3 move)
        {
            HostVessel h = CurrentHost;
            if (h == null || h.IsDead)
            {
                ForceEmergencyEject(h);
                return;
            }
            DriveHost(h, move, true);
            FollowHost();
            if (_ripBuffer > 0f) StartAim();
        }

        private void UpdateAiming(Vector3 move, float dt, float rdt)
        {
            AimTimeRemaining -= rdt;
            if (CurrentHost != null)
            {
                if (CurrentHost.IsDead)
                {
                    ForceEmergencyEject(CurrentHost);
                    return;
                }
                DriveHost(CurrentHost, move, false);
                FollowHost();
            }
            else
            {
                if (DrainVital(rdt)) return; // temps réel : le ralenti ne prolonge pas la survie
                Crawl(move, dt);
            }
            UpdateAimAssist();
            if (!GreffeInput.RipHeld() || AimTimeRemaining <= 0f) Launch();
        }

        private void UpdateExposed(Vector3 move, float dt)
        {
            if (DrainVital(dt)) return;
            Crawl(move, dt);
            if (_ripBuffer > 0f && _leapCooldown <= 0f) StartAim();
        }

        private void DriveHost(HostVessel h, Vector3 move, bool allowAttack)
        {
            h.DriveAim(_rawAimDirection);
            h.DriveMove(move);
            if (!allowAttack || !GreffeInput.AttackHeld()) return;
            if (!h.TryPlayerAttack(_rawAimDirection, DamageMultiplier, HeatMultiplier)) return;
            for (int i = 0; i < equippedOrgans.Count; i++)
            {
                if (equippedOrgans[i] != null) equippedOrgans[i].OnHostAttack(this, h, _rawAimDirection);
            }
        }

        private void Crawl(Vector3 move, float dt)
        {
            if (!_controller.enabled) _controller.enabled = true;
            Vector3 velocity = move * exposedCrawlSpeed;
            if (_hopTimer > 0f)
            {
                _hopTimer -= dt;
                velocity += _hopVelocity;
            }
            velocity.y = -9.81f;
            _controller.Move(velocity * dt);
            if (move.sqrMagnitude > 0.01f)
            {
                Quaternion target = Quaternion.LookRotation(new Vector3(move.x, 0f, move.z), Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, target, 800f * dt);
            }
            KeepInsideArena();
        }

        /// <summary>Renvoie vrai si le Cœur vient de mourir d'épuisement.</summary>
        private bool DrainVital(float amount)
        {
            if (!_hasGraftedOnce && !vitalDrainBeforeFirstGraft) return false;
            VitalFluid -= amount;
            if (VitalFluid > 0f) return false;
            VitalFluid = 0f;
            Kill("Fluide vital épuisé : le Cœur s'est desséché hors de tout châssis.");
            return true;
        }

        private void FollowHost()
        {
            if (CurrentHost != null) transform.position = CurrentHost.transform.position;
        }

        // =============================================================================
        // Visée & bullet-time
        // =============================================================================
        private void StartAim()
        {
            _ripBuffer = 0f;
            bool fromHost = CurrentHost != null;
            CurrentState = ParasiteState.AimingRipOut;
            _aimTimeMax = fromHost ? maxAimFromHost : maxAimFromGround;
            AimTimeRemaining = _aimTimeMax;
            AimTarget = null;
            GreffeTime.SetBulletTime(ripOutBulletTimeScale);
            UpdateAimAssist();
        }

        /// <summary>Direction brute : souris (projetée sur le sol) ou stick droit de la manette.</summary>
        private void ComputeRawAim()
        {
            Vector3 origin = CurrentWorldPosition;
            Vector2 mouse = GreffeInput.MouseScreenPosition(); // bascule en mode souris si elle bouge
            Vector2 pad = GreffeInput.GamepadAim();            // bascule en mode manette si le stick droit bouge

            if (GreffeInput.UsingGamepad)
            {
                if (pad.sqrMagnitude > 0.01f)
                {
                    Vector3 dir = CameraRelative(pad);
                    if (dir.sqrMagnitude > 0.0001f) _rawAimDirection = dir.normalized;
                }
                _aimFromCursor = false;
                _aimPoint = origin + _rawAimDirection * (FlightRange * 0.7f);
                return;
            }

            if (gameplayCamera == null) gameplayCamera = Camera.main;
            if (gameplayCamera == null) return;
            Ray ray = gameplayCamera.ScreenPointToRay(new Vector3(mouse.x, mouse.y, 0f));
            Plane ground = new Plane(Vector3.up, new Vector3(0f, origin.y, 0f));
            if (!ground.Raycast(ray, out float enter)) return;
            _aimPoint = ray.GetPoint(enter);
            _aimFromCursor = true;
            Vector3 d = _aimPoint - origin;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0004f) _rawAimDirection = d.normalized;
        }

        /// <summary>
        /// Aide à la visée : verrouille l'hôte greffable le plus proche de l'axe visé (ou sous le curseur),
        /// à portée et en ligne de vue. Même algorithme que le prototype web.
        /// </summary>
        private void UpdateAimAssist()
        {
            Vector3 origin = CurrentWorldPosition;
            Vector3 aim = _rawAimDirection;
            aim.y = 0f;
            if (aim.sqrMagnitude < 0.0001f) aim = IsInsideHost ? CurrentHost.transform.forward : transform.forward;
            aim.y = 0f;
            aim = aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector3.forward;

            HostVessel best = null;
            if (aimAssist)
            {
                float range = FlightRange;
                float bestScore = float.MaxValue;
                foreach (HostVessel h in HostVessel.All)
                {
                    if (h == null || h == CurrentHost || !h.CanBeGrafted) continue;
                    Vector3 to = h.transform.position - origin;
                    to.y = 0f;
                    float d = to.magnitude;
                    if (d < 0.001f || d > range + h.Radius) continue;
                    float angle = Vector3.Angle(aim, to);
                    if (angle > 90f) continue;
                    float lateral = Mathf.Sin(angle * Mathf.Deg2Rad) * d;
                    bool onCursor = _aimFromCursor && GreffeBalance.FlatDistance(_aimPoint, h.transform.position) < h.Radius + aimAssistCursor;
                    if (!onCursor && angle > aimAssistAngle && lateral > h.Radius + aimAssistLateral) continue;
                    if (!CombatUtils.HasLineOfSight(origin + Vector3.up * flightHeight, h.transform.position + Vector3.up * flightHeight)) continue;
                    float score = onCursor ? -1f : angle * Mathf.Deg2Rad + (d / range) * 0.25f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = h;
                    }
                }
            }
            AimTarget = best;
            AimDirection = best != null ? GreffeBalance.FlatDirection(origin, best.transform.position) : aim;
            if (AimDirection == Vector3.zero) AimDirection = aim;
        }

        // =============================================================================
        // Arrachage & vol balistique
        // =============================================================================
        private void Launch()
        {
            UpdateAimAssist();
            Vector3 dir = AimDirection;
            GreffeTime.ClearBulletTime();

            HostVessel old = CurrentHost != null && !CurrentHost.IsDead ? CurrentHost : null;
            Vector3 start = transform.position;
            if (old != null)
            {
                start = SafeLaunchPoint(old.transform.position, dir, old.Radius * 0.6f);
                RipOut(old, dir);
            }

            CurrentHost = null;
            _controller.enabled = false; // en vol : déplacement manuel (traverse les châssis, pas les murs)
            transform.position = start;
            transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            SetCoreVisible(true);

            CurrentState = ParasiteState.BallisticFlight;
            _flightDir = dir;
            _flightSpeed = ballisticLaunchSpeed * FlightSpeedMultiplier;
            _flightMaxDistance = FlightRange;
            _flightTraveled = 0f;
            _flightBounces = ExtraWallBounces;
            _flightHits.Clear();
            _flightTarget = AimTarget;
            GreffeFeedback.Shake(0.18f);
        }

        private void RipOut(HostVessel old, Vector3 dir)
        {
            // Synchronisation à 100 % : on emporte l'organe natif du châssis.
            if (old.HasRipeOrgan) AssimilateOrgan(old.archetype.nativeOrganReward);
            for (int i = 0; i < equippedOrgans.Count; i++)
            {
                if (equippedOrgans[i] != null) equippedOrgans[i].OnEjectedFromHost(this, old, dir);
            }
            old.OnAbandonedAndOverload(dir); // l'ancien corps devient une bombe proportionnelle à sa chaleur
            OnRipOut?.Invoke(old);
        }

        /// <summary>Point de départ du vol, sans jamais commencer à l'intérieur d'un mur.</summary>
        private Vector3 SafeLaunchPoint(Vector3 from, Vector3 dir, float distance)
        {
            Vector3 origin = from + Vector3.up * flightHeight;
            if (CombatUtils.SweepWorld(origin, dir * distance, coreRadius, out RaycastHit hit))
                distance = Mathf.Max(0f, hit.distance - 0.05f);
            return from + dir * distance;
        }

        private void UpdateFlight(float dt)
        {
            if (dt <= 0f) return;

            // Léger guidage vers la cible verrouillée (compense ses déplacements).
            if (_flightTarget != null && _flightTarget.CanBeGrafted)
            {
                Vector3 desired = GreffeBalance.FlatDirection(transform.position, _flightTarget.transform.position);
                if (desired != Vector3.zero)
                    _flightDir = Vector3.RotateTowards(_flightDir, desired, homingTurnRate * Mathf.Deg2Rad * dt, 0f);
            }

            float contactDamage = FlightContactDamage;
            float remaining = _flightSpeed * dt;
            while (remaining > 0f)
            {
                float step = Mathf.Min(0.25f, remaining);
                remaining -= step;

                Vector3 origin = transform.position + Vector3.up * flightHeight;
                if (CombatUtils.SweepWorld(origin, _flightDir * step, coreRadius * 0.9f, out RaycastHit wall))
                {
                    float advance = Mathf.Max(0f, wall.distance - 0.02f);
                    transform.position += _flightDir * advance;
                    _flightTraveled += advance;
                    if (_flightBounces > 0)
                    {
                        // Tendon Élastique : rebond sur le mur.
                        _flightBounces--;
                        Vector3 n = wall.normal;
                        n.y = 0f;
                        n = n.sqrMagnitude > 0.0001f ? n.normalized : -_flightDir;
                        _flightDir = Vector3.Reflect(_flightDir, n);
                        _flightDir.y = 0f;
                        _flightDir = _flightDir.sqrMagnitude > 0.0001f ? _flightDir.normalized : -n;
                        _flightTarget = null;
                        transform.rotation = Quaternion.LookRotation(_flightDir, Vector3.up);
                        GreffeFeedback.Shake(0.08f);
                        continue;
                    }
                    Land();
                    return;
                }

                transform.position += _flightDir * step;
                _flightTraveled += step;

                HostVessel graftable = FindGraftableAt(transform.position);
                if (graftable != null)
                {
                    GraftInto(graftable, false);
                    return;
                }

                if (contactDamage > 0f)
                {
                    foreach (HostVessel e in CombatUtils.HostilesInRadius(transform.position, 0.35f, Team.Player, null))
                    {
                        if (_flightHits.Add(e)) e.TakeDamage(contactDamage, transform.position, true);
                    }
                }

                if (_flightTraveled >= _flightMaxDistance || IsOutsideArena(transform.position))
                {
                    Land();
                    return;
                }
            }
        }

        private HostVessel FindGraftableAt(Vector3 position)
        {
            foreach (HostVessel h in HostVessel.All)
            {
                if (h == null || !h.CanBeGrafted) continue;
                float reach = h.Radius + coreRadius + graftCaptureMargin;
                if (GreffeBalance.FlatDistance(position, h.transform.position) <= reach) return h;
            }
            return null;
        }

        private void Land()
        {
            CurrentState = ParasiteState.ExposedCrawling;
            _flightTarget = null;
            _leapCooldown = 0.2f;
            Teleport(ClampToArena(transform.position));
            _controller.enabled = true;
            GreffeFeedback.Popup("À NU !", transform.position, DangerColor);
            OnLanded?.Invoke();
        }

        // =============================================================================
        // Greffe, éjection d'urgence, mort
        // =============================================================================
        /// <summary>
        /// S'ancre dans un châssis. <paramref name="silent"/> : greffe de départ (sans effets, sans organes,
        /// sans consommer le recyclage). Ne vérifie PAS CanBeGrafted : c'est à l'appelant de le faire.
        /// </summary>
        public void GraftInto(HostVessel host, bool silent)
        {
            if (host == null || host.IsDead || IsDead) return;
            GreffeTime.ClearBulletTime();
            CurrentHost = host;
            CurrentState = ParasiteState.GraftedInHost;
            AimTarget = null;
            _flightTarget = null;
            _hopTimer = 0f;
            _controller.enabled = false;
            SetCoreVisible(false);
            transform.position = host.transform.position;

            bool regen = RecycleCharged && !silent;
            if (regen) RecycleCharged = false;
            host.OnGrafted(this, regen);
            VitalFluid = maxExposedSurvivalTime;
            _hasGraftedOnce = true;
            if (silent) return;

            GreffeTime.HitStop(0.085f);
            GreffeFeedback.Shake(0.35f);
            GreffeFx.Shockwave(host.transform.position, host.Radius * 2.6f, new Color(CoreColor.r, CoreColor.g, CoreColor.b, 0.8f));
            GreffeFeedback.Popup(regen ? "GREFFE — CHÂSSIS RÉGÉNÉRÉ !" : "GREFFE !", host.transform.position, CoreColor);
            for (int i = 0; i < equippedOrgans.Count; i++)
            {
                if (equippedOrgans[i] != null) equippedOrgans[i].OnGraftedIntoHost(this, host);
            }
            OnGrafted?.Invoke(host);
        }

        /// <summary>Le châssis possédé a été détruit (ou mis hors ligne) : le Cœur est éjecté, brièvement invulnérable.</summary>
        public void ForceEmergencyEject(HostVessel from)
        {
            if (IsDead) return;
            GreffeTime.ClearBulletTime();
            Vector3 position = from != null ? from.transform.position : transform.position;
            CurrentHost = null;
            CurrentState = ParasiteState.ExposedCrawling;
            AimTarget = null;
            _flightTarget = null;
            _invulnTimer = GreffeBalance.EmergencyInvulnerability;
            _leapCooldown = 0.12f;
            float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            _hopVelocity = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 7f; // petit bond aléatoire hors de l'épave
            _hopTimer = 0.18f;
            Teleport(ClampToArena(position));
            _controller.enabled = true;
            SetCoreVisible(true);
            GreffeFeedback.Popup("CHÂSSIS DÉTRUIT !", position, DangerColor);
            OnEmergencyEject?.Invoke();
        }

        /// <summary>Un coup ennemi atteint le Cœur à nu : un seul suffit (sauf en vol ou pendant l'invulnérabilité).</summary>
        public void TakeExposedHit(string killerText)
        {
            if (!IsVulnerable) return;
            Kill(string.IsNullOrEmpty(killerText) ? "Le Cœur-Moteur a été écrasé à découvert." : killerText);
        }

        public void Kill(string cause)
        {
            if (IsDead) return;
            CurrentState = ParasiteState.Dead;
            DeathCause = cause ?? "";
            CurrentHost = null;
            AimTarget = null;
            _flightTarget = null;
            GreffeTime.ClearBulletTime();
            GreffeFeedback.Shake(1f);
            GreffeFx.Explosion(transform.position, 1.6f, new Color(CoreColor.r, CoreColor.g, CoreColor.b, 0.9f));
            SetCoreVisible(false);
            if (aimLine != null) aimLine.enabled = false;
            Debug.Log("[GREFFE] Fin de la run : " + DeathCause);
            OnDeath?.Invoke(DeathCause);
        }

        // =============================================================================
        // Organes
        // =============================================================================
        /// <summary>Équipe un organe (remplace celui du même emplacement). Un doublon est recyclé.</summary>
        public void AssimilateOrgan(OrganModuleSO newOrgan)
        {
            if (newOrgan == null) return;
            if (equippedOrgans.Contains(newOrgan))
            {
                RecycleCharged = true;
                GreffeFeedback.Popup("ORGANE RECYCLÉ — PROCHAINE GREFFE À 100 %", CurrentWorldPosition, VoltColor);
                OnOrganRecycled?.Invoke(newOrgan);
                return;
            }

            OrganModuleSO replaced = null;
            int index = -1;
            for (int i = 0; i < equippedOrgans.Count; i++)
            {
                if (equippedOrgans[i] != null && equippedOrgans[i].slotType == newOrgan.slotType)
                {
                    index = i;
                    break;
                }
            }
            if (index >= 0)
            {
                replaced = equippedOrgans[index];
                equippedOrgans[index] = newOrgan;
            }
            else
            {
                equippedOrgans.Add(newOrgan);
            }
            GreffeFeedback.Popup("+ " + newOrgan.organName, CurrentWorldPosition, VoltColor);
            OnOrganAssimilated?.Invoke(newOrgan, replaced);
        }

        public OrganModuleSO GetOrgan(OrganSlotType slot)
        {
            for (int i = 0; i < equippedOrgans.Count; i++)
            {
                if (equippedOrgans[i] != null && equippedOrgans[i].slotType == slot) return equippedOrgans[i];
            }
            return null;
        }

        public bool HasOrgan(OrganModuleSO organ)
        {
            return organ != null && equippedOrgans.Contains(organ);
        }

        /// <summary>Retire les cases vides et garantit un seul organe par emplacement (le dernier l'emporte).</summary>
        private void SanitizeOrgans()
        {
            var bySlot = new Dictionary<OrganSlotType, OrganModuleSO>();
            foreach (OrganModuleSO o in equippedOrgans)
            {
                if (o != null) bySlot[o.slotType] = o;
            }
            equippedOrgans.Clear();
            foreach (OrganSlotType slot in new[] { OrganSlotType.Ventricle, OrganSlotType.Ganglion, OrganSlotType.ThermalGland })
            {
                if (bySlot.TryGetValue(slot, out OrganModuleSO o)) equippedOrgans.Add(o);
            }
        }

        // =============================================================================
        // Utilitaires
        // =============================================================================
        /// <summary>Convertit une entrée 2D (haut = haut de l'écran) en direction monde selon l'orientation de la caméra.</summary>
        private Vector3 CameraRelative(Vector2 input)
        {
            if (input.sqrMagnitude < 0.0001f) return Vector3.zero;
            if (gameplayCamera == null) gameplayCamera = Camera.main;
            Vector3 forward = Vector3.forward;
            if (gameplayCamera != null)
            {
                Transform cam = gameplayCamera.transform;
                forward = cam.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.0001f)
                {
                    forward = cam.up; // caméra parfaitement verticale
                    forward.y = 0f;
                }
            }
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);
            Vector3 v = right * input.x + forward * input.y;
            return v.sqrMagnitude > 1f ? v.normalized : v;
        }

        private void Teleport(Vector3 position)
        {
            // Un CharacterController actif écraserait la nouvelle position : on le coupe le temps du déplacement.
            bool wasEnabled = _controller.enabled;
            _controller.enabled = false;
            transform.position = position;
            _controller.enabled = wasEnabled;
        }

        private Vector3 ClampToArena(Vector3 p)
        {
            GreffeGameManager gm = GreffeGameManager.Instance;
            return gm != null ? gm.ClampToArena(p, coreRadius) : p;
        }

        private bool IsOutsideArena(Vector3 p)
        {
            Vector3 c = ClampToArena(p);
            return (c.x - p.x) * (c.x - p.x) + (c.z - p.z) * (c.z - p.z) > 0.0001f;
        }

        private void KeepInsideArena()
        {
            if (IsOutsideArena(transform.position)) Teleport(ClampToArena(transform.position));
        }

        private void SetCoreVisible(bool visible)
        {
            if (coreVisualRenderer != null) coreVisualRenderer.enabled = visible;
        }

        private void EnsureAimLine()
        {
            if (aimLine != null) return;
            GameObject go = new GameObject("AimLine");
            go.transform.SetParent(transform, false);
            aimLine = go.AddComponent<LineRenderer>();
            aimLine.useWorldSpace = true;
            aimLine.positionCount = 2;
            aimLine.widthMultiplier = 0.09f;
            aimLine.numCapVertices = 4;
            aimLine.sharedMaterial = GreffeFx.GetMaterial(Color.white);
            aimLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            aimLine.receiveShadows = false;
            aimLine.enabled = false;
        }

        private void UpdateAimLine()
        {
            if (aimLine == null) return;
            bool show = CurrentState == ParasiteState.AimingRipOut;
            aimLine.enabled = show;
            if (!show) return;
            Vector3 origin = CurrentWorldPosition + Vector3.up * flightHeight;
            float length = AimTarget != null
                ? GreffeBalance.FlatDistance(origin, AimTarget.transform.position)
                : FlightRange;
            Color c = AimTarget != null ? LockColor : CoreColor;
            aimLine.startColor = c;
            aimLine.endColor = new Color(c.r, c.g, c.b, AimTarget != null ? 0.9f : 0.2f);
            aimLine.SetPosition(0, origin);
            aimLine.SetPosition(1, origin + AimDirection * length);
        }
    }
}
