# Tests automatiques du prototype web

Ces scripts lancent le prototype (`prototype/`) dans un **Chromium sans écran** et le pilotent comme un joueur.
Chaque script démarre son propre petit serveur local : rien à lancer à côté.

| Script | Ce qu'il vérifie |
| :--- | :--- |
| `scenarios.mjs` | 16 scénarios : démarrage, verrouillage de la visée, greffe dans la Presse et la Tourelle, pause, relance (R seulement en pause / après la mort), son, éjection d'urgence, mort du Cœur à nu, écran de fin |
| `organs.mjs` | 9 tests : assimilation des 4 organes, effets (arc voltaïque, gel, portée du Tendon…), remplacement et recyclage des doublons |
| `gamepad.mjs` | 7 tests avec une manette simulée (sticks, gâchettes, Start) |
| `standalone.mjs` | la version autonome `prototype/greffe-autonome.html` fonctionne ouverte depuis le disque |
| `test.mjs` | un robot joue une vraie partie (variables : `DURATION_MS`, `PERIOD_MS`, `VW`, `VH`) et rapporte vague, victimes, greffes, images/s |
| `perf.mjs` | coût de la logique et du rendu par image (`MODE=gpu` ou `cpu`) |

## Lancer

Conçu pour **Linux x64** (le paquet `@sparticuz/chromium` fournit un Chromium autonome) :

```bash
cd tools/e2e
npm install
export AWS_EXECUTION_ENV=AWS_Lambda_nodejs22.x   # indispensable : fait charger les bibliothèques embarquées de Chromium
node scenarios.mjs
node organs.mjs
node gamepad.mjs
node standalone.mjs
DURATION_MS=120000 node test.mjs
```

Les captures d'écran sont écrites dans `$SHOTS_DIR` (par défaut : `/tmp/greffe-shots`).

**Bon à savoir**
- Le premier lancement extrait Chromium (1 à 2 minutes).
- Si Chromium refuse de démarrer après une mise à jour, supprimer `/tmp/chromium` (copie extraite d'une ancienne version).
- Les scripts lancent Chromium avec `--disable-accelerated-2d-canvas --disable-gpu-compositing` : sans carte graphique,
  le canvas « accéléré » est émulé et tombe à 2 images/s, contre ~50 en rendu logiciel classique.
