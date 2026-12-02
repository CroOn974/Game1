using System;
using System.Collections.Generic;
using UnityEngine;
using Greffe.Core;
using Greffe.Combat;

namespace Greffe.Hosts
{
    /// <summary>
    /// Composant universel attaché à TOUT corps parasitable (ennemi mobile, tourelle, presse...).
    /// Piloté indifféremment par AIHostDriver (IA) ou ParasiteCore (joueur) via DriveMove / DriveAim / attaques.
    ///
    /// Corrections par rapport à la première version :
    ///  - la surcharge du corps abandonné a une MÈCHE (télégraphe lisible) au lieu d'exploser instantanément ;
    ///  - ses dégâts ne touchent QUE les ennemis (filtre de camp) — plus de tir ami entre automates ;
    ///  - un corps en surcharge n'est plus greffable (on ne se re-greffe plus par erreur dans sa propre bombe) ;
    ///  - plus de plantage si « archetype » est vide (MaxIntegrity est toujours valide).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class HostVessel : MonoBehaviour
    {
        /// <summary>Registre de tous les hôtes actifs (requêtes de combat, aide à la visée, vagues).</summary>
        public static readonly List<HostVessel> All = new List<HostVessel>();

        [Header("Configuration")]
        public HostArchetypeSO archetype;
        [Tooltip("Point d'ancrage thoracique où se loge le Parasite.")]
        public Transform coreSocket;
        [Tooltip("Origine des tirs ou coups de mêlée.")]
        public Transform weaponMuzzle;
        [Tooltip("Racine des visuels : c'est elle qui grossit à l'apparition (la capsule de collision ne change pas).")]
        public Transform visualRoot;
        [Tooltip("Utile en test : rend ce châssis immédiatement parasitable.")]
        public bool startBreached = false;

        /// <summary>Multiplicateurs appliqués par WaveDirector selon la vague (l'IA devient plus dangereuse).</summary>
        public float AIDamageMultiplier { get; set; } = 1f;
        public float AISpeedMultiplier { get; set; } = 1f;

        // --- État temps réel ---------------------------------------------------------
        public Team Team { get; private set; } = Team.Enemy;
        public float CurrentIntegrity { get; private set; }
        public float MaxIntegrity { get; private set; } = 100f;
        public float CurrentHeat { get; private set; }      // 0..100
        public float SyncProgress { get; private set; }     // 0..1 (1 = organe assimilable)
        public bool IsPossessed { get; private set; }
        public bool IsBreached { get; private set; }
        public bool IsDead { get; private set; }
        public bool IsElite { get; private set; }
        public float OfflineTimer { get; private set; }
        public float FrozenTimer { get; private set; }
        public float StunTimer { get; private set; }
        public float LastDamageTime { get; private set; } = -999f;
        public float LastAttackTime { get; private set; } = -999f;
        public float LastShieldBlockTime { get; private set; } = -999f;

        public bool IsFixture => archetype != null && archetype.isFixture;
        public bool IsOffline => IsFixture && OfflineTimer > 0f;
        public bool IsOverloading => _overloadActive;
        public float OverloadProgress => _overloadActive && _overloadDuration > 0f ? 1f - Mathf.Clamp01(_overloadTimer / _overloadDuration) : 0f;
        public bool IsSpawning => _spawnTimer > 0f;
        public bool IsFrozen => FrozenTimer > 0f;
        public bool IsDisabled => FrozenTimer > 0f || StunTimer > 0f;
        public bool IsWindingUp => _windupTimer > 0f;
        public float WindupProgress => _windupMax > 0f && _windupTimer > 0f ? 1f - _windupTimer / _windupMax : 0f;
        public bool IsDashing => _dashTimer > 0f;
        public bool IsAttacking => _windupTimer > 0f || _dashTimer > 0f || _recoverTimer > 0f;
        public bool IsRecovering => _recoverTimer > 0f;
        public bool AttackReady => _attackCooldown <= 0f && !IsAttacking;
        public float NormalizedIntegrity => MaxIntegrity > 0f ? Mathf.Clamp01(CurrentIntegrity / MaxIntegrity) : 0f;
        public float NormalizedHeat => Mathf.Clamp01(CurrentHeat / 100f);
        public bool IsTargetable => !IsDead && _spawnTimer <= 0f && isActiveAndEnabled;
        public bool CanBeGrafted => !IsDead && !IsPossessed && !_overloadActive && _spawnTimer <= 0f
                                    && (IsFixture ? OfflineTimer <= 0f : IsBreached);
        public bool HasRipeOrgan => archetype != null && archetype.nativeOrganReward != null && SyncProgress >= 1f;
        public string DisplayName => archetype != null ? archetype.chassisName : name;
        public Vector3 CorePosition => coreSocket != null ? coreSocket.position : transform.position + Vector3.up;

        /// <summary>Rayon horizontal effectif (capsule × échelle).</summary>
        public float Radius
        {
            get
            {
                if (_controller == null) return 0.5f;
                Vector3 s = transform.lossyScale;
                return _controller.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z));
            }
        }

        public event Action<HostVessel> OnBreached;
        public event Action<HostVessel> OnSyncComplete;
        public event Action<HostVessel> OnVesselDestroyed;

        private CharacterController _controller;
        private ParasiteCore _occupant;
        private float _attackCooldown;
        private float _windupTimer;
        private float _windupMax;
        private Vector3 _pendingDirection;
        private float _pendingDamage;
        private bool _pendingByPlayer;
        private float _dashTimer;
        private float _recoverTimer;
        private Vector3 _dashDirection;
        private float _dashSpeed;
        private float _dashDamage;
        private Team _dashTeam;
        private readonly HashSet<HostVessel> _dashHits = new HashSet<HostVessel>();
        private bool _dashHitCore;
        private Vector3 _knockback;
        private float _spawnTimer;
        private float _spawnDuration;
        private Vector3 _baseScale = Vector3.one;
        private Vector3 _visualBaseScale = Vector3.one;
        private Vector3 _railOrigin;
        private Vector3 _railAxis = Vector3.right;
        private bool _overloadActive;
        private float _overloadTimer;
        private float _overloadDuration;
        private float _overloadHeatScale = 1f;
        private float _overloadTick;
        private Vector3 _overloadDirection;

        private static readonly Color PlayerShotColor = new Color(1f, 0.82f, 0.35f, 1f);
        private static readonly Color EnemyShotColor = new Color(1f, 0.23f, 0.23f, 1f);
        private static readonly Color SparkColor = new Color(1f, 0.83f, 0.54f, 1f); // #ffd38a, comme le prototype
        private static readonly List<HostVessel> s_meleeHits = new List<HostVessel>();

        // =============================================================================
        // Cycle de vie
        // =============================================================================
        private void Awake()
        {
            Configure(archetype);
        }

        /// <summary>
        /// (Ré)initialise le châssis à partir d'un archétype. Appelé par Awake, ou par HostFactory
        /// si l'archétype est assigné après coup.
        /// </summary>
        public void Configure(HostArchetypeSO newArchetype)
        {
            archetype = newArchetype;
            _controller = GetComponent<CharacterController>();
            if (coreSocket == null) coreSocket = transform;
            if (weaponMuzzle == null) weaponMuzzle = transform;

            MaxIntegrity = archetype != null ? Mathf.Max(1f, archetype.maxIntegrity) : 100f;
            CurrentIntegrity = MaxIntegrity;
            Team = IsFixture ? Team.Neutral : Team.Enemy;
            IsBreached = startBreached;
            _baseScale = transform.localScale;
            _visualBaseScale = visualRoot != null ? visualRoot.localScale : Vector3.one;
            _railOrigin = transform.position;
            _railAxis = transform.right;
            _railAxis.y = 0f;
            _railAxis = _railAxis.sqrMagnitude > 0.001f ? _railAxis.normalized : Vector3.right;
            _attackCooldown = UnityEngine.Random.Range(0.5f, 1.3f); // les IA n'attaquent pas toutes à la même image
        }

        private void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
        }

        private void OnDisable()
        {
            All.Remove(this);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry()
        {
            All.Clear();
        }

        private void Update()
        {
            if (IsDead) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_spawnTimer > 0f)
            {
                _spawnTimer -= dt;
                float k = _spawnDuration > 0f ? 1f - Mathf.Clamp01(_spawnTimer / _spawnDuration) : 1f;
                SetSpawnScale(_spawnTimer <= 0f ? 1f : Mathf.Lerp(0.2f, 1f, k));
                ApplyPhysics(dt);
                return;
            }

            if (FrozenTimer > 0f) FrozenTimer -= dt;
            if (StunTimer > 0f) StunTimer -= dt;
            if (_recoverTimer > 0f) _recoverTimer -= dt;
            if (_attackCooldown > 0f && !IsFrozen) _attackCooldown -= dt;
            if (OfflineTimer > 0f && !IsPossessed) OfflineTimer = Mathf.Max(0f, OfflineTimer - dt);

            if (_overloadActive)
            {
                UpdateOverload(dt);
                if (!IsDead) ApplyPhysics(dt);
                return;
            }

            UpdateThermodynamics(dt);
            if (IsDead) return;
            UpdateSync(dt);
            UpdateWindup(dt);
            if (IsDead) return;
            UpdateDash(dt);
            if (IsDead) return;
            ApplyPhysics(dt);
        }

        // =============================================================================
        // Chaleur, synchronisation
        // =============================================================================
        private void UpdateThermodynamics(float dt)
        {
            if (IsPossessed)
            {
                float since = Time.time - LastAttackTime;
                float idle = archetype != null ? archetype.idleCoolingPerSec : 17f;
                float firing = archetype != null ? archetype.firingCoolingPerSec : 4f;
                CurrentHeat = Mathf.Max(0f, CurrentHeat - (since > 0.45f ? idle : firing) * dt);

                // La surchauffe critique ronge le châssis de l'intérieur : il FAUT s'arracher à temps.
                if (CurrentHeat >= GreffeBalance.CriticalHeat)
                    TakeDamage(MaxIntegrity * GreffeBalance.CriticalHeatDrainPerSec * dt, transform.position, true, true);
            }
            else if (CurrentHeat > 0f)
            {
                CurrentHeat = Mathf.Max(0f, CurrentHeat - 20f * dt);
            }
        }

        private void UpdateSync(float dt)
        {
            if (!IsPossessed || archetype == null || archetype.nativeOrganReward == null || SyncProgress >= 1f) return;
            float since = Time.time - LastAttackTime;
            float duration = Mathf.Max(0.5f, archetype.syncDurationActive) * (since < 0.6f ? 1f : 1.73f);
            SyncProgress = Mathf.Min(1f, SyncProgress + dt / duration);
            if (SyncProgress >= 1f)
            {
                ParasiteCore core = ParasiteCore.Instance;
                bool duplicate = core != null && core.HasOrgan(archetype.nativeOrganReward);
                GreffeFeedback.Popup(duplicate ? "DOUBLON — RECYCLABLE" : "ORGANE MÛR", transform.position, new Color(0.72f, 0.64f, 1f));
                OnSyncComplete?.Invoke(this);
            }
        }

        // =============================================================================
        // Commandes (IA ou joueur)
        // =============================================================================
        /// <summary>Déplacement demandé pour CETTE image (direction monde, longueur ≤ 1).</summary>
        public void DriveMove(Vector3 worldDirection, float speedScale = 1f)
        {
            if (IsDead || archetype == null || archetype.isStationary || _overloadActive || IsSpawning || IsDisabled || IsDashing || IsRecovering) return;
            if (!_controller.enabled) return;
            worldDirection.y = 0f;
            if (worldDirection.sqrMagnitude < 0.0001f) return;
            if (worldDirection.sqrMagnitude > 1f) worldDirection.Normalize();

            // La surcadence parasitaire accélère légèrement le châssis avec la chaleur.
            float speed = IsPossessed ? archetype.playerMoveSpeed * (1f + NormalizedHeat * 0.2f) : archetype.aiMoveSpeed * AISpeedMultiplier;
            if (IsWindingUp) speed *= 0.35f;
            Vector3 delta = worldDirection * (speed * speedScale * Time.deltaTime);
            if (archetype.moveOnRailOnly) delta = _railAxis * Vector3.Dot(delta, _railAxis);
            _controller.Move(delta);
            if (archetype.moveOnRailOnly) ConstrainToRail();
        }

        /// <summary>Orientation vers la cible ou le curseur.</summary>
        public void DriveAim(Vector3 worldDirection)
        {
            if (IsDead || _overloadActive || IsDashing || IsDisabled || (archetype != null && archetype.fixedRotation)) return;
            worldDirection.y = 0f;
            if (worldDirection.sqrMagnitude < 0.0001f) return;
            Quaternion target = Quaternion.LookRotation(worldDirection.normalized, Vector3.up);
            float turn = archetype == null ? 720f : (IsPossessed ? archetype.turnSpeed : archetype.aiTurnSpeed);
            if (IsWindingUp && !IsPossessed) turn *= 0.35f; // l'IA s'engage dans son attaque : esquivable
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turn * Time.deltaTime);
        }

        /// <summary>Attaque native déclenchée par le joueur. Renvoie vrai si l'attaque part (pour les organes).</summary>
        public bool TryPlayerAttack(Vector3 aimDirection, float damageMultiplier = 1f, float heatMultiplier = 1f)
        {
            if (IsDead || archetype == null || !IsPossessed || _attackCooldown > 0f || IsAttacking || IsDisabled) return false;

            float h = NormalizedHeat;
            // Plus le châssis chauffe : plus de dégâts, cadence plus rapide... et une bombe plus grosse à l'éjection.
            _attackCooldown = archetype.attackCooldown * (1f - 0.35f * h);
            LastAttackTime = Time.time;
            CurrentHeat = Mathf.Min(100f, CurrentHeat + archetype.heatPerAttack * heatMultiplier);
            float damage = archetype.attackDamage * damageMultiplier * (1f + 0.6f * h);

            Vector3 dir = archetype.fixedRotation ? transform.forward : Flatten(aimDirection, transform.forward);
            if (archetype.playerWindup > 0f) BeginWindup(dir, damage, archetype.playerWindup, true);
            else ExecuteAttack(dir, damage, true);
            return true;
        }

        /// <summary>L'IA amorce une attaque télégraphiée vers <paramref name="targetPosition"/>.</summary>
        public bool BeginAIAttack(Vector3 targetPosition)
        {
            if (IsDead || archetype == null || IsPossessed || Team != Team.Enemy || _attackCooldown > 0f
                || IsAttacking || IsDisabled || IsSpawning || _overloadActive) return false;

            Vector3 dir = GreffeBalance.FlatDirection(transform.position, targetPosition);
            if (dir == Vector3.zero) dir = transform.forward;
            // Thorax fracturé : l'automate frappe moins souvent (fenêtre lisible pour la greffe).
            float cooldown = archetype.aiAttackCooldown * (IsBreached ? 1.4f : 1f) * UnityEngine.Random.Range(0.85f, 1.2f);
            _attackCooldown = cooldown + archetype.aiWindup;
            float damage = archetype.aiAttackDamage * AIDamageMultiplier * (IsElite ? 1.25f : 1f);
            BeginWindup(dir, damage, archetype.aiWindup, false);
            return true;
        }

        /// <summary>
        /// Pendant le télégraphe, l'IA suit sa cible... puis fige sa visée 0,16 s avant de frapper :
        /// c'est ce qui rend l'attaque esquivable. Le coup de zone (Slam) part toujours droit devant.
        /// </summary>
        public void TrackAITarget(Vector3 targetPosition)
        {
            if (IsPossessed || _windupTimer <= 0.16f || archetype == null || archetype.attackStyle == HostAttackStyle.Slam) return;
            Vector3 dir = GreffeBalance.FlatDirection(transform.position, targetPosition);
            if (dir != Vector3.zero) _pendingDirection = dir;
        }

        private void BeginWindup(Vector3 direction, float damage, float duration, bool byPlayer)
        {
            _pendingDirection = direction;
            _pendingDamage = damage;
            _pendingByPlayer = byPlayer;
            _windupMax = Mathf.Max(0.01f, duration);
            _windupTimer = _windupMax;
        }

        private void UpdateWindup(float dt)
        {
            if (_windupTimer <= 0f) return;
            if (IsDisabled)
            {
                _windupTimer = 0f; // gel / étourdissement : l'attaque est annulée
                return;
            }
            _windupTimer -= dt;
            if (_windupTimer <= 0f)
            {
                _windupTimer = 0f;
                // L'IA frappe dans la direction verrouillée au début du télégraphe ; le joueur frappe où il vise.
                Vector3 dir = _pendingByPlayer ? transform.forward : _pendingDirection;
                ExecuteAttack(dir, _pendingDamage, _pendingByPlayer);
            }
        }

        private void ExecuteAttack(Vector3 direction, float damage, bool byPlayer)
        {
            if (archetype == null) return;
            Team attackerTeam = byPlayer ? Team.Player : Team.Enemy;
            string killer = archetype.killerText;
            Vector3 origin = transform.position;

            switch (archetype.attackStyle)
            {
                case HostAttackStyle.MeleeDrill:
                {
                    // Portée mesurée depuis le BORD du châssis (comme dans le prototype).
                    float range = Radius + (byPlayer ? archetype.attackRange : archetype.aiAttackReach + 0.25f);
                    float halfAngle = byPlayer ? archetype.meleeHalfAngle : 57f;
                    s_meleeHits.Clear();
                    int hits = CombatUtils.DamageCone(origin, direction, range, halfAngle, damage, attackerTeam, this, killer, s_meleeHits);

                    // Lisibilité (comme le prototype) : la mèche crache des étincelles à chaque coup, même dans le vide,
                    // et chaque impact en projette une gerbe. Sans ça, un coup de foreuse raté ne se voit pas du tout.
                    Vector3 fwd = Flatten(direction, transform.forward);
                    Vector3 tip = origin + Vector3.up * 0.5f + fwd * (Radius + 0.45f);
                    if (UnityEngine.Random.value < (byPlayer ? 0.75f : 0.5f)) GreffeFx.Sparks(tip, fwd, 1, SparkColor, 35f, 5f);
                    for (int i = 0; i < s_meleeHits.Count; i++)
                    {
                        HostVessel victim = s_meleeHits[i];
                        if (victim == null) continue;
                        Vector3 impact = victim.transform.position + Vector3.up * 0.55f - fwd * victim.Radius;
                        GreffeFx.Sparks(impact, -fwd, byPlayer ? 3 : 2, SparkColor, 70f, 6.5f);
                    }
                    s_meleeHits.Clear();
                    if (byPlayer && hits > 0) GreffeFeedback.Shake(0.02f);
                    break;
                }

                case HostAttackStyle.Projectile:
                {
                    float speed = byPlayer ? archetype.projectileSpeed : archetype.aiProjectileSpeed;
                    float spread = archetype.projectileSpread;
                    Vector3 shotDir = Quaternion.Euler(0f, UnityEngine.Random.Range(-spread, spread), 0f) * direction;
                    Vector3 muzzle = weaponMuzzle != null && weaponMuzzle != transform
                        ? weaponMuzzle.position
                        : origin + Vector3.up * 0.7f + direction * (Radius + 0.2f);
                    GreffeProjectile.Spawn(muzzle, shotDir * speed, damage, attackerTeam, this,
                                           byPlayer ? PlayerShotColor : EnemyShotColor, byPlayer ? 0.16f : 0.2f, 0, 1.4f, killer);
                    break;
                }

                case HostAttackStyle.Slam:
                {
                    float radius = byPlayer ? archetype.playerSlamRadius : archetype.slamRadius;
                    Vector3 center = origin + direction * (Radius + archetype.slamForwardOffset);
                    int hits = 0;
                    foreach (HostVessel victim in CombatUtils.HostilesInRadius(center, radius, attackerTeam, this))
                    {
                        victim.TakeDamage(damage, center, archetype.isFixture); // la Presse ignore les boucliers
                        victim.ApplyKnockback(GreffeBalance.FlatDirection(center, victim.transform.position) * 9.5f);
                        hits++;
                    }
                    if (!byPlayer) CombatUtils.TryHitExposedCore(center, radius, killer);
                    GreffeFx.Shockwave(center, radius, byPlayer ? new Color(1f, 0.83f, 0.54f, 0.85f) : new Color(1f, 0.42f, 0.29f, 0.85f));
                    if (byPlayer)
                    {
                        GreffeFeedback.Shake(archetype.isFixture ? 0.55f : 0.32f);
                        if (hits > 0) GreffeTime.HitStop(archetype.isFixture ? 0.07f : 0.05f);
                    }
                    else
                    {
                        GreffeFeedback.Shake(0.12f);
                        _recoverTimer = 0.4f; // l'automate reste planté après son coup : fenêtre de contre-attaque
                    }
                    break;
                }

                case HostAttackStyle.Dash:
                    _dashDirection = direction;
                    _dashSpeed = byPlayer ? archetype.dashSpeed : archetype.aiDashSpeed;
                    _dashTimer = byPlayer ? archetype.dashDuration : archetype.aiDashDuration;
                    _dashDamage = damage;
                    _dashTeam = attackerTeam;
                    _dashHits.Clear();
                    _dashHitCore = false;
                    transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
                    break;
            }
        }

        private void UpdateDash(float dt)
        {
            if (_dashTimer <= 0f) return;
            _dashTimer -= dt;
            if (_controller.enabled) _controller.Move(_dashDirection * (_dashSpeed * dt) + Vector3.down * (2f * dt));

            foreach (HostVessel victim in CombatUtils.HostilesInRadius(transform.position, Radius + 0.3f, _dashTeam, this))
            {
                if (_dashHits.Add(victim)) victim.TakeDamage(_dashDamage, transform.position);
            }
            if (_dashTeam == Team.Enemy && !_dashHitCore)
            {
                _dashHitCore = CombatUtils.TryHitExposedCore(transform.position, Radius + 0.2f, archetype != null ? archetype.killerText : null);
            }
        }

        // =============================================================================
        // Greffe & éjection
        // =============================================================================
        /// <summary>Le Parasite s'ancre dans ce corps. <paramref name="fullRegen"/> : organe recyclé → 100 % d'intégrité.</summary>
        public void OnGrafted(ParasiteCore parasite, bool fullRegen = false)
        {
            IsPossessed = true;
            _occupant = parasite;
            Team = Team.Player;
            IsBreached = true;
            _overloadActive = false;
            OfflineTimer = 0f;
            FrozenTimer = 0f;
            StunTimer = 0f;
            _windupTimer = 0f;
            _dashTimer = 0f;
            _knockback = Vector3.zero;
            SyncProgress = 0f;
            _attackCooldown = 0.12f;
            // Une greffe à chaud restaure un tampon d'intégrité pour laisser le joueur profiter du corps.
            float floor = fullRegen ? 1f : GreffeBalance.GraftHpFloor;
            CurrentIntegrity = Mathf.Max(CurrentIntegrity, MaxIntegrity * floor);
        }

        /// <summary>
        /// Le Parasite s'arrache violemment de ce corps : il devient une bombe à retardement dont la puissance
        /// dépend de sa chaleur (×1 à froid, ×2,2 à 100 %). Il reste dans le camp du joueur pour ne blesser que les ennemis.
        /// </summary>
        public void OnAbandonedAndOverload(Vector3 launchDirection)
        {
            IsPossessed = false;
            _occupant = null;
            Team = Team.Player;
            _windupTimer = 0f;
            _dashTimer = 0f;
            _overloadActive = true;
            _overloadHeatScale = 1f + NormalizedHeat * 1.2f;
            _overloadDuration = archetype != null ? Mathf.Max(0.05f, archetype.overloadFuse) : 0.35f;
            _overloadTimer = _overloadDuration;
            _overloadTick = 0f;
            _overloadDirection = Flatten(launchDirection, transform.forward);
            // La Foreuse abandonnée fonce dans la direction du saut (vers les ennemis que l'on vise).
            if (archetype != null && archetype.overloadType == EjectionOverloadType.ForwardTorpedo)
                transform.rotation = Quaternion.LookRotation(_overloadDirection, Vector3.up);
            else if (!IsFixture && archetype != null && !archetype.isStationary)
                _knockback = -_overloadDirection * 4f; // recul : le Cœur s'arrache dans un sens, le corps part dans l'autre
        }

        private void UpdateOverload(float dt)
        {
            _overloadTimer -= dt;
            EjectionOverloadType type = archetype != null ? archetype.overloadType : EjectionOverloadType.RadialBlast;
            switch (type)
            {
                case EjectionOverloadType.ForwardTorpedo:
                {
                    bool hitWall = false;
                    if (_controller.enabled)
                    {
                        float speed = archetype != null ? archetype.torpedoSpeed : 13f;
                        CollisionFlags flags = _controller.Move(_overloadDirection * (speed * dt) + Vector3.down * (2f * dt));
                        hitWall = (flags & CollisionFlags.Sides) != 0;
                    }
                    bool hitEnemy = CombatUtils.NearestHostile(transform.position, Radius + 0.4f, Team.Player, this) != null;
                    if (hitWall || hitEnemy || _overloadTimer <= 0f) Detonate();
                    break;
                }

                case EjectionOverloadType.SawWhirl:
                    transform.Rotate(0f, 900f * dt, 0f);
                    _overloadTick -= dt;
                    if (_overloadTick <= 0f)
                    {
                        _overloadTick += 0.25f;
                        CombatUtils.DamageRadius(transform.position, archetype.whirlRadius, archetype.whirlTickDamage * _overloadHeatScale,
                                                 Team.Player, this, true);
                    }
                    if (_overloadTimer <= 0f) Detonate();
                    break;

                case EjectionOverloadType.MagneticImplosion:
                {
                    float pullRadius = (archetype != null ? archetype.overloadRadius : 3f) * 1.8f;
                    foreach (HostVessel e in CombatUtils.HostilesInRadius(transform.position, pullRadius, Team.Player, this))
                        e.ApplyKnockback(GreffeBalance.FlatDirection(e.transform.position, transform.position) * (40f * dt));
                    if (_overloadTimer <= 0f) Detonate();
                    break;
                }

                default:
                    if (_overloadTimer <= 0f) Detonate();
                    break;
            }
        }

        private void Detonate()
        {
            if (IsDead) return;
            _overloadActive = false;
            Vector3 c = transform.position;
            float radius = archetype != null ? archetype.overloadRadius : 3f;
            float damage = (archetype != null ? archetype.overloadDamage : 50f) * _overloadHeatScale;

            foreach (HostVessel e in CombatUtils.HostilesInRadius(c, radius, Team.Player, this))
            {
                e.TakeDamage(damage, c, true);
                e.ApplyKnockback(GreffeBalance.FlatDirection(c, e.transform.position) * 9f);
            }
            GreffeFx.Explosion(c, radius, new Color(1f, 0.55f, 0.15f, 0.85f));
            GreffeFeedback.Shake(0.35f + 0.3f * (_overloadHeatScale - 1f));

            if (archetype != null)
            {
                if (archetype.overloadType == EjectionOverloadType.ShrapnelNova)
                {
                    int n = Mathf.Max(1, archetype.shrapnelCount);
                    for (int i = 0; i < n; i++)
                    {
                        float a = i * Mathf.PI * 2f / n;
                        Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        GreffeProjectile.Spawn(c + Vector3.up * 0.7f + dir * Radius, dir * 22.5f, archetype.shrapnelDamage * _overloadHeatScale,
                                               Team.Player, this, PlayerShotColor, 0.13f, 1, 0.5f);
                    }
                }
                else if (archetype.overloadType == EjectionOverloadType.MoltenPool)
                {
                    HazardZone.Spawn(c, archetype.moltenRadius, archetype.moltenDps * _overloadHeatScale, archetype.moltenDuration,
                                     Team.Player, new Color(1f, 0.45f, 0.1f, 0.55f));
                }
            }

            if (IsFixture) GoOffline();
            else DestroyVessel();
        }

        /// <summary>Machine du décor : mise hors ligne (au lieu d'être détruite), réparée entre les vagues.</summary>
        private void GoOffline()
        {
            ParasiteCore occupant = IsPossessed ? _occupant : null;
            IsPossessed = false;
            _occupant = null;
            Team = Team.Neutral;
            OfflineTimer = archetype != null ? archetype.fixtureOfflineTime : 9f;
            CurrentIntegrity = MaxIntegrity;
            CurrentHeat = 0f;
            SyncProgress = 0f;
            _windupTimer = 0f;
            _dashTimer = 0f;
            _overloadActive = false;
            GreffeFx.Explosion(transform.position, Radius * 1.6f, new Color(0.6f, 0.64f, 0.68f, 0.7f));
            GreffeFeedback.Popup("HORS LIGNE", transform.position, new Color(0.6f, 0.64f, 0.68f));
            if (occupant != null) occupant.ForceEmergencyEject(this);
        }

        /// <summary>Fracture immédiatement le thorax (scènes de test, événements scénarisés).</summary>
        public void ForceBreach()
        {
            if (IsDead || IsFixture || IsPossessed || IsBreached) return;
            IsBreached = true;
            OnBreached?.Invoke(this);
        }

        /// <summary>Remet une machine du décor en état (appelé par WaveDirector entre deux vagues).</summary>
        public void RepairFixture()
        {
            if (!IsFixture || IsDead) return;
            CurrentIntegrity = MaxIntegrity;
            if (!IsPossessed && !_overloadActive)
            {
                OfflineTimer = 0f;
                CurrentHeat = 0f;
            }
        }

        // =============================================================================
        // Dégâts
        // =============================================================================
        public void TakeDamage(float amount, Vector3 hitOrigin, bool ignoreShield = false, bool selfInflicted = false)
        {
            if (IsDead || amount <= 0f || IsSpawning) return;
            if (IsFixture && !IsPossessed) return;          // machine du décor : invulnérable tant qu'elle n'est pas pilotée
            if (_overloadActive && !selfInflicted) return;   // une bombe amorcée ne se désamorce pas

            if (!ignoreShield && archetype != null && archetype.hasFrontalShield)
            {
                Vector3 toHit = GreffeBalance.FlatDirection(transform.position, hitOrigin);
                if (toHit != Vector3.zero && Vector3.Angle(transform.forward, toHit) <= archetype.shieldHalfAngle)
                {
                    // Bouclier frontal : il faut contourner le Porteur d'Enclume... ou s'en servir une fois greffé.
                    amount *= IsPossessed ? 0.3f : 0.25f;
                    LastShieldBlockTime = Time.time;
                }
            }

            CurrentIntegrity -= amount;
            if (!selfInflicted) LastDamageTime = Time.time;

            if (Team == Team.Enemy && !IsBreached && CurrentIntegrity > 0f && NormalizedIntegrity <= BreachThreshold())
            {
                IsBreached = true;
                StunTimer = Mathf.Max(StunTimer, 0.6f); // le thorax s'ouvre : courte fenêtre pour viser
                _windupTimer = 0f;
                GreffeFeedback.Popup("BRÈCHE !", transform.position, new Color(0.29f, 0.95f, 0.82f));
                OnBreached?.Invoke(this);
            }

            if (CurrentIntegrity > 0f) return;
            CurrentIntegrity = 0f;

            if (IsFixture)
            {
                GoOffline();
                return;
            }

            if (IsPossessed && _occupant != null)
            {
                // Le joueur a laissé son corps mourir : explosion d'urgence (plus faible) puis éjection forcée.
                ParasiteCore occupant = _occupant;
                IsPossessed = false;
                _occupant = null;
                float hs = 1f + NormalizedHeat * 1.2f;
                float r = (archetype != null ? archetype.overloadRadius : 3f) * 0.8f;
                float d = (archetype != null ? archetype.overloadDamage : 50f) * 0.6f * hs;
                Vector3 c = transform.position;
                DestroyVessel();
                CombatUtils.DamageRadius(c, r, d, Team.Player, this, true);
                GreffeFx.Explosion(c, r, new Color(1f, 0.4f, 0.15f, 0.85f));
                GreffeFeedback.Shake(0.5f);
                occupant.ForceEmergencyEject(this);
                return;
            }

            DestroyVessel();
        }

        private float BreachThreshold()
        {
            float t = archetype != null ? archetype.breachHealthThreshold : GreffeBalance.DefaultBreachThreshold;
            ParasiteCore core = ParasiteCore.Instance;
            if (core != null) t = Mathf.Max(t, core.BreachThresholdOverride); // ex. Mèche Hélicoïdale : 55 %
            return t;
        }

        private void DestroyVessel()
        {
            if (IsDead) return;
            IsDead = true;
            _overloadActive = false;
            _windupTimer = 0f;
            _dashTimer = 0f;
            OnVesselDestroyed?.Invoke(this);
            GreffeGameManager gm = GreffeGameManager.Instance;
            if (gm != null) gm.NotifyHostDestroyed(this, Team == Team.Enemy);
            GreffeFx.Explosion(transform.position, Radius * 1.4f, new Color(0.35f, 0.3f, 0.28f, 0.8f));
            if (_controller != null) _controller.enabled = false;
            Destroy(gameObject, 0.05f); // différé : les requêtes en cours dans cette image restent valides
        }

        // =============================================================================
        // Effets de contrôle
        // =============================================================================
        public void ApplyKnockback(Vector3 impulse)
        {
            if (IsDead || IsPossessed || archetype == null || archetype.isStationary || archetype.moveOnRailOnly) return;
            float mass = 1f;
            switch (archetype.weightClass)
            {
                case HostWeightClass.Medium: mass = 1.5f; break;
                case HostWeightClass.Heavy: mass = 3f; break;
                case HostWeightClass.Fixture: mass = 100f; break;
            }
            impulse.y = 0f;
            _knockback += impulse / mass;
        }

        public void Freeze(float seconds)
        {
            if (IsDead || IsPossessed) return;
            FrozenTimer = Mathf.Max(FrozenTimer, seconds);
            _windupTimer = 0f;
            _dashTimer = 0f;
        }

        public void Stun(float seconds)
        {
            if (IsDead || IsPossessed) return;
            StunTimer = Mathf.Max(StunTimer, seconds);
            _windupTimer = 0f;
        }

        /// <summary>Version élite : +80 % d'intégrité, +20 % de taille.</summary>
        public void MakeElite()
        {
            if (IsElite) return;
            IsElite = true;
            MaxIntegrity *= 1.8f;
            CurrentIntegrity = MaxIntegrity;
            _baseScale *= 1.2f;
            transform.localScale = _baseScale; // la capsule de collision grandit aussi
        }

        /// <summary>Apparition par une trappe : grossit et reste inerte / intouchable pendant <paramref name="duration"/>.</summary>
        public void BeginSpawn(float duration)
        {
            _spawnDuration = Mathf.Max(0.01f, duration);
            _spawnTimer = _spawnDuration;
            SetSpawnScale(0.2f);
        }

        private void SetSpawnScale(float k)
        {
            if (visualRoot != null) visualRoot.localScale = _visualBaseScale * k;
            else transform.localScale = _baseScale * k;
        }

        // =============================================================================
        // Physique
        // =============================================================================
        private void ApplyPhysics(float dt)
        {
            if (_controller == null || !_controller.enabled) return;
            Vector3 move = Vector3.down * (4f * dt); // gravité simple : garde le châssis au sol
            if (_knockback.sqrMagnitude > 0.0001f)
            {
                move += _knockback * dt;
                _knockback = Vector3.Lerp(_knockback, Vector3.zero, 1f - Mathf.Exp(-8f * dt));
            }
            if (archetype != null && archetype.moveOnRailOnly) move = Vector3.down * (4f * dt);
            _controller.Move(move);
        }

        private void ConstrainToRail()
        {
            if (archetype == null) return;
            Vector3 offset = transform.position - _railOrigin;
            float along = Mathf.Clamp(Vector3.Dot(offset, _railAxis), -archetype.railHalfLength, archetype.railHalfLength);
            Vector3 target = _railOrigin + _railAxis * along;
            target.y = transform.position.y;
            Vector3 correction = target - transform.position;
            if (correction.sqrMagnitude > 0.000001f) _controller.Move(correction);
        }

        private static Vector3 Flatten(Vector3 v, Vector3 fallback)
        {
            v.y = 0f;
            if (v.sqrMagnitude < 0.0001f)
            {
                v = fallback;
                v.y = 0f;
            }
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }
    }
}
