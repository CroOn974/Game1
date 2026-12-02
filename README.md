# GREFFE — Parasite Mécanique

> *Tu n'as pas de corps. Tu les voles.*

**GREFFE** est un action-roguelite pour PC (Unity 6) dans lequel tu incarnes **Spécimen Zéro**, un cœur-moteur vivant
qui se greffe dans les machines ennemies et dans le décor. Les corps sont des **munitions jetables** : tu surchauffes
un robot, tu t'en arraches au ralenti, l'ancien corps explose sur tes ennemis… et tu atterris dans le suivant,
en emportant avec toi les **organes** volés à tes victimes.

---

## ▶ Jouer tout de suite (prototype web)

**Le plus simple** : ouvre le fichier [`prototype/greffe-autonome.html`](prototype/greffe-autonome.html) d'un double-clic
(Chrome, Edge ou Firefox). Aucun serveur, aucune installation.

**Version « développeur »** (fichiers séparés, pour modifier le code) :

```bash
cd prototype
python3 -m http.server 8000
# puis ouvrir http://localhost:8000
```

### Commandes

| Action | Clavier / souris | Manette |
| :--- | :--- | :--- |
| Se déplacer | ZQSD, WASD ou flèches | stick gauche |
| Viser | souris | stick droit |
| Attaquer avec le corps actuel | clic gauche | RT ou RB |
| **Ralenti + visée** (maintenir) | Espace ou clic droit | LT, A ou LB |
| **S'arracher et se greffer** (relâcher) | relâcher Espace / clic droit | relâcher |
| Pause | P ou Échap | Start |
| Relancer la partie | R (seulement en pause ou après la mort) | — |
| Couper le son | M | — |
| Démarrer / recommencer | Entrée | A ou Start |

### Comment jouer (en 5 gestes)

1. **Frappe** avec le robot que tu pilotes : il **chauffe**, ce qui augmente ses dégâts… et l'abîme. Chaque corps a
   son arme : la Larve-Foreuse frappe au contact, la Sentinelle Arbalète tire de loin, l'Enclume écrase, l'Écorcheur charge.
2. **Fracture** un ennemi : sous 40 % de vie, son thorax s'ouvre (**lueur cyan**). Les machines du décor
   (tourelle, presse, **lueur ambre**) sont toujours greffables.
3. **Maintiens Espace** : le temps ralentit et la visée **se verrouille** sur le thorax le plus proche.
4. **Relâche** : tu t'arraches. Ton ancien corps devient une **bombe** (plus il était chaud, plus elle est grosse).
5. **Greffe-toi** dans le corps visé. Raté ? Tu es **à nu** : un seul coup te tue, et il ne te reste que 4,5 secondes
   pour trouver un nouveau corps.

Reste assez longtemps dans un robot (barre bleu-violet **SYNCHRO**) puis arrache-toi : tu **voles son organe**
(+30 % de dégâts, arcs électriques, rebond sur les murs, onde de givre…). Un organe en double est recyclé :
la greffe suivante répare entièrement le corps.

---

## 🎮 Le kit Unity 6

Le dossier [`unity-starter/`](unity-starter/) contient le jeu en C# pour **Unity 6**, avec les mêmes règles et les mêmes
réglages que le prototype web.

> **Jamais utilisé Unity ?** Suis le guide pas à pas, de l'installation jusqu'à la première partie :
> [`docs/Guide_Unity_Pas_a_Pas.md`](docs/Guide_Unity_Pas_a_Pas.md).

1. Crée un projet **Unity 6** (modèle *Universal 3D* conseillé).
2. Copie le dossier `unity-starter/Scripts/` dans `Assets/_Game/Scripts/` de ton projet.
3. Dans la barre de menus d'Unity, clique sur **Greffe > Construire la scène**.
4. Appuie sur **Play**. C'est jouable !

Le menu crée tout seul : les 6 machines (4 robots ennemis, la tourelle et la presse du décor) et les 4 organes
(fiches réglables dans `Assets/_Game/Data`), l'arène de la Strate 1, la caméra, le joueur, les vagues d'ennemis
et l'interface.

**En cas de souci**
- *Les touches ne répondent pas* : clique une fois dans la vue **Game** (elle doit avoir le focus du clavier).
- *La Console affiche des erreurs sur « UnityEngine.InputSystem »* : installe le paquet **Input System**
  (*Window > Package Manager*) ou règle *Edit > Project Settings > Player > Active Input Handling* sur
  « Input Manager (Old) ». Le jeu fonctionne avec les deux systèmes.
- *Tu veux reconstruire la scène* : relance **Greffe > Construire la scène**. Tes réglages des robots et des organes
  sont conservés (seule la scène est refaite, après confirmation).
- *Tu veux revenir aux réglages d'origine* : **Greffe > Réinitialiser les données (valeurs du prototype)**.

Pour comprendre ou étendre le code (ajouter un robot, un organe…) : [`docs/Architecture_Technique_Unity.md`](docs/Architecture_Technique_Unity.md).

---

## 📁 Contenu du dépôt

```text
docs/
  Guide_Unity_Pas_a_Pas.md          Installer Unity et lancer le jeu, étape par étape (aucune connaissance requise)
  GDD_Parasite_Mecanique.md         Document de conception : univers, boucle de jeu, organes, robots, feuille de route
  Architecture_Technique_Unity.md   Organisation du code Unity et marche à suivre pour ajouter du contenu
prototype/
  greffe-autonome.html              Le prototype en un seul fichier (double-clic pour jouer)
  index.html, style.css, game.js    Le même prototype en fichiers séparés (pour le modifier)
unity-starter/Scripts/              Le kit Unity 6 (C#), dont le menu « Greffe > Construire la scène »
tools/
  build_standalone.py               Régénère greffe-autonome.html après une modification du prototype
  e2e/                              Tests automatiques du prototype (navigateur sans écran + robot joueur)
  csharp-check/                     Vérification du code Unity sans installer Unity (compilateur C# officiel)
```

---

## ✅ Vérifications

- **Prototype web** : 16 scénarios de jeu, 9 tests d'organes, 7 tests manette, test de la version autonome et parties
  complètes jouées par un robot (jusqu'à la vague 8, sans erreur, plus de 40 images/s). Voir [`tools/e2e/`](tools/e2e/).
- **Kit Unity** : le code compile sans erreur ni avertissement dans 4 configurations d'Unity 6, et chaque fonction Unity
  utilisée est confirmée dans l'API officielle. Voir [`tools/csharp-check/`](tools/csharp-check/).

```bash
python3 tools/build_standalone.py        # après toute modification du prototype
bash tools/csharp-check/check.sh         # après toute modification du code Unity (Linux)
```

---

## 🗺️ Où en est le projet ?

| Étape | État |
| :--- | :--- |
| Concept, univers et document de conception | ✅ |
| Prototype web jouable (Strate 1, 4 robots, 2 machines, 4 organes, vagues infinies) | ✅ |
| Kit Unity 6 avec scène générée en un clic | ✅ (à ouvrir dans Unity pour le premier essai) |
| Phase 2 : salles enchaînées, nouveaux robots, premier boss, graphismes et sons | ⏳ prochaine étape |

Détails et calendrier : section 7 du [document de conception](docs/GDD_Parasite_Mecanique.md).
