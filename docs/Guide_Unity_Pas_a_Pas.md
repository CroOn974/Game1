# Lancer GREFFE dans Unity : le guide pas à pas (grand débutant)

Ce guide part de zéro : aucune connaissance d'Unity n'est nécessaire.

- **Durée** : environ 1 heure la première fois (surtout des téléchargements), puis 1 minute les fois suivantes.
- **Il te faut** : un PC sous Windows 10 ou 11 (ou un Mac), **15 Go d'espace libre**, une connexion internet.
- **Langue** : Unity existe seulement en anglais. Les noms des boutons sont donc donnés **en anglais et en gras**,
  tels que tu les verras à l'écran.

---

## Étape 1 — Installer Unity Hub (le lanceur de Unity)

Unity Hub sert à installer Unity et à ouvrir tes projets.

1. Va sur **https://unity.com/download**.
2. Clique sur le bouton de téléchargement de Unity Hub (**Download for Windows**, ou **Download for Mac**).
3. Ouvre le fichier téléchargé (`UnityHubSetup.exe`) et installe avec les options proposées
   (**I Agree**, puis **Install**, puis **Finish**).

## Étape 2 — Créer ton compte Unity et activer la licence gratuite

1. Unity Hub s'ouvre et te demande de te connecter : clique sur **Sign in**.
   - Pas encore de compte ? Clique sur **Create account**. Ton navigateur s'ouvre : crée le compte (gratuit),
     confirme ton e-mail, puis reviens dans Unity Hub et clique à nouveau sur **Sign in**.
   - Si le navigateur demande l'autorisation d'ouvrir Unity Hub, accepte.
2. Si Unity Hub te parle de licence (**license**) : choisis **Get a free personal license**, puis
   **Agree and get personal edition license**.
   - Tu ne vois rien de tel ? Vérifie quand même : roue dentée ⚙ en haut, puis **Licenses**. Si la liste est vide,
     clique sur **Add**, puis sur **Get a free personal license**.
   - La licence *Personal* est gratuite tant que tes jeux rapportent moins de 200 000 $ par an.

## Étape 3 — Installer Unity 6

1. Dans la colonne de gauche de Unity Hub, clique sur **Installs**, puis sur le bouton **Install Editor** (en haut à droite).
2. Dans l'onglet **Official releases**, repère **Unity 6.3 LTS** et clique sur **Install**.
   - « LTS » signifie version stable : c'est celle qu'il faut. Si Unity Hub recommande une version LTS plus récente
     de Unity 6, tu peux la prendre aussi.
   - Tu as déjà installé une autre version de Unity 6 (6.4, 6.5, 6.6…) ? Garde-la, elle convient aussi.
   - Si Unity Hub te propose directement d'installer cette version dès son ouverture, accepte : c'est la même chose.
3. Une liste de **modules** s'affiche. Tu n'as besoin d'aucun module en plus.
   - Tu peux décocher **Microsoft Visual Studio Community** pour aller plus vite. C'est l'outil pour modifier le code ;
     tu pourras l'ajouter plus tard.
4. Clique sur **Install** (ou **Continue**) et accepte les conditions si on te le demande.
5. Patiente : 10 à 30 minutes selon ta connexion. L'installation est finie quand Unity 6.3 apparaît dans **Installs**.
6. **Windows 11 : désactive le « Contrôle intelligent des applications ».** C'est indispensable : sinon Windows bloque
   le moteur de compilation de Unity, et ton projet s'ouvrira en « Safe Mode » sans pouvoir jouer.
   La marche à suivre (2 minutes) est dans [la section dédiée](#windows-11-bloque-un-fichier-de-unity), en fin de guide.

## Étape 4 — Créer le projet

1. Dans la colonne de gauche, clique sur **Projects**, puis sur **New project** (en haut à droite).
2. Tout en haut de la fenêtre, vérifie que la version choisie (**Editor Version**) est bien Unity 6.3.
3. Dans la liste des modèles, clique sur **Universal 3D** (catégorie **Core**).
   - Si un bouton **Download template** apparaît à droite, clique dessus d'abord et attends.
   - Choisis bien **Universal 3D** et pas un autre modèle : le jeu est réglé pour lui.
4. Dans la partie droite :
   - **Project name** : tape `Greffe`.
   - **Location** : laisse le dossier proposé.
   - Si les cases **Connect to Unity Cloud** ou **Use Unity Version Control** sont cochées, décoche-les.
5. Clique sur **Create project**. La première ouverture prend plusieurs minutes.

**Repère-toi dans Unity** (disposition de base) :

| Zone | Où | À quoi elle sert |
| :--- | :--- | :--- |
| **Hierarchy** | à gauche | la liste des objets de la scène |
| **Scene** / **Game** | au milieu | la vue de travail / ce que voit le joueur |
| **Inspector** | à droite | les réglages de l'objet sélectionné |
| **Project** | en bas | les fichiers du projet (le dossier principal s'appelle **Assets**) |
| **Console** | en bas, onglet à côté de **Project** | les messages et les erreurs |
| Bouton ▶ (**Play**) | en haut au milieu | lancer et arrêter le jeu |

## Étape 5 — Télécharger les fichiers du jeu

1. Clique sur ce lien (téléchargement direct) :
   **https://github.com/CroOn974/Game1/archive/refs/heads/arena/cb9ed02c-game1.zip**
2. Le fichier `Game1-arena-cb9ed02c-game1.zip` arrive dans ton dossier **Téléchargements**.
3. Fais un clic droit dessus, choisis **Extraire tout…**, puis clique sur **Extraire**.
4. Dans le dossier extrait, ouvre `Game1-arena-cb9ed02c-game1` (parfois deux fois de suite, c'est normal), puis
   `unity-starter`. Tu y vois un dossier **`Scripts`** : c'est lui qu'il faut mettre dans Unity.
   **Laisse cette fenêtre ouverte.**

> En attendant, tu peux déjà jouer au prototype : dans le même dossier, ouvre `prototype` et double-clique sur
> `greffe-autonome.html`.

## Étape 6 — Mettre les scripts dans ton projet Unity

1. Dans Unity, panneau **Project** (en bas), fais un clic droit sur le dossier **Assets**, puis choisis
   **Create** > **Folder**. Nomme le nouveau dossier exactement `_Game` (avec le tiret bas devant) et appuie sur Entrée.
2. Fais glisser le dossier **`Scripts`** depuis ta fenêtre Windows (étape 5) et lâche-le **sur** le dossier `_Game`
   dans Unity.
3. Unity copie les fichiers puis les **compile** (il les transforme en jeu). Une petite barre de progression s'affiche :
   attends qu'elle disparaisse (environ 1 minute).
4. Pour vérifier : ouvre `_Game`, puis `Scripts`. Tu dois y voir 6 dossiers : `Combat`, `Core`, `Editor`, `Hosts`,
   `Organs` et `UI`.

**Si le glisser-déposer ne marche pas** : clic droit sur **Assets**, puis **Show in Explorer** (sur Mac :
**Reveal in Finder**). Dans la fenêtre qui s'ouvre, entre dans `Assets`, puis dans `_Game`, colles-y le dossier
`Scripts` et reviens dans Unity.

## Étape 7 — Vérifier qu'il n'y a pas d'erreur

1. Clique sur l'onglet **Console** (en bas, à côté de **Project**). S'il n'y est pas : menu
   **Window** > **General** > **Console**.
2. Regarde la couleur des messages :
   - **Rouge** : c'est une erreur, le jeu ne pourra pas se lancer. Clique sur la ligne rouge, appuie sur **Ctrl+C**
     et colle-la dans notre discussion. Tu peux aussi m'envoyer une capture d'écran (touches **Windows + Maj + S**).
   - **Jaune** : ce sont de simples avertissements, tu peux les ignorer.
   - Aucun message : parfait !

## Étape 8 — Construire la scène en un clic

1. Dans la barre de menus tout en haut (**File**, **Edit**, **Assets**…), un nouveau menu **Greffe** est apparu.
   Clique sur **Greffe** > **Construire la scène**.
2. Si Unity te demande d'enregistrer la scène actuelle, clique sur **Don't Save** : c'est la scène d'exemple du
   modèle, elle ne sert à rien.
3. Une barre de progression s'affiche quelques secondes, puis une fenêtre « Scène construite ». Clique sur
   **C'est parti !**.
4. Au milieu, dans la vue **Scene**, tu vois l'arène : le sol, les murs et les piliers.

> **Pas de menu Greffe ?** Soit la compilation n'est pas terminée (attends un peu), soit il y a une erreur rouge :
> retourne à l'étape 7.

## Étape 9 — Jouer !

1. **Conseillé, pour jouer en grand** : clique sur l'onglet **Game**, au-dessus de la vue centrale. Dans sa barre
   d'outils, ouvre la liste qui affiche **Play Focused** et choisis **Play Maximized**.
2. Clique sur le bouton ▶ (**Play**) en haut au milieu.
3. **Clique une fois dans l'image du jeu** pour que ton clavier soit pris en compte.
4. Pour arrêter, clique de nouveau sur ▶ (raccourci : **Ctrl+P**).

| Action | Clavier / souris | Manette |
| :--- | :--- | :--- |
| Se déplacer | ZQSD, WASD ou flèches | stick gauche |
| Viser | souris | stick droit |
| Attaquer | clic gauche | RT ou RB |
| Ralenti et visée (maintenir) | Espace ou clic droit | LT, A ou LB |
| S'arracher et se greffer | relâcher Espace ou le clic droit | relâcher |
| Pause | P ou Échap | Start |
| Recommencer | Entrée après la défaite, ou R en pause | Start ou A après la défaite |

Le principe (le même que dans le prototype web) : frappe un ennemi jusqu'à ce que son thorax s'ouvre (lueur cyan),
maintiens Espace pour viser au ralenti, puis relâche pour sauter dans son corps. Ton ancien corps explose.

**Chaque corps a sa propre arme** (elle est écrite sous son nom, en bas à gauche) :

| Corps | Arme | Comment s'en servir |
| :--- | :--- | :--- |
| **Larve-Foreuse** (ton premier corps, marron) | foreuse, **corps à corps** | colle-toi à l'ennemi et maintiens clic gauche : des étincelles jaillissent, l'arc clair au sol montre la portée |
| **Sentinelle Arbalète** (gris) | arbalète, **tir à distance** | vise avec la souris et clique |
| **Porteur d'Enclume** (gros, avec un bouclier) | coup de zone devant lui | frappe-le **par derrière** : son bouclier arrête presque tout |
| **Écorcheur d'Horloge** (avec deux lames) | charge en avant | il fonce dans la direction visée |
| **Tourelle-Rail** (sur le rail, en haut) et **Presse Hydraulique** (en bas) | machines du décor : canon et presse | greffe-toi dedans quand elles brillent en ambre |

> ⚠️ Pendant que le jeu tourne (bouton ▶ allumé en bleu), tout ce que tu changes dans Unity est **annulé** quand tu
> arrêtes. C'est normal : fais tes réglages quand le jeu est arrêté.

## Étape 10 — Les fois suivantes

- Ouvre **Unity Hub**, clique sur **Projects**, puis sur **Greffe**. Unity rouvre la dernière scène utilisée.
- Si l'arène n'apparaît pas : dans le panneau **Project**, va dans `Assets/_Game/Scenes` et double-clique sur
  **Greffe_Strate1_Arene**.
- Pour enregistrer la scène : **File** > **Save** (**Ctrl+S**).

---

## Bonus — Régler le jeu sans écrire de code

1. Dans le panneau **Project**, va dans `Assets/_Game/Data/Hosts` et clique sur **Host_LarveForeuse**.
2. L'**Inspector** (à droite) affiche ses réglages : vie (**Max Integrity**), vitesses, dégâts, etc.
3. Le jeu étant arrêté, change une valeur (par exemple **Max Integrity** à `300`), puis clique sur ▶ :
   la foreuse est beaucoup plus résistante.
4. Les organes se règlent de la même façon dans `Assets/_Game/Data/Organs`.
5. Pour revenir aux valeurs d'origine : menu **Greffe** > **Réinitialiser les données (valeurs du prototype)**.

Tes réglages sont conservés même si tu relances **Greffe** > **Construire la scène**.

---

## Bonus — Installer une nouvelle version des scripts

Quand je corrige ou améliore le jeu, voici comment mettre à jour ton projet **sans rien casser** :

1. Arrête le jeu (bouton ▶) s'il tourne.
2. Télécharge à nouveau le jeu avec le même lien qu'à l'étape 5, puis fais **Extraire tout…**.
3. Dans le dossier extrait, ouvre `Game1-arena-cb9ed02c-game1` puis `unity-starter`. Fais un clic droit sur le
   dossier **`Scripts`** et choisis **Copier**.
4. Dans Unity, panneau **Project** : clic droit sur le dossier **`_Game`**, puis **Show in Explorer**. Une fenêtre
   Windows s'ouvre : double-clique sur **`_Game`** pour entrer dedans.
5. Colle (**Ctrl+V**). Windows signale que les fichiers existent déjà : choisis
   **Remplacer les fichiers dans la destination**.
6. Reviens dans Unity : il recompile tout seul (petite barre de progression). Tu peux relancer ▶.

> ⚠️ Ne supprime pas l'ancien dossier `Scripts` dans Unity et ne fais pas glisser le nouveau dans Unity : Unity
> créerait un doublon (« Scripts 1 ») ou perdrait le lien entre la scène et les scripts. Remplacer les fichiers depuis
> Windows garde tout en place. Pas besoin de reconstruire la scène, sauf si je te le demande.

---

## En cas de problème

| Ce que tu vois | Ce qu'il faut faire |
| :--- | :--- |
| Notification **Sécurité Windows** : « Une partie de cette application a été bloquée » (un fichier `.dll` de Unity) | Ce n'est pas un virus : voir la section en bas. |
| Pas de menu **Greffe** | Attends la fin de la compilation. Sinon, ouvre la **Console** (étape 7) et envoie-moi les lignes rouges. |
| À l'ouverture du projet, Unity propose **Enter Safe Mode** | Clique sur **Enter Safe Mode** et lis la **Console**. Si l'erreur parle de `Bee.TundraBackend.dll`, de « stratégie de contrôle d'application » ou de `0x800711C7`, c'est Windows qui bloque Unity : voir la section en bas. Sinon, envoie-moi les lignes rouges. |
| Les touches ne font rien | Clique une fois dans l'image du jeu (vue **Game**). |
| Mon robot ne tire pas quand je clique | C'est normal pour la **Larve-Foreuse** : elle frappe au corps à corps. Colle-toi à un ennemi et maintiens clic gauche. Pour tirer de loin, greffe-toi dans la **Sentinelle Arbalète** (le robot gris). Voir l'étape 9. |
| Un message parle de *native platform backends* et propose **Yes** | Clique sur **Yes** : Unity redémarre tout seul, puis tout fonctionne. |
| Les objets sont tout roses | Le projet n'a pas été créé avec le modèle **Universal 3D** : recrée un projet (étape 4) et refais les étapes 6 à 8. |
| Le jeu s'affiche en tout petit | Choisis **Play Maximized** (étape 9) ou agrandis la fenêtre de Unity. |
| Windows demande d'autoriser Unity sur le réseau | Clique sur **Autoriser**. |
| Autre chose de bizarre | Fais une capture d'écran (**Windows + Maj + S**) et envoie-la-moi. |

---

## Windows 11 bloque un fichier de Unity

Tu peux voir l'un de ces deux signes (ou les deux) :
- une notification **Sécurité Windows** : « Une partie de cette application a été bloquée… nous ne pouvons pas confirmer
  qui a publié *(un fichier)*.dll » ;
- Unity s'ouvre en **Safe Mode** et la **Console** affiche : « Internal build system error… Could not load file or
  assembly `…Bee.TundraBackend.dll`. Une stratégie de contrôle d'application a bloqué ce fichier. (0x800711C7) ».

**Ce que c'est.** Ce n'est **pas un virus**, ni une erreur dans les scripts du jeu. C'est le **Contrôle intelligent des
applications** de Windows 11 (*Smart App Control*). Il bloque tout fichier qui ne porte pas la signature numérique de son
éditeur, et Unity a oublié de signer certains de ses fichiers. Unity a reconnu le bug (« tous les fichiers installés par
Unity devraient être signés »). Il touche aussi Unity 6.3 LTS : changer de version ne règle donc rien.

**Est-ce grave ?** Quand le fichier bloqué est `Bee.TundraBackend.dll` (le moteur qui compile les scripts), oui : Unity
ne peut plus compiler aucun script, donc pas de menu **Greffe** et pas de bouton Play. Windows ne permet pas de faire une
exception pour Unity seulement, et Microsoft indique lui-même que ce contrôle n'est pas adapté aux développeurs.

**La solution : désactiver ce contrôle.**

1. Ouvre le menu **Démarrer**, tape `Sécurité Windows` et ouvre l'application.
2. Clique sur **Contrôle des applications et du navigateur**.
3. Sous **Contrôle intelligent des applications**, clique sur **Paramètres du contrôle intelligent des applications**.
4. Choisis **Désactivé**. Si Windows demande une confirmation, clique sur **Oui**.
5. Ferme Unity, puis **redémarre l'ordinateur** (menu **Démarrer** > bouton Marche/Arrêt > **Redémarrer**) pour que le
   changement s'applique partout.
6. Rouvre ton projet depuis Unity Hub (**Projects**). Unity recompile les scripts et sort du **Safe Mode** tout seul.
   Pas besoin de recréer le projet ni de recopier les scripts.

Ton PC reste protégé par l'antivirus de Windows (Microsoft Defender). Ce qui change : Windows ne bloque plus d'office
les programmes inconnus. Télécharge donc tes logiciels uniquement depuis leur site officiel. Sur un Windows 11 à jour,
tu peux réactiver ce contrôle plus tard au même endroit (option **Activé**), par exemple si tu arrêtes Unity.

**Toujours bloqué après ça ?** Envoie-moi une capture de la page **Contrôle des applications et du navigateur** et de
la **Console** de Unity.
