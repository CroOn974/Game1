# Vérifier le code Unity sans installer Unity

Unity compile tous les scripts d'un projet d'un seul bloc : **une seule erreur bloque tout**, y compris le menu
*Greffe > Construire la scène*. Cet outil vérifie donc le kit `unity-starter/Scripts/` avant même de l'ouvrir dans Unity.

```bash
bash tools/csharp-check/check.sh
```

## Ce que fait `check.sh`

1. **Les stubs sont-ils fidèles à Unity 6 ?** — `verify_stubs.py` compare chaque déclaration du dossier `stubs/`
   (une « fausse » API Unity : signatures sans contenu) aux définitions officielles d'Unity 6 (paquet npm
   `unity-types`, généré depuis les DLL d'Unity) : noms, statique/instance, nombre de paramètres.
2. **Et pour l'interface IMGUI et l'éditeur ?** — `verify_ucsr.py` confirme ces signatures dans le code source C#
   officiel d'Unity (dépôt `Unity-Technologies/UnityCsReference`).
3. **Le code compile-t-il ?** — `cscompile.py` compile les scripts avec **Roslyn**, le compilateur C# de Microsoft,
   en **C# 9** comme Unity 6, dans 4 configurations :
   - joueur + nouvel Input System (réglage par défaut d'Unity 6) ;
   - joueur + ancien Input Manager ;
   - joueur + les deux (« Both ») ;
   - éditeur (scripts + dossier `Editor/` + API UnityEditor).

Résultat attendu : `PROBLÈMES : 0`, `40/40 signatures confirmées`, `TOTAL ERREURS : 0`.

## Installation (automatique, ~1 minute, Linux x64)

`setup.sh` est lancé tout seul au premier passage et télécharge dans `$GREFFE_CHECK_CACHE` (par défaut
`/tmp/greffe-csharp-check`) :

| Élément | Provenance |
| :--- | :--- |
| Roslyn 3.9 (C# 9) | GitHub `mono/roslyn-binaries` |
| Runtime .NET Core 3.1 | PyPI `dotnetcore2` |
| OpenSSL 1.1 (exigé par .NET 3.1) | bibliothèques incluses dans PyPI `psycopg2-binary` 2.9.3 |
| Définitions de l'API Unity 6 | npm `unity-types` |
| Code source IMGUI / UnityEditor | GitHub `Unity-Technologies/UnityCsReference` |
| pythonnet, tree-sitter | PyPI (environnement virtuel) |

Besoins : `bash`, `curl`, `python3` (avec `venv`) et l'accès à GitHub (CLI `gh` connectée, ou `api.github.com`).

## Limites

- Les stubs ne contiennent **que** les parties de l'API Unity utilisées par le kit. Si un script utilise une nouvelle
  fonction Unity, la compilation le signalera : il suffit de l'ajouter dans `stubs/`, puis `verify_stubs.py` confirmera
  qu'elle existe vraiment dans Unity 6.
- Les opérateurs mathématiques (`Vector3 + Vector3`…) ne figurent pas dans les définitions officielles et ne sont donc
  pas vérifiés automatiquement (ce sont des opérations standard d'Unity).
- C'est une vérification **de compilation** : le comportement en jeu se teste dans Unity (ou, pour les règles,
  dans le prototype web et ses tests).
