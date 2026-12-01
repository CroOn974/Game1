# Game Design Document (GDD) — *GREFFE* (Parasite Mécanique)

> **Pitch en une phrase :**
> Tu n'incarnes pas un héros, mais **le Cœur-Moteur vivant** : arrache-toi des carcasses en flammes, greffe-toi à chaud dans le thorax de tes ennemis ou dans la machinerie du décor, et emporte leurs organes mécaniques d'un corps à l'autre pour survivre à la Cité-Horloge.

---

## 1. Choix Stratégiques (Pourquoi cette formule est la meilleure en Indé)

| Pilier | Choix retenu | Justification Production & Fun |
| :--- | :--- | :--- |
| **Moteur** | **Unity 6 (URP — C#)** | Architecture par composants (`MonoBehaviour` + `ScriptableObjects`) taillée sur mesure pour un système de possession/greffe modulaire. Itération ultra-rapide. |
| **Caméra** | **3D Isométrique / Top-Down inclinée (45°–55°)** | Lisibilité parfaite des trajectoires d'éjection et des hôtes disponibles autour de soi (façon *Hades* / *Ruiner* / *Synthetik*). Économise 70 % du travail d'animation et de gestion caméra par rapport à de la 3ème personne. |
| **Structure** | **Action-Roguelite Systémique à Secteurs** | Permet de rentabiliser chaque châssis et chaque organe créé : avec 8 châssis et 20 organes, on génère des centaines de *builds* émergents sans devoir modéliser 20 heures de couloirs uniques. |
| **Direction Artistique** | **Biopunk Horloger Stylisé (Low/Mid-Poly + PBR sale + Shaders émissifs)** | Laiton oxydé, fonte noire, câbles-tendons rouges pulsants, vapeur et huile brûlante. Lisible de haut grâce aux contrastes forts entre le métal froid et la bioluminescence chaude du parasite. |
| **Cible** | **PC (Steam) — Clavier/Souris & Manette** | Visée 360° nerveuse à la souris ou au twin-stick. Session type : 25 à 40 minutes. |

---

## 2. L'Univers : *L'Ossuaire d'Airain*

Autrefois, **la Cathédrale-Usine d'Aethel** était une cité verticale autonome entretenue par des milliers d'automates horlogers. Pour pallier la pénurie de charbon céleste, les Grands Horlogers ont cultivé des **Cœurs-Souches** : des moteurs bio-mécaniques capables de faire battre n'importe quel châssis d'acier.

L'expérience a dégénéré. Les automates de la Garde Purificatrice traquent désormais toute matière vivante. Tu es le **Spécimen Zéro**, un Cœur-Moteur conscient échappé des cuves du Fondoir. Sans corps propre, ta seule façon de remonter les **4 Strates** jusqu'au Balancier Central est de **parasiter la cité elle-même**.

### Les 4 Strates (Biomes)
1. **La Fosse aux Rebuts (Tutoriel & Strate 1)** : Presses hydrauliques, carcasses rouillées, ouvriers-foreuses défectueux.
2. **Les Chaudières Viscérales (Strate 2)** : Hauts-fourneaux, vapeurs toxiques, automates pyrotechniques où la gestion de la surchauffe devient vitale.
3. **La Nef d'Horlogerie (Strate 3)** : Engrenages géants en mouvement, gardes d'élite en laiton doré, pièges cinétiques utilisables comme hôtes.
4. **Le Balancier Souverain (Strate Finale)** : Architecture symétrique monumentale et combat contre le Grand Régulateur (un boss multi-corps qu'il faut parasiter morceau par morceau).

---

## 3. Boucle de Gameplay Fondamentale (*The Core Loop*)

Contrairement à tous les jeux d'action où ton personnage a une barre de vie qu'il faut protéger :
> **Ici, les corps sont des munitions jetables. Les briser volontairement fait partie du combo.**

### Les 4 Temps du Combat (Boucle de 10 à 20 secondes)
1. **INCARNER & SURCADENCER** : Une fois greffé dans un châssis, le Parasite le *surcadence*. Plus tu te bats agressivement, plus la **Chaleur Interne** du châssis monte (augmentant tes dégâts et ta vitesse, mais dégradant l'armure de l'hôte).
2. **FRACTURER UN NOUVEL HÔTE** : En combattant, tu exposes le **Noyau Thoracique** des ennemis (le thorax se fracture sous **40 % d'intégrité**, dès 55 % avec la *Mèche Hélicoïdale*) ou tu repères une machine du décor (tourelle, grue, concasseur).
3. **ÉJECTION BALISTIQUE (Le "Rip-Out")** : D'une pression sur `Espace` / `Clic Droit`, tu t'arraches violemment de ton hôte actuel :
   - Le temps ralentit (*Bullet Time* : le monde passe à **×0,16** pendant au plus **1 s** réelle depuis un châssis, **0,7 s** depuis le sol). Une aide à la visée verrouille l'hôte greffable le plus proche de l'axe ; un simple tapotement éjecte immédiatement vers la cible verrouillée.
   - Ton ancien corps **explose ou part en surcharge directionnelle** selon sa chaleur accumulée (transformant chaque ancien corps en bombe vivante !).
   - **Vulnérabilité extrême** : au sol sous forme de Cœur nu, **un seul coup te tue** et ton **fluide vital ne dure que 4,5 s** (temps réel : le ralenti ne le prolonge pas). En vol, le Cœur est intouchable et traverse les châssis (*High Risk, High Reward*).
4. **GREFFE À CHAUD & ASSIMILATION** : Si tu touches un hôte fracturé (ou une machine du décor), tu le transperces, prends son contrôle instantanément (au moins **55 % d'intégrité** restaurée), récupères de la **Biomasse**, et tes **Greffons (Organes)** modifient immédiatement les capacités de ce nouveau corps !

---

## 4. Système RPG Unique : *Les Greffons Portatifs*

Comment garder un sentiment de progression RPG ("mon build") si on change de corps toutes les 20 secondes ?

### Le Triptyque du Build
Ton Parasite possède **3 Emplacements d'Organes Internes** qu'il transporte avec lui lors de chaque éjection :
1. **Ventricule (Modifie l'Attaque Principale de n'importe quel hôte)**
   - *Ex : Ventricule Voltaïque* -> Ajoute des arcs électriques aux coups de foreuse, aux tirs de tourelle ET aux chutes de lustre.
   - *Ex : Ventricule Sanguin* -> Chaque coup consomme 2 % du châssis actuel mais génère une onde de choc perforante.
2. **Ganglion (Modifie l'Éjection & la Mobilité)**
   - *Ex : Tendon Élastique* -> Permet de rebondir sur un mur pendant l'éjection pour contourner les boucliers.
   - *Ex : Spore de Leurre* -> Laisse un faux battement cardiaque dans l'ancien corps qui attire tous les ennemis avant d'exploser.
3. **Glande Thermique (Modifie la Surchauffe & le Passif)**
   - *Ex : Liquide Cryo-Visqueux* -> Gèle les ennemis autour lors d'une Greffe réussie.
   - *Ex : Soupape de Rage* -> Au-dessus de 80 % de surchauffe, les attaques de l'hôte ne coûtent plus de temps de recharge.

### La Mécanique d'Assimilation ("L'Arrachage d'Organe")
Chaque type d'ennemi possède un **Organe Natif**. Si tu t'éjectes d'un corps que tu as amené à **100 % de Synchronisation** (≈ 8 s en combattant, ≈ 13 s sans attaquer), tu **dévores définitivement sa spécialité** pour le reste de la run — sans touche supplémentaire : le geste d'arrachage suffit.
- Un organe occupe **son emplacement** : en assimiler un autre du même emplacement **remplace** l'ancien.
- Un **doublon** n'est pas perdu : il est **recyclé** et la greffe suivante régénère le châssis à **100 %**.

---

## 5. Catalogue Initial des Hôtes (Vertical Slice — 6 Châssis + 3 Décors)

### A. Châssis Mobiles (Ennemis parasitables)
| Châssis | Rôle / Poids | Attaque Native | Spécial / Surcharge à l'éjection |
| :--- | :--- | :--- | :--- |
| **1. Larve-Foreuse (Ouvrier)** | Léger / Rapide | Foreuse rotative de mêlée continue | Charge en ligne droite comme une torpille quand on s'en éjecte. |
| **2. Sentinelle Arbalète** | Moyen / Distance | Tir de pieux d'acier perforants | Déploie un tir en éventail à 360° au moment de l'abandon. |
| **3. Porteur d'Enclume** | Lourd / Tank | Frappe sismique lente + Bouclier frontal | Explose et laisse une flaque de métal en fusion (3,5 s) qui brûle la zone. |
| **4. Écorcheur d'Horloge** | Agile / Assassin | Doubles lames circulaires + Dash court | Tourbillonne frénétiquement comme une scie pendant 2,2 secondes. |
| **5. Encensoir Chimique** | Support / Zone | Jet de vapeur acide / Nuage corrosif | Explosion chimique qui fragilise l'armure (*Brèche*) de toute la salle. |
| **6. Garde-Cathédrale (Élite)** | Mini-Boss | Hallebarde thermique + Rayon focalisé | Implosion magnétique qui aspire tous les ennemis proches au centre. |

Les 4 premiers châssis sont **jouables** dans le prototype web et dans le kit Unity ; leurs organes natifs sont, dans l'ordre : *Mèche Hélicoïdale* (Ventricule), *Ventricule Voltaïque* (Ventricule), *Liquide Cryo-Visqueux* (Glande Thermique) et *Tendon Élastique* (Ganglion).

### B. Hôtes Environnementaux (Machines du décor)
Règle commune : une machine du décor est **greffable à tout moment** (pas besoin de brèche) et **invulnérable** tant qu'elle n'est pas pilotée. Après usage elle passe **hors ligne** (9 à 10 s) au lieu d'exploser, puis elle est **réparée entre deux vagues**.

0. **Tourelle-Rail** *(jouable)* : mitrailleuse qui coulisse sur un rail le long du mur nord.
1. **Grue Magnétique sur Rail** : Ne peut se déplacer que sur son rail au plafond, mais permet d'aimanter et d'écraser des groupes d'ennemis ou de traverser un gouffre.
2. **Presse Hydraulique Murale** *(jouable)* : Immobile, mais un seul coup (140 dégâts) écrase instantanément un Tank lourd si tu t'y greffes au bon timing.
3. **Lustre-Encensoir Géant** : En t'y greffant, tu fais osciller la chaîne pour te balancer puis couper l'attache avant de t'éjecter au dernier instant.

---

## 6. Contrôles & Game Feel ("Le Jus")

Pour que *GREFFE* soit addictif dès la première minute, le **Game Feel** repose sur 4 sensations clés :
- **Hitstop (arrêt sur image d'environ 85 ms)** au moment exact où le Parasite transperce la cage thoracique métallique d'un nouvel hôte.
- **Screen-shake directionnel + Zoom dynamique subtil** pendant le ralenti de visée d'éjection.
- **Audio Diegétique Évolutif** : Le battement cardiaque organique se mêle au cliquetis mécanique de l'hôte (lent et lourd dans un Tank, frénétique et aigu dans un Assassin, étouffé et paniqué quand le Cœur est à nu au sol).
- **Feedback Visuel sans surcharge d'UI** :
  - Les ennemis prêts à être parasités ont le thorax ouvert d'où jaillissent des étincelles cyan/dorées + une icône losange nette.
  - La chaleur de ton propre corps se voit directement aux veines incandescentes et à la fumée qui sort des jointures du robot.

---

## 7. Feuille de Route Réaliste (De Zéro à Steam)

### Phase 1 — Prototype "Greybox" (Semaines 1 à 3)
- Mouvement du Cœur nu, visée balistique + ralenti, possession instantanée.
- 3 châssis (Léger, Distance, Lourd) + 1 piège décor.
- Système de Surchauffe + Explosion du corps abandonné.
- *(Un prototype web **jouable** est inclus dans `/prototype` pour valider ce feeling immédiatement, et le kit `unity-starter/` en reprend les règles et les valeurs — voir la section 9.)*

### Phase 2 — Vertical Slice (Mois 2 à 3)
- 1 biome complet (*La Fosse aux Rebuts*) avec génération procédurale de salles (arènes assemblées à la main type *Hades*).
- Système des 3 emplacements d'Organes (`ScriptableObjects` dans Unity).
- 1 Boss complet (*Le Contremaître Multi-Bras*) qui oblige à changer 4 fois de corps pendant le combat.
- Premiers shaders biopunk (métal rouillé + veines pulsantes) et Sound Design.

### Phase 3 — Démo Publique & Steam Next Fest (Mois 4 à 6)
- Page Steam avec GIFs ultra-lisibles (l'arrachage d'un robot qui explose sur un groupe pendant qu'on prend le contrôle d'une grue = **viralité immédiate**).
- 2 Strates jouables, 15 organes, Hub central (*La Cuve Mère*).

### Phase 4 — Production Complète (Mois 7 à 12)
- 4 Strates, 12+ châssis mobiles, 6 machines de décor, 40+ organes synergiques, Boss final et paliers de difficulté (*Surcharges*).

---

## 8. Valeurs de référence (validées dans le prototype)

Ces valeurs ont été réglées manette en main dans le prototype web, puis reprises telles quelles dans le kit Unity
(`GreffeBalance` et les archétypes créés par le menu *Greffe > Construire la scène*). Conversion : **1 m Unity = 40 px**.

| Règle | Valeur |
| :--- | :--- |
| Bullet-time | monde à ×0,16 ; 1,0 s max depuis un châssis, 0,7 s depuis le sol (temps réel) |
| Cœur à nu | meurt en un coup ; fluide vital 4,5 s (temps réel), rempli à chaque greffe |
| Saut balistique | 28,75 m/s, portée 10 m (14 m avec le Tendon Élastique) |
| Greffe | restaure au moins 55 % d'intégrité (100 % après un organe recyclé) |
| Brèche | thorax ouvert sous 40 % d'intégrité (55 % avec la Mèche Hélicoïdale) |
| Chaleur (h de 0 à 1) | dégâts ×(1 + 0,6h), recharge ×(1 − 0,35h), bombe d'éjection ×(1 + 1,2h) |
| Surchauffe critique | à partir de 85 % : le châssis perd 9 % de ses PV max par seconde |
| Châssis détruit avec le Cœur dedans | explosion d'urgence (60 % de la surcharge) + éjection, invulnérable 0,7 s |
| Synchronisation | ≈ 7,7 s en combattant, ≈ 13 s sans attaquer |
| Vagues | 1 à 4 scénarisées, puis budget 10 + 2,3 × n (élites : +80 % PV, +20 % taille, +25 % dégâts) |
| Automates simultanés | au plus min(5 + n, 14) |

### Surcharges à l'éjection
| Châssis | Surcharge | Mèche (délai avant détonation) |
| :--- | :--- | :--- |
| Larve-Foreuse | torpille qui fonce dans la direction du saut | jusqu'à 0,85 s (explose au contact) |
| Sentinelle Arbalète | couronne de 14 éclats | 0,3 s |
| Porteur d'Enclume | explosion + flaque de métal en fusion | 0,42 s |
| Écorcheur d'Horloge | scie tournoyante | 2,2 s |
| Tourelle-Rail / Presse | explosion de vapeur, puis hors ligne | 0,22 s |

Les explosions des corps abandonnés ne blessent **que les ennemis**, et un corps en surcharge **n'est plus greffable**.

### Organes jouables
| Organe | Emplacement | Source | Effet |
| :--- | :--- | :--- | :--- |
| Mèche Hélicoïdale | Ventricule | Larve-Foreuse | +30 % de dégâts ; brèche dès 55 % |
| Ventricule Voltaïque | Ventricule | Sentinelle Arbalète | arc de 12 × (1 + 0,75h) dégâts sur l'ennemi le plus proche (7 m), toutes les 0,28 s max |
| Tendon Élastique | Ganglion | Écorcheur d'Horloge | portée ×1,4, vitesse ×1,15, 1 rebond sur les murs, 18 dégâts aux ennemis traversés |
| Liquide Cryo-Visqueux | Glande Thermique | Porteur d'Enclume | à chaque greffe : gel 1,5 s + 12 dégâts dans 5,5 m ; −25 % de chaleur |

---

## 9. État du projet

- **Prototype web jouable** (`prototype/`) : Strate 1 complète (arène, 4 châssis ennemis + 2 machines du décor, 4 organes,
  vagues infinies avec élites, record, pause, manette). Vérifié par des tests automatiques (`tools/e2e/`).
  Existe aussi en un seul fichier, jouable d'un double-clic : `prototype/greffe-autonome.html`.
- **Kit Unity 6** (`unity-starter/`) : mêmes règles et mêmes valeurs ; le menu **Greffe > Construire la scène** fabrique
  une arène greybox jouable en un clic. Le code est compilé et vérifié contre l'API officielle d'Unity 6 sans installer
  Unity (`tools/csharp-check/`).
- **Prochaine étape conseillée** : ouvrir le kit dans Unity 6, jouer la scène générée, puis lancer la Phase 2
  (salles enchaînées, Encensoir Chimique, Garde-Cathédrale, premier boss).

