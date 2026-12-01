#!/usr/bin/env bash
# Installe la chaîne de vérification C# de GREFFE (aucun Unity requis) dans $GREFFE_CHECK_CACHE.
#  - Roslyn 3.9 (C# 9)           : dépôt GitHub mono/roslyn-binaries
#  - runtime .NET Core 3.1        : paquet PyPI dotnetcore2
#  - OpenSSL 1.1 (requis par .NET 3.1 sur les Linux récents) : bibliothèques embarquées dans psycopg2-binary 2.9.3
#  - API officielle Unity 6       : paquet npm unity-types (définitions générées depuis les DLL Unity)
#  - IMGUI / UnityEditor          : code source officiel Unity-Technologies/UnityCsReference
#  - Python : pythonnet, tree-sitter, tree-sitter-c-sharp (environnement virtuel)
# Besoin de : bash, curl, python3 (avec venv), gh (CLI GitHub authentifiée) ou un accès à api.github.com.
set -euo pipefail

CACHE="${GREFFE_CHECK_CACHE:-/tmp/greffe-csharp-check}"
mkdir -p "$CACHE"
cd "$CACHE"

gh_raw() { # gh_raw <dépôt> <chemin> <fichier_sortie>
  if command -v gh >/dev/null 2>&1; then
    gh api -H "Accept: application/vnd.github.raw" "repos/$1/contents/$2" > "$3"
  else
    curl -fsSL -H "Accept: application/vnd.github.raw" "https://api.github.com/repos/$1/contents/$2" -o "$3"
  fi
}

echo "▶ Python (venv + pythonnet + tree-sitter)"
if [ ! -x venv/bin/python ]; then python3 -m venv venv; fi
venv/bin/pip install -q --disable-pip-version-check pythonnet tree-sitter tree-sitter-c-sharp

echo "▶ Roslyn 3.9"
mkdir -p roslyn
for f in Microsoft.CodeAnalysis.dll Microsoft.CodeAnalysis.CSharp.dll System.Collections.Immutable.dll \
         System.Reflection.Metadata.dll System.Memory.dll System.Runtime.CompilerServices.Unsafe.dll; do
  [ -s "roslyn/$f" ] || gh_raw mono/roslyn-binaries "Microsoft.Net.Compilers/3.9.0/$f" "roslyn/$f"
done

echo "▶ Runtime .NET Core 3.1 (dotnetcore2)"
if [ ! -d dotnet/dotnetcore2/bin/shared ]; then
  mkdir -p dotnet
  url=$(curl -fsSL https://pypi.org/pypi/dotnetcore2/3.1.23/json | python3 -c "import sys,json; print([u['url'] for u in json.load(sys.stdin)['urls'] if 'manylinux1_x86_64' in u['filename']][0])")
  curl -fsSL -o dotnet/dn.whl "$url"
  python3 -c "import zipfile; zipfile.ZipFile('dotnet/dn.whl').extractall('dotnet')"
  rm -f dotnet/dn.whl
  chmod +x dotnet/dotnetcore2/bin/dotnet || true
fi
cat > runtimeconfig.json <<'JSON'
{
  "runtimeOptions": {
    "tfm": "netcoreapp3.1",
    "framework": { "name": "Microsoft.NETCore.App", "version": "3.1.23" },
    "configProperties": { "System.Globalization.Invariant": true }
  }
}
JSON

echo "▶ OpenSSL 1.1"
if [ ! -e ssl11/libssl.so.1.1 ]; then
  mkdir -p ssl11
  url=$(curl -fsSL https://pypi.org/pypi/psycopg2-binary/2.9.3/json | python3 -c "import sys,json; print([u['url'] for u in json.load(sys.stdin)['urls'] if 'cp310' in u['filename'] and 'manylinux_2_17_x86_64' in u['filename']][0])")
  curl -fsSL -o ssl11/p.whl "$url"
  python3 - <<'PY'
import zipfile, os
z = zipfile.ZipFile('ssl11/p.whl')
for n in z.namelist():
    b = os.path.basename(n)
    if '.libs/' in n and (b.startswith('libssl') or b.startswith('libcrypto')):
        open(os.path.join('ssl11', b), 'wb').write(z.read(n))
PY
  rm -f ssl11/p.whl
  (cd ssl11 && ln -sf libssl-*.so.1.1 libssl.so.1.1 && ln -sf libcrypto-*.so.1.1 libcrypto.so.1.1)
fi

echo "▶ Définitions officielles de l'API Unity 6 (npm unity-types)"
if [ ! -d unity-types/package ]; then
  mkdir -p unity-types
  curl -fsSL -o unity-types/ut.tgz https://registry.npmjs.org/unity-types/-/unity-types-6000.5.5.tgz
  tar xzf unity-types/ut.tgz -C unity-types && rm unity-types/ut.tgz
fi

echo "▶ Code source Unity (IMGUI + UnityEditor) depuis UnityCsReference"
mkdir -p ucsr
for f in Modules/IMGUI/GUI.cs Modules/IMGUI/GUI.bindings.cs Modules/IMGUI/GUISkin.cs Modules/IMGUI/GUIStyle.cs \
         Modules/IMGUI/GUIStyle.bindings.cs Modules/UICommon/Event.cs Modules/UICommon/Event.bindings.cs \
         Modules/UICommon/EventEnums.cs Modules/TextRendering/FontStyle.cs Modules/TextRendering/TextRendering.bindings.cs \
         Editor/Mono/AssetDatabase/AssetDatabase.cs Modules/AssetDatabase/Editor/ScriptBindings/AssetDatabase.bindings.cs \
         Editor/Mono/EditorApplication.bindings.cs Editor/Mono/EditorApplication.cs Editor/Mono/EditorBuildSettings.bindings.cs \
         Editor/Mono/EditorUtility.bindings.cs Editor/Mono/EditorUtility.cs Editor/Mono/MenuItem.cs \
         Editor/Mono/SceneManagement/EditorSceneManager.cs Editor/Mono/EditorSceneManager.bindings.cs \
         Editor/Mono/EditorSceneManager.cs Editor/Mono/Selection/Selection.bindings.cs Editor/Mono/Selection/Selection.cs; do
  out="ucsr/$(echo "$f" | tr '/' '_')"
  [ -s "$out" ] || gh_raw Unity-Technologies/UnityCsReference "$f" "$out"
done

echo "✔ Chaîne installée dans $CACHE"
