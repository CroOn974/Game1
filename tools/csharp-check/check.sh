#!/usr/bin/env bash
# Vérifie les scripts Unity de GREFFE sans Unity :
#   1. les stubs correspondent-ils à la VRAIE API Unity 6 ?   (verify_stubs.py + verify_ucsr.py)
#   2. les scripts compilent-ils (4 configurations) ?           (cscompile.py, Roslyn C# 9)
# Usage : tools/csharp-check/check.sh   (lance setup.sh automatiquement au premier passage)
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO="$(cd "$HERE/../.." && pwd)"
export GREFFE_CHECK_CACHE="${GREFFE_CHECK_CACHE:-/tmp/greffe-csharp-check}"

if [ ! -x "$GREFFE_CHECK_CACHE/venv/bin/python" ] || [ ! -d "$GREFFE_CHECK_CACHE/unity-types/package" ]; then
  bash "$HERE/setup.sh"
fi
PY="$GREFFE_CHECK_CACHE/venv/bin/python"

echo
echo "════ 1/3  Stubs ↔ API officielle Unity 6 (unity-types)"
"$PY" "$HERE/verify_stubs.py" "$HERE/stubs" | tee /tmp/greffe_verify_stubs.txt | grep -E "^(Définitions|Membres|PROBLÈMES)|✗" || true
grep -q "^PROBLÈMES : 0" /tmp/greffe_verify_stubs.txt

echo
echo "════ 2/3  Stubs IMGUI / UnityEditor ↔ code source Unity"
"$PY" "$HERE/verify_ucsr.py" | tee /tmp/greffe_verify_ucsr.txt | grep -E "signatures|✗" || true
! grep -q "✗" /tmp/greffe_verify_ucsr.txt

echo
echo "════ 3/3  Compilation Roslyn (C# 9)"
LD_LIBRARY_PATH="$GREFFE_CHECK_CACHE/ssl11${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}" \
  "$PY" "$HERE/cscompile.py" "$HERE/stubs" "$REPO/unity-starter/Scripts"
