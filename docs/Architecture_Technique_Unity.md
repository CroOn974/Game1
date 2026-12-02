# Architecture Technique Unity 6 — *GREFFE* (Parasite Mécanique)

Ce guide décrit le kit Unity fourni dans `unity-starter/Scripts/` : comment il est organisé, comment les scripts se parlent,
et comment ajouter un robot, une machine du décor ou un organe **sans casser le reste**.

> **En une phrase** : copie `unity-starter/Scripts/` dans un projet Unity 6, clique sur **Greffe > Construire la scène**,
> puis sur **Play**. Tout le reste de ce document explique ce qui se passe sous le capot.

---

## 1. Principe clé : séparer le « Cerveau » du « Châssis »

Toute machine du jeu (ennemi ou décor) est un **`HostVessel` neutre**, piloté soit par un **cerveau IA (`AIHostDriver`)**,
soit par le **Parasite du joueur (`ParasiteCore`)**. Les deux envoient exactement les mêmes commandes.

```text
                  ┌──────────────────────────────┐
                  │          HostVessel          │  corps physique : intégrité, chaleur, arme,
                  │      (châssis mécanique)     │  locomotion, brèche, surcharge, camp
                  └──────────────▲───────────────┘
                                 │ DriveMove / DriveAim / TryPlayerAttack / BeginAIAttack
               ┌─────────────────┴─────────────────┐
               │                                   │
    ┌──────────┴──────────┐             ┌──────────┴──────────┐
    │    AIHostDriver     │             │    ParasiteCore     │
    │ (si non possédé)    │             │ (si greffé dedans,  │
    └─────────────────────┘             │ + applique organes) │
                                        └─────────────────────┘
```

**Avantages** :
1. **Zéro duplication** : la foreuse d'un ennemi est exactement la même arme quand tu la pilotes.
2. **Tout devient parasitable** : une tourelle ou une presse n'est qu'un `HostVessel` avec `isFixture = true`.
3. **Organes universels** : un organe agit via des multiplicateurs et trois crochets (`OnGraftedIntoHost`,
   `OnHostAttack`, `OnEjectedFromHost`), donc il fonctionne sur **tous** les corps.

---

## 2. Configuration recommandée

- **Version** : Unity **6000.0 LTS** ou plus récent (Unity 6).
- **Rendu** : **URP** conseillé (Bloom pour les cœurs et la surchauffe). Le kit fonctionne aussi en Built-in :
  les matériaux basculent automatiquement sur le shader *Standard*.
- **Entrées** : package **Input System** (installé par défaut dans les modèles Unity 6). Le code gère aussi l'ancien
  Input Manager : *Edit > Project Settings > Player > Active Input Handling* peut valoir *Input System Package*,
  *Input Manager (Old)* ou *Both*.
- **Aucun autre package requis**. Plus tard : *Cinemachine 3* (remplaçable par `GreffeCameraRig`),
  *AI Navigation* (NavMesh, quand les arènes auront des obstacles complexes).

---

## 3. Arborescence

### Scripts fournis (`unity-starter/Scripts/` → à copier dans `Assets/_Game/Scripts/`)

```text
Scripts/
├── Core/
│   ├── ParasiteCore.cs        Le joueur : 4 états (greffé, visée, vol, à nu), bullet-time, aide à la visée,
│   │                          guidage du vol, fluide vital, organes, recyclage des doublons
│   ├── GreffeGameManager.cs   Statistiques, pause, fin de partie, record (PlayerPrefs), relance, limites de l'arène
│   ├── GreffeCameraRig.cs     Caméra plongeante : suivi amorti, anticipation, secousse, temps réel
│   ├── GreffeInput.cs         Clavier/souris + manette, nouvel ET ancien système d'entrée (#if ENABLE_INPUT_SYSTEM)
│   ├── GreffeTime.cs          SEUL script qui écrit Time.timeScale (pause > hit-stop > bullet-time)
│   ├── GreffeFeedback.cs      Bus de « juice » : secousse d'écran + textes flottants
│   └── GreffeTypes.cs         Camps (Team), règle d'hostilité, valeurs de référence (GreffeBalance)
├── Hosts/
│   ├── HostArchetypeSO.cs     Fiche d'un châssis (ScriptableObject) : stats, attaque, IA, surcharge, organe natif
│   ├── HostVessel.cs          Le corps universel (voir §4)
│   ├── AIHostDriver.cs        4 comportements : Chase (Foreuse), Kite (Arbalète), Bruiser (Enclume), Orbit (Écorcheur)
│   ├── HostFactory.cs         Fabrique un châssis greybox complet à partir d'une fiche (aucun prefab requis)
│   ├── HostVisuals.cs         Lisibilité par couleurs : impact, chaleur, gel, brèche, surcharge, télégraphe d'attaque ;
│   │                          foreuse : mèche qui vibre en frappant + arc de portée au sol sous le corps du joueur
│   └── HostSpawnPoint.cs      Point de départ d'un châssis placé à la main (machines du décor, corps de départ)
├── Organs/
│   ├── OrganModuleSO.cs       Base des organes : emplacement, multiplicateurs, 3 crochets
│   ├── HelicalDrillOrganSO.cs     Mèche Hélicoïdale (Ventricule)        – purement passif
│   ├── VoltaicVentricleOrganSO.cs Ventricule Voltaïque (Ventricule)     – crochet OnHostAttack
│   ├── ElasticTendonOrganSO.cs    Tendon Élastique (Ganglion)           – modifie le vol balistique
│   └── CryoViscousOrganSO.cs      Liquide Cryo-Visqueux (Glande Therm.) – crochet OnGraftedIntoHost
├── Combat/
│   ├── CombatUtils.cs         Requêtes de dégâts centralisées (zone, cône, plus proche) avec filtre de camp
│   ├── WaveDirector.cs        Vagues de la Strate 1 (identiques au prototype web)
│   ├── GreffeProjectile.cs    Projectiles (carreaux, balles, éclats) sans Rigidbody
│   ├── HazardZone.cs          Flaque de métal en fusion
│   ├── GreffeFx.cs            Effets procéduraux (explosions, ondes, arcs, étincelles) + matériaux en cache
│   └── GreffeFxAnimator.cs    Animation des effets (échelle + fondu)
├── UI/
│   └── GreffeHUD.cs           HUD de prototype en IMGUI (zéro asset) ; affiche l'arme du corps piloté
└── Editor/
    └── GreffeSceneBuilder.cs  Menus « Greffe > Construire la scène » et « Greffe > Réinitialiser les données »
```

### Ce que crée le menu *Greffe > Construire la scène*

```text
Assets/_Game/
├── Data/
│   ├── Hosts/    Host_LarveForeuse, Host_SentinelleArbalete, Host_PorteurEnclume,
│   │             Host_EcorcheurHorloge, Host_TourelleRail, Host_PresseHydraulique
│   └── Organs/   Organ_MecheHelicoidale, Organ_VentriculeVoltaique,
│                 Organ_TendonElastique, Organ_LiquideCryoVisqueux
├── Greybox/Materials/   Sol, murs, piliers, rail, trappes, cœur
└── Scenes/Greffe_Strate1_Arene.unity   (ajoutée aux Build Settings)
```

La scène contient l'arène de la Strate 1 (50 × 31,25 m, même plan que le prototype : 4 piliers, 2 blocs, rail nord,
presse sud, 8 trappes), la lumière, la caméra (`GreffeCameraRig`), le Parasite, un objet **Systèmes de jeu**
(`GreffeGameManager` + `WaveDirector` + `GreffeHUD`) et trois `HostSpawnPoint` : la Larve-Foreuse de départ (possédée),
la Tourelle-Rail et la Presse.

**Relancer le menu** reconstruit la scène (avec confirmation si elle existe déjà) mais **conserve** les fiches de
`Data/` et les matériaux existants, avec tes réglages : seules les fiches manquantes sont recréées.
Pour revenir aux valeurs du prototype : **Greffe > Réinitialiser les données (valeurs du prototype)**.

---

## 4. Règles de jeu codées dans `HostVessel`

| Sujet | Comportement |
| :--- | :--- |
| **Camps** | `Enemy` (IA), `Player` (corps possédé ou abandonné en surcharge), `Neutral` (machine du décor libre). Seuls `Player ↔ Enemy` se blessent : plus de tir ami entre automates. |
| **Brèche** | sous `breachHealthThreshold` (40 %) ou le seuil imposé par un organe (Mèche : 55 %) → thorax ouvert, 0,6 s d'étourdissement. |
| **Greffable ?** | `CanBeGrafted` : pas mort, pas possédé, **pas en surcharge**, apparition terminée, et brèche ouverte (ennemi) ou pas hors ligne (décor). |
| **Chaleur** | +`heatPerAttack` par attaque ; refroidit de 17/s au repos, 4/s en combat. Au-dessus de 85 : perte de 9 % des PV max par seconde. |
| **Surcharge (éjection)** | le corps abandonné devient une bombe avec une **mèche** (`overloadFuse`) et une puissance ×(1 + 1,2 × chaleur). 6 types : explosion, torpille, éclats, implosion, flaque, scie. Ne blesse que les ennemis. |
| **Machines du décor** | invulnérables tant qu'elles ne sont pas pilotées ; après usage ou destruction : **hors ligne** (`fixtureOfflineTime`) puis réparées entre les vagues (`RepairFixture`). |
| **Corps détruit avec le Cœur dedans** | explosion d'urgence (80 % du rayon, 60 % des dégâts) puis `ParasiteCore.ForceEmergencyEject` (0,7 s d'invulnérabilité). |
| **IA** | télégraphe rouge au sol (`HostVisuals`), visée figée 0,16 s avant l'impact, rotation lente pendant la préparation : chaque attaque est esquivable. |

## 5. Le temps et les entrées

- **`GreffeTime`** est le seul à écrire `Time.timeScale` : pause (0) > hit-stop (0,02) > bullet-time (0,16) > normal.
  Le hit-stop avance en temps réel (`Tick`), appelé par `GreffeGameManager` et `ParasiteCore` (une seule fois par image).
- Le bullet-time, le fluide vital pendant la visée et la caméra utilisent le **temps réel** (`Time.unscaledDeltaTime`) ;
  tout le reste (IA, projectiles, effets) utilise le temps de jeu et ralentit donc avec le monde.
- **`GreffeInput`** lit les touches **physiques** avec le nouvel Input System : ZQSD (AZERTY) et WASD (QWERTY) marchent
  sans réglage. La visée bascule automatiquement entre souris et stick droit selon le dernier périphérique utilisé.

## 6. Ajouter du contenu

### Un nouveau robot (≈ 10 min)
1. *Create > Greffe > Host Archetype*, remplir la fiche (style d'attaque, IA, surcharge, silhouette greybox).
2. L'ajouter au `WaveDirector` (champ dédié ou nouvelle entrée dans `ComposeWave`).
3. Pour un vrai modèle 3D : créer un prefab avec `CharacterController` + `HostVessel` (+ `AIHostDriver`) et un enfant
   visuel, puis l'instancier à la place de `HostFactory.Create`.

### Une nouvelle machine du décor
Fiche avec `isFixture = true` (+ `isStationary` ou `moveOnRailOnly`), puis un `HostSpawnPoint` dans la scène.

### Un nouvel organe (≈ 15 min)
1. Hériter de `OrganModuleSO` ; régler les multiplicateurs dans `Reset()`.
2. Surcharger un ou plusieurs crochets (`OnGraftedIntoHost`, `OnHostAttack`, `OnEjectedFromHost`).
3. Utiliser `CombatUtils` pour toucher les ennemis (le filtre de camp est automatique).
4. Créer l'asset et le brancher dans `nativeOrganReward` d'un châssis.
> Un organe est un ScriptableObject **partagé** : pas d'état de partie dedans, sauf en `[System.NonSerialized]`.

## 7. Vérifier le code sans ouvrir Unity

`tools/csharp-check/check.sh` compile tous les scripts avec **Roslyn (C# 9, comme Unity 6)** dans 4 configurations
(nouvel Input System, ancien, les deux, éditeur). L'API Unity y est simulée par des *stubs* eux-mêmes vérifiés
automatiquement contre **l'API officielle d'Unity 6** (définitions générées depuis les DLL Unity, et code source
Unity-Technologies/UnityCsReference). C'est ainsi qu'on a repéré, par exemple, que `GetInstanceID()` et
`FindFirstObjectByType()` sont abandonnés dans les versions récentes d'Unity 6.

## 8. Pistes pour la suite
- Remplacer `GreffeHUD` (IMGUI) par UI Toolkit, et `GreffeFx` par des VFX Graph.
- Remplacer `GreffeCameraRig` par Cinemachine 3 (Impulse pour les secousses) si besoin de cadrages plus riches.
- Passer l'IA sur NavMesh (AI Navigation) quand les salles auront des obstacles complexes.
- Ajouter des sons (le prototype web contient un synthétiseur procédural dont on peut s'inspirer).
