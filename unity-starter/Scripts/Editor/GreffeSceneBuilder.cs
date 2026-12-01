using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Greffe.Combat;
using Greffe.Core;
using Greffe.Hosts;
using Greffe.Organs;
using Greffe.UI;

namespace Greffe.EditorTools
{
    /// <summary>
    /// Menu « Greffe > Construire la scène » : fabrique en UN clic une arène greybox jouable, fidèle au prototype web.
    ///  1. crée les 4 organes et les 6 châssis manquants dans Assets/_Game/Data (valeurs du prototype, 1 m = 40 px) ;
    ///  2. crée une scène neuve : sol, murs, piliers, rail, trappes, lumière, caméra, Parasite, systèmes de jeu ;
    ///  3. l'enregistre dans Assets/_Game/Scenes et l'ajoute aux Build Settings.
    /// Relancer le menu reconstruit la scène (après confirmation) mais CONSERVE les fiches existantes et leurs réglages.
    /// Pour revenir aux valeurs du prototype : « Greffe > Réinitialiser les données ».
    /// </summary>
    public static class GreffeSceneBuilder
    {
        private const string RootFolder = "Assets/_Game";
        private const string HostsFolder = RootFolder + "/Data/Hosts";
        private const string OrgansFolder = RootFolder + "/Data/Organs";
        private const string MaterialsFolder = RootFolder + "/Greybox/Materials";
        private const string ScenesFolder = RootFolder + "/Scenes";
        private const string ScenePath = ScenesFolder + "/Greffe_Strate1_Arene.unity";

        /// <summary>Conversion d'une position du prototype (pixels, y vers le bas) en position Unity (mètres, plan XZ centré).</summary>
        private static Vector3 P(float px, float py)
        {
            return new Vector3((px - 1000f) / 40f, 0f, (625f - py) / 40f);
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
        }

        // =============================================================================
        // Menus
        // =============================================================================
        [MenuItem("Greffe/Construire la scène", false, 0)]
        public static void BuildScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Greffe", "Quitte le mode Play avant de construire la scène.", "OK");
                return;
            }
            if (System.IO.File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Greffe",
                    "La scène " + ScenePath + " existe déjà.\n\n" +
                    "La reconstruire efface les modifications faites DANS cette scène.\n" +
                    "Tes réglages de châssis et d'organes (" + RootFolder + "/Data) sont conservés.",
                    "Reconstruire", "Annuler"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            try
            {
                EditorUtility.DisplayProgressBar("Greffe", "Organes et châssis…", 0.2f);
                OrganSet organs = CreateOrUpdateOrgans(false); // false : les fiches existantes ne sont pas touchées
                HostSet hosts = CreateOrUpdateHosts(organs, false);

                EditorUtility.DisplayProgressBar("Greffe", "Matériaux…", 0.4f);
                MaterialSet mats = CreateOrUpdateMaterials();

                EditorUtility.DisplayProgressBar("Greffe", "Arène…", 0.6f);
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                BuildLighting();
                BuildArena(mats);
                Transform[] hatches = BuildHatches(mats);
                Camera cam = BuildCamera();
                ParasiteCore core = BuildPlayer(mats, cam);
                BuildGameSystems(hosts, hatches, core);
                BuildSpawnPoints(hosts);

                EditorUtility.DisplayProgressBar("Greffe", "Enregistrement…", 0.9f);
                EnsureFolder(ScenesFolder);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AddSceneToBuildSettings(ScenePath);
                AssetDatabase.SaveAssets();
                Selection.activeGameObject = core.gameObject;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            EditorUtility.DisplayDialog("Greffe",
                "Scène construite : " + ScenePath + "\n\n" +
                "Appuie sur Play pour jouer.\n\n" +
                "ZQSD/WASD : bouger — Souris : viser — Clic gauche : attaquer\n" +
                "Espace ou clic droit MAINTENU : bullet-time — RELÂCHÉ : arrachage + greffe\n" +
                "P / Échap : pause — R : relancer (en pause)\n\n" +
                "Astuce : si les touches ne répondent pas, clique une fois dans la vue Game " +
                "(elle doit avoir le focus du clavier).",
                "C'est parti !");
        }

        [MenuItem("Greffe/Réinitialiser les données (valeurs du prototype)", false, 20)]
        public static void ResetData()
        {
            if (!EditorUtility.DisplayDialog("Greffe",
                    "Remettre les 6 châssis et les 4 organes de " + RootFolder + "/Data aux valeurs du prototype ?\n\n" +
                    "Tes réglages personnels dans ces fiches seront écrasés (les fiches manquantes sont recréées).",
                    "Réinitialiser", "Annuler"))
                return;
            CreateOrUpdateHosts(CreateOrUpdateOrgans(true), true);
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("Greffe", "Données réinitialisées dans " + RootFolder + "/Data.", "OK");
        }

        // =============================================================================
        // Données : organes
        // =============================================================================
        private struct OrganSet
        {
            public HelicalDrillOrganSO helix;
            public VoltaicVentricleOrganSO voltaic;
            public ElasticTendonOrganSO tendon;
            public CryoViscousOrganSO cryo;
        }

        private static OrganSet CreateOrUpdateOrgans(bool overwrite)
        {
            EnsureFolder(OrgansFolder);
            var set = new OrganSet();

            set.helix = Ensure<HelicalDrillOrganSO>(OrgansFolder + "/Organ_MecheHelicoidale.asset", overwrite, o =>
            {
                o.organName = "Mèche Hélicoïdale";
                o.slotType = OrganSlotType.Ventricle;
                o.effectDescription = "+30 % de dégâts. Les thorax se fracturent dès 55 % d'intégrité.";
                o.uiColor = Hex("#c9843a");
                ResetModifiers(o);
                o.attackDamageMultiplier = 1.3f;
                o.breachThresholdOverride = 0.55f;
            });

            set.voltaic = Ensure<VoltaicVentricleOrganSO>(OrgansFolder + "/Organ_VentriculeVoltaique.asset", overwrite, o =>
            {
                o.organName = "Ventricule Voltaïque";
                o.slotType = OrganSlotType.Ventricle;
                o.effectDescription = "Chaque attaque lance un arc électrique sur l'ennemi le plus proche.";
                o.uiColor = Hex("#b8a4ff");
                ResetModifiers(o);
                o.arcRadius = 7f;
                o.arcDamage = 12f;
                o.arcCooldown = 0.28f;
                o.heatBonus = 0.75f;
            });

            set.tendon = Ensure<ElasticTendonOrganSO>(OrgansFolder + "/Organ_TendonElastique.asset", overwrite, o =>
            {
                o.organName = "Tendon Élastique";
                o.slotType = OrganSlotType.Ganglion;
                o.effectDescription = "Saut : +40 % de portée, rebondit sur les murs et lacère les ennemis traversés.";
                o.uiColor = Hex("#ff2e4c");
                ResetModifiers(o);
                o.flightRangeMultiplier = 1.4f;
                o.flightSpeedMultiplier = 1.15f;
                o.extraWallBounces = 1;
                o.flightContactDamage = 18f;
            });

            set.cryo = Ensure<CryoViscousOrganSO>(OrgansFolder + "/Organ_LiquideCryoVisqueux.asset", overwrite, o =>
            {
                o.organName = "Liquide Cryo-Visqueux";
                o.slotType = OrganSlotType.ThermalGland;
                o.effectDescription = "Chaque greffe gèle les ennemis proches (1,5 s). -25 % de chaleur générée.";
                o.uiColor = Hex("#9be8ff");
                ResetModifiers(o);
                o.heatGenerationMultiplier = 0.75f;
                o.freezeRadius = 5.5f;
                o.freezeDuration = 1.5f;
                o.freezeDamage = 12f;
            });

            return set;
        }

        private static void ResetModifiers(OrganModuleSO o)
        {
            o.attackDamageMultiplier = 1f;
            o.heatGenerationMultiplier = 1f;
            o.flightRangeMultiplier = 1f;
            o.flightSpeedMultiplier = 1f;
            o.extraWallBounces = 0;
            o.flightContactDamage = 0f;
            o.breachThresholdOverride = 0f;
        }

        // =============================================================================
        // Données : châssis (valeurs du prototype converties : 1 m = 40 px)
        // =============================================================================
        private struct HostSet
        {
            public HostArchetypeSO drill, crossbow, anvil, flayer, railTurret, press;
        }

        private static HostSet CreateOrUpdateHosts(OrganSet organs, bool overwrite)
        {
            EnsureFolder(HostsFolder);
            var set = new HostSet();

            // --- Larve-Foreuse ---------------------------------------------------------
            set.drill = Ensure<HostArchetypeSO>(HostsFolder + "/Host_LarveForeuse.asset", overwrite, a =>
            {
                a.chassisName = "Larve-Foreuse";
                a.description = "Châssis minier léger. Abandonné, il devient une torpille qui fonce droit devant.";
                a.weightClass = HostWeightClass.Light;
                a.greyboxShape = HostGreyboxShape.Drill;
                a.collisionRadius = 0.55f;
                a.bodyColor = Hex("#7a4f2a");
                a.trimColor = Hex("#c9843a");
                a.killerText = "Broyé par une Larve-Foreuse pendant que le Cœur était à nu.";
                a.maxIntegrity = 110f;
                a.breachHealthThreshold = 0.4f;
                a.isFixture = false;
                a.hasFrontalShield = false;
                a.aiMoveSpeed = 3.75f;
                a.playerMoveSpeed = 5.875f;
                a.turnSpeed = 1375f;
                a.aiTurnSpeed = 515f;
                a.isStationary = false;
                a.fixedRotation = false;
                a.moveOnRailOnly = false;
                a.attackStyle = HostAttackStyle.MeleeDrill;
                a.attackDamage = 7f;
                a.attackCooldown = 0.09f;
                a.attackRange = 1.55f;
                a.meleeHalfAngle = 46f;
                a.playerWindup = 0f;
                a.heatPerAttack = 1.9f;
                a.aiAttackDamage = 11f;
                a.aiAttackCooldown = 0.85f;
                a.aiWindup = 0.3f;
                a.aiAttackReach = 0.75f;
                a.aiPreferredDistance = 0f;
                a.overloadType = EjectionOverloadType.ForwardTorpedo;
                a.overloadFuse = 0.85f;
                a.overloadDamage = 70f;
                a.overloadRadius = 3.125f;
                a.torpedoSpeed = 14f;
                a.nativeOrganReward = organs.helix;
                a.syncDurationActive = 7.7f;
            });

            // --- Sentinelle Arbalète ----------------------------------------------------
            set.crossbow = Ensure<HostArchetypeSO>(HostsFolder + "/Host_SentinelleArbalete.asset", overwrite, a =>
            {
                a.chassisName = "Sentinelle Arbalète";
                a.description = "Tireuse à distance. Abandonnée, elle projette une couronne d'éclats.";
                a.weightClass = HostWeightClass.Light;
                a.greyboxShape = HostGreyboxShape.Crossbow;
                a.collisionRadius = 0.5f;
                a.bodyColor = Hex("#46505e");
                a.trimColor = Hex("#a9bccf");
                a.killerText = "Cloué au sol par un carreau de Sentinelle.";
                a.maxIntegrity = 90f;
                a.breachHealthThreshold = 0.4f;
                a.isFixture = false;
                a.hasFrontalShield = false;
                a.aiMoveSpeed = 2.875f;
                a.playerMoveSpeed = 5.375f;
                a.turnSpeed = 1375f;
                a.aiTurnSpeed = 458f;
                a.isStationary = false;
                a.fixedRotation = false;
                a.moveOnRailOnly = false;
                a.attackStyle = HostAttackStyle.Projectile;
                a.attackDamage = 24f;
                a.attackCooldown = 0.3f;
                a.heatPerAttack = 7.5f;
                a.projectileSpeed = 28.75f;
                a.projectileSpread = 0f;
                a.aiAttackDamage = 14f;
                a.aiAttackCooldown = 1.8f;
                a.aiWindup = 0.55f;
                a.aiPreferredDistance = 8.25f;
                a.aiProjectileSpeed = 15f;
                a.overloadType = EjectionOverloadType.ShrapnelNova;
                a.overloadFuse = 0.3f;
                a.overloadDamage = 30f;
                a.overloadRadius = 2f;
                a.shrapnelCount = 14;
                a.shrapnelDamage = 24f;
                a.nativeOrganReward = organs.voltaic;
                a.syncDurationActive = 7.7f;
            });

            // --- Porteur d'Enclume -------------------------------------------------------
            set.anvil = Ensure<HostArchetypeSO>(HostsFolder + "/Host_PorteurEnclume.asset", overwrite, a =>
            {
                a.chassisName = "Porteur d'Enclume";
                a.description = "Colosse à bouclier frontal. Abandonné, il laisse une flaque de métal en fusion.";
                a.weightClass = HostWeightClass.Heavy;
                a.greyboxShape = HostGreyboxShape.Anvil;
                a.collisionRadius = 0.775f;
                a.bodyColor = Hex("#3b3f45");
                a.trimColor = Hex("#b08d57");
                a.killerText = "Écrasé sous l'enclume d'un Porteur.";
                a.maxIntegrity = 280f;
                a.breachHealthThreshold = 0.4f;
                a.isFixture = false;
                a.hasFrontalShield = true;
                a.shieldHalfAngle = 60f;
                a.aiMoveSpeed = 2.05f;
                a.playerMoveSpeed = 4.125f;
                a.turnSpeed = 630f;
                a.aiTurnSpeed = 126f;
                a.isStationary = false;
                a.fixedRotation = false;
                a.moveOnRailOnly = false;
                a.attackStyle = HostAttackStyle.Slam;
                a.attackDamage = 60f;
                a.attackCooldown = 0.8f;
                a.playerWindup = 0.18f;
                a.heatPerAttack = 20f;
                a.playerSlamRadius = 2.875f;
                a.slamForwardOffset = 1f;
                a.aiAttackDamage = 30f;
                a.aiAttackCooldown = 2.3f;
                a.aiWindup = 0.8f;
                a.aiAttackReach = 1.75f;
                a.slamRadius = 2.5f;
                a.overloadType = EjectionOverloadType.MoltenPool;
                a.overloadFuse = 0.42f;
                a.overloadDamage = 90f;
                a.overloadRadius = 4.375f;
                a.moltenRadius = 3.25f;
                a.moltenDps = 30f;
                a.moltenDuration = 3.5f;
                a.nativeOrganReward = organs.cryo;
                a.syncDurationActive = 7.7f;
            });

            // --- Écorcheur d'Horloge -----------------------------------------------------
            set.flayer = Ensure<HostArchetypeSO>(HostsFolder + "/Host_EcorcheurHorloge.asset", overwrite, a =>
            {
                a.chassisName = "Écorcheur d'Horloge";
                a.description = "Prédateur rapide qui charge en ligne droite. Abandonné, il tournoie comme une scie.";
                a.weightClass = HostWeightClass.Light;
                a.greyboxShape = HostGreyboxShape.Flayer;
                a.collisionRadius = 0.475f;
                a.bodyColor = Hex("#5a2f2a");
                a.trimColor = Hex("#e0b25a");
                a.killerText = "Lacéré par un Écorcheur d'Horloge.";
                a.maxIntegrity = 120f;
                a.breachHealthThreshold = 0.4f;
                a.isFixture = false;
                a.hasFrontalShield = false;
                a.aiMoveSpeed = 4.75f;
                a.playerMoveSpeed = 6.625f;
                a.turnSpeed = 1375f;
                a.aiTurnSpeed = 690f;
                a.isStationary = false;
                a.fixedRotation = false;
                a.moveOnRailOnly = false;
                a.attackStyle = HostAttackStyle.Dash;
                a.attackDamage = 30f;
                a.attackCooldown = 0.42f;
                a.heatPerAttack = 12f;
                a.dashSpeed = 33.75f;
                a.dashDuration = 0.12f;
                a.aiAttackDamage = 22f;
                a.aiAttackCooldown = 2.5f;
                a.aiWindup = 0.5f;
                a.aiPreferredDistance = 4.75f;
                a.aiDashSpeed = 31.25f;
                a.aiDashDuration = 0.22f;
                a.overloadType = EjectionOverloadType.SawWhirl;
                a.overloadFuse = 2.2f;
                a.overloadDamage = 35f;
                a.overloadRadius = 2.375f;
                a.whirlRadius = 2.375f;
                a.whirlTickDamage = 13f;
                a.nativeOrganReward = organs.tendon;
                a.syncDurationActive = 7.7f;
            });

            // --- Tourelle-Rail (machine du décor) ----------------------------------------
            set.railTurret = Ensure<HostArchetypeSO>(HostsFolder + "/Host_TourelleRail.asset", overwrite, a =>
            {
                a.chassisName = "Tourelle-Rail";
                a.description = "Mitrailleuse fixée sur un rail le long du mur nord. Greffable à tout moment ; hors ligne 9 s après usage.";
                a.weightClass = HostWeightClass.Fixture;
                a.greyboxShape = HostGreyboxShape.RailTurret;
                a.collisionRadius = 0.6f;
                a.bodyColor = Hex("#4a4136");
                a.trimColor = Hex("#d6a24e");
                a.killerText = "Fauché par une Tourelle-Rail.";
                a.maxIntegrity = 160f;
                a.isFixture = true;
                a.fixtureOfflineTime = 9f;
                a.hasFrontalShield = false;
                a.aiMoveSpeed = 0f;
                a.playerMoveSpeed = 6.5f;
                a.turnSpeed = 1375f;
                a.aiTurnSpeed = 0f;
                a.isStationary = false;
                a.fixedRotation = false;
                a.moveOnRailOnly = true;
                a.railHalfLength = 14.25f;
                a.attackStyle = HostAttackStyle.Projectile;
                a.attackDamage = 8f;
                a.attackCooldown = 0.085f;
                a.heatPerAttack = 3.4f;
                a.projectileSpeed = 32.5f;
                a.projectileSpread = 4f;
                a.overloadType = EjectionOverloadType.RadialBlast;
                a.overloadFuse = 0.22f;
                a.overloadDamage = 45f;
                a.overloadRadius = 2.75f;
                a.nativeOrganReward = null;
            });

            // --- Presse hydraulique (machine du décor) ------------------------------------
            set.press = Ensure<HostArchetypeSO>(HostsFolder + "/Host_PresseHydraulique.asset", overwrite, a =>
            {
                a.chassisName = "Presse hydraulique";
                a.description = "Écrase tout devant elle. Immobile, greffable à tout moment ; hors ligne 10 s après usage.";
                a.weightClass = HostWeightClass.Fixture;
                a.greyboxShape = HostGreyboxShape.Press;
                a.collisionRadius = 1.1f;
                a.bodyColor = Hex("#3d3a33");
                a.trimColor = Hex("#e0a030");
                a.killerText = "Aplati par la Presse hydraulique.";
                a.maxIntegrity = 320f;
                a.isFixture = true;
                a.fixtureOfflineTime = 10f;
                a.hasFrontalShield = false;
                a.aiMoveSpeed = 0f;
                a.playerMoveSpeed = 0f;
                a.turnSpeed = 0f;
                a.aiTurnSpeed = 0f;
                a.isStationary = true;
                a.fixedRotation = true;
                a.moveOnRailOnly = false;
                a.attackStyle = HostAttackStyle.Slam;
                a.attackDamage = 140f;
                a.attackCooldown = 1.2f;
                a.playerWindup = 0.22f;
                a.heatPerAttack = 26f;
                a.playerSlamRadius = 2.4f;
                a.slamForwardOffset = 2.1f;
                a.slamRadius = 2.4f;
                a.overloadType = EjectionOverloadType.RadialBlast;
                a.overloadFuse = 0.22f;
                a.overloadDamage = 60f;
                a.overloadRadius = 3.5f;
                a.nativeOrganReward = null;
            });

            return set;
        }

        // =============================================================================
        // Matériaux de la greybox (assets : ils sont référencés par la scène enregistrée)
        // =============================================================================
        private struct MaterialSet
        {
            public Material floor, wall, pillar, block, rail, hatch, hatchRim, core;
        }

        private static MaterialSet CreateOrUpdateMaterials()
        {
            EnsureFolder(MaterialsFolder);
            return new MaterialSet
            {
                floor = LitMaterial("M_Sol", Hex("#2a2523")),
                wall = LitMaterial("M_Mur", Hex("#4a3f38")),
                pillar = LitMaterial("M_Pilier", Hex("#5b4c3f")),
                block = LitMaterial("M_Bloc", Hex("#44403a")),
                rail = LitMaterial("M_Rail", Hex("#8a6a3a")),
                hatch = LitMaterial("M_Trappe", Hex("#1a1514")),
                hatchRim = LitMaterial("M_TrappeBord", Hex("#7a3a2a")),
                core = LitMaterial("M_Coeur", Hex("#ff2e4c")),
            };
        }

        private static Material LitMaterial(string name, Color color)
        {
            string path = MaterialsFolder + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            bool fresh = false;
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
                fresh = true;
            }
            else if (shader != null && m.shader != shader)
            {
                m.shader = shader; // passage Built-in <-> URP : les noms de propriétés changent, on les remplit à nouveau
                fresh = true;
            }
            if (!fresh) return m; // matériau existant : on garde les couleurs choisies à la main
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.25f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // =============================================================================
        // Scène
        // =============================================================================
        private static void BuildLighting()
        {
            GameObject sun = new GameObject("Lumière directionnelle");
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.92f, 0.82f);
            light.intensity = 1.25f;
            light.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(52f, -35f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.32f, 0.27f, 0.26f);
        }

        private static void BuildArena(MaterialSet mats)
        {
            Transform arena = new GameObject("Arène — Fosse aux Rebuts").transform;

            // Sol 50 × 31,25 m (2000 × 1250 px)
            Block(arena, "Sol", PrimitiveType.Cube, new Vector3(0f, -0.1f, 0f), new Vector3(50f, 0.2f, 31.25f), mats.floor, true);

            // Murs (épaisseur 1,25 m = 50 px) : intérieur de l'arène = ±23,75 m × ±14,375 m
            Block(arena, "Mur nord", PrimitiveType.Cube, new Vector3(0f, 1.25f, 15f), new Vector3(50f, 2.5f, 1.25f), mats.wall, true);
            Block(arena, "Mur sud", PrimitiveType.Cube, new Vector3(0f, 1.25f, -15f), new Vector3(50f, 2.5f, 1.25f), mats.wall, true);
            Block(arena, "Mur ouest", PrimitiveType.Cube, new Vector3(-24.375f, 1.25f, 0f), new Vector3(1.25f, 2.5f, 31.25f), mats.wall, true);
            Block(arena, "Mur est", PrimitiveType.Cube, new Vector3(24.375f, 1.25f, 0f), new Vector3(1.25f, 2.5f, 31.25f), mats.wall, true);

            // Piliers (rayon 1,1 m = 44 px)
            Vector3[] pillars = { P(560f, 430f), P(1440f, 430f), P(560f, 860f), P(1440f, 860f) };
            for (int i = 0; i < pillars.Length; i++)
                Block(arena, "Pilier " + (i + 1), PrimitiveType.Cylinder, pillars[i] + Vector3.up * 1.5f, new Vector3(2.2f, 1.5f, 2.2f), mats.pillar, true);

            // Blocs latéraux (86 × 150 px)
            Block(arena, "Bloc ouest", PrimitiveType.Cube, P(360f, 640f) + Vector3.up * 1f, new Vector3(2.15f, 2f, 3.75f), mats.block, true);
            Block(arena, "Bloc est", PrimitiveType.Cube, P(1640f, 640f) + Vector3.up * 1f, new Vector3(2.15f, 2f, 3.75f), mats.block, true);

            // Rail de la tourelle le long du mur nord (décor, sans collision)
            Vector3 railCenter = P(1000f, 86f);
            Block(arena, "Rail", PrimitiveType.Cube, railCenter + Vector3.up * 0.03f, new Vector3(29.7f, 0.06f, 0.5f), mats.rail, false);

            // Socle de la presse (décor, sans collision : c'est la capsule de la presse qui bloque)
            Block(arena, "Socle de la presse", PrimitiveType.Cube, P(1000f, 1154f) + Vector3.up * 0.02f, new Vector3(3.6f, 0.04f, 2.6f), mats.rail, false);
        }

        private static Transform[] BuildHatches(MaterialSet mats)
        {
            Transform parent = new GameObject("Trappes d'apparition").transform;
            Vector3[] positions =
            {
                P(150f, 165f), P(1850f, 165f), P(150f, 1085f), P(1850f, 1085f),
                P(110f, 420f), P(1890f, 420f), P(110f, 860f), P(1890f, 860f),
            };
            var result = new Transform[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                GameObject rim = Block(parent, "Trappe " + (i + 1), PrimitiveType.Cylinder, positions[i] + Vector3.up * 0.015f, new Vector3(2.1f, 0.015f, 2.1f), mats.hatchRim, false);
                Block(rim.transform, "Fond", PrimitiveType.Cylinder, new Vector3(0f, 0.6f, 0f), new Vector3(0.8f, 1f, 0.8f), mats.hatch, false, true);
                result[i] = rim.transform;
            }
            return result;
        }

        private static Camera BuildCamera()
        {
            GameObject go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            Camera cam = go.AddComponent<Camera>();
            cam.fieldOfView = 45f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.04f, 0.04f);
            go.AddComponent<AudioListener>();
            GreffeCameraRig rig = go.AddComponent<GreffeCameraRig>();
            Quaternion rot = Quaternion.Euler(rig.pitch, rig.yaw, 0f);
            go.transform.SetPositionAndRotation(P(1000f, 655f) - rot * Vector3.forward * rig.distance, rot);
            return cam;
        }

        private static ParasiteCore BuildPlayer(MaterialSet mats, Camera cam)
        {
            GameObject go = new GameObject("Parasite (Cœur-Moteur)");
            go.transform.position = P(1000f, 655f);
            CharacterController cc = go.AddComponent<CharacterController>();
            cc.radius = 0.225f;
            cc.height = 0.46f;
            cc.center = new Vector3(0f, 0.23f, 0f);
            cc.stepOffset = 0.1f;
            cc.skinWidth = 0.02f;
            cc.minMoveDistance = 0f;
            cc.slopeLimit = 45f;

            GameObject visual = Block(go.transform, "Visuel du Cœur", PrimitiveType.Sphere, new Vector3(0f, 0.3f, 0f), Vector3.one * 0.5f, mats.core, false, true);

            GameObject glow = new GameObject("Lueur");
            glow.transform.SetParent(visual.transform, false);
            Light light = glow.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.18f, 0.3f);
            light.range = 4f;
            light.intensity = 2.5f;

            ParasiteCore core = go.AddComponent<ParasiteCore>();
            core.gameplayCamera = cam;
            core.coreVisualRenderer = visual.GetComponent<Renderer>();
            return core;
        }

        private static void BuildGameSystems(HostSet hosts, Transform[] hatches, ParasiteCore core)
        {
            GameObject go = new GameObject("Systèmes de jeu");
            GreffeGameManager gm = go.AddComponent<GreffeGameManager>();
            gm.arenaCenter = Vector3.zero;
            gm.arenaHalfExtents = new Vector2(23.75f, 14.375f);
            gm.player = core;

            WaveDirector waves = go.AddComponent<WaveDirector>();
            waves.drill = hosts.drill;
            waves.crossbow = hosts.crossbow;
            waves.anvil = hosts.anvil;
            waves.flayer = hosts.flayer;
            waves.hatches = hatches;

            go.AddComponent<GreffeHUD>();
        }

        private static void BuildSpawnPoints(HostSet hosts)
        {
            Transform parent = new GameObject("Châssis placés").transform;
            Spawn(parent, "Départ du joueur (Larve-Foreuse)", hosts.drill, P(1000f, 655f), Vector3.forward, true);
            Spawn(parent, "Machine — Tourelle-Rail", hosts.railTurret, P(1000f, 86f), Vector3.back, false);
            Spawn(parent, "Machine — Presse hydraulique", hosts.press, P(1000f, 1154f), Vector3.forward, false);
        }

        private static void Spawn(Transform parent, string name, HostArchetypeSO archetype, Vector3 position, Vector3 forward, bool player)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, Vector3.up));
            HostSpawnPoint sp = go.AddComponent<HostSpawnPoint>();
            sp.archetype = archetype;
            sp.possessedByPlayerAtStart = player;
        }

        // =============================================================================
        // Utilitaires
        // =============================================================================
        private static GameObject Block(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material, bool keepCollider, bool local = false)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            if (local) go.transform.localPosition = position;
            else go.transform.position = position;
            go.transform.localScale = scale;
            if (!keepCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
            }
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && material != null) r.sharedMaterial = material;
            go.isStatic = keepCollider;
            return go;
        }

        /// <summary>
        /// Charge l'asset s'il existe, sinon le crée. Il n'est rempli avec les valeurs du prototype (<paramref name="fill"/>)
        /// que s'il vient d'être créé ou si <paramref name="overwrite"/> est vrai : reconstruire la scène ne détruit donc
        /// jamais les réglages faits à la main dans l'Inspector.
        /// </summary>
        private static T Ensure<T>(string path, bool overwrite, System.Action<T> fill) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            bool isNew = asset == null;
            if (isNew)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            if (isNew || overwrite)
            {
                fill(asset);
                EditorUtility.SetDirty(asset);
            }
            return asset;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = System.IO.Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static void AddSceneToBuildSettings(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == path);
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
