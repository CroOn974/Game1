"""Compilation C# RÉELLE des scripts Unity de GREFFE, sans installer Unity.

Compilateur : Roslyn 3.9 (C# 9, comme Unity 6) chargé dans un runtime .NET via pythonnet.
L'API Unity est fournie par des « stubs » (signatures sans corps) eux-mêmes vérifiés contre l'API officielle
d'Unity 6 par verify_stubs.py et verify_ucsr.py.

Quatre compilations, comme le ferait Unity selon les réglages du projet :
  1. joueur + nouvel Input System (réglage par défaut d'Unity 6)
  2. joueur + ancien Input Manager
  3. joueur + les deux systèmes (« Both »)
  4. éditeur (scripts joueur + dossier Editor/ + UnityEditor)

Usage : python cscompile.py <dossier_stubs> <dossier_scripts>
Pré-requis : setup.sh (télécharge Roslyn, le runtime .NET, etc. dans $GREFFE_CHECK_CACHE).
"""
import sys
import os
import glob

CACHE = os.environ.get("GREFFE_CHECK_CACHE", "/tmp/greffe-csharp-check")

from clr_loader import get_coreclr
from pythonnet import set_runtime

set_runtime(get_coreclr(runtime_config=os.path.join(CACHE, "runtimeconfig.json"),
                        dotnet_root=os.path.join(CACHE, "dotnet", "dotnetcore2", "bin")))
import clr  # noqa: E402

clr.AddReference(os.path.join(CACHE, "roslyn", "Microsoft.CodeAnalysis.dll"))
clr.AddReference(os.path.join(CACHE, "roslyn", "Microsoft.CodeAnalysis.CSharp.dll"))
import System  # noqa: E402
from System.Collections.Generic import List  # noqa: E402
from Microsoft.CodeAnalysis import MetadataReference, SyntaxTree, DiagnosticSeverity, OutputKind  # noqa: E402
from Microsoft.CodeAnalysis.CSharp import (CSharpSyntaxTree, CSharpCompilation,  # noqa: E402
                                           CSharpCompilationOptions, CSharpParseOptions, LanguageVersion)

FRAMEWORK = os.path.join(CACHE, "dotnet", "dotnetcore2", "bin", "shared", "Microsoft.NETCore.App", "3.1.23")


def split_scripts(root):
    """Comme Unity : tout dossier nommé « Editor » part dans l'assembly éditeur."""
    runtime, editor = [], []
    for f in sorted(glob.glob(os.path.join(root, "**", "*.cs"), recursive=True)):
        (editor if "/Editor/" in f.replace("\\", "/") else runtime).append(f)
    return runtime, editor


def compile_files(files, symbols, label, stubs_root, scripts_root):
    opts = CSharpParseOptions(LanguageVersion.CSharp9).WithPreprocessorSymbols(System.Array[System.String](symbols))
    trees = List[SyntaxTree]()
    for f in files:
        src = open(f, encoding="utf-8").read()
        trees.Add(CSharpSyntaxTree.ParseText(src, opts, f, System.Text.Encoding.UTF8))
    refs = List[MetadataReference]()
    for dll in glob.glob(os.path.join(FRAMEWORK, "*.dll")):
        try:
            refs.Add(MetadataReference.CreateFromFile(dll))
        except Exception:
            pass  # DLL natives
    copts = CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
    comp = CSharpCompilation.Create("GreffeCheck_" + label.replace("+", "_"), trees, refs, copts)
    diags = list(comp.GetDiagnostics())
    errs = [d for d in diags if d.Severity == DiagnosticSeverity.Error]
    warns = [d for d in diags if d.Severity == DiagnosticSeverity.Warning
             and not os.path.abspath(d.Location.GetLineSpan().Path).startswith(stubs_root)]
    print(f"== {label} : {len(files)} fichiers, {len(errs)} erreur(s), {len(warns)} avertissement(s) hors stubs")
    for d in errs[:80] + warns[:40]:
        span = d.Location.GetLineSpan()
        path = os.path.abspath(span.Path).replace(scripts_root + "/", "").replace(stubs_root + "/", "STUB:")
        print(f"  {d.Severity.ToString()[0]} {d.Id} {path}:{span.StartLinePosition.Line + 1}: {d.GetMessage()}")
    return len(errs)


def main():
    if len(sys.argv) < 3:
        print(__doc__)
        sys.exit(2)
    stubs_root, scripts_root = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
    runtime, editor = split_scripts(scripts_root)

    def stubs(sub):
        return sorted(glob.glob(os.path.join(stubs_root, sub, "**", "*.cs"), recursive=True))

    base = ["UNITY_2021_1_OR_NEWER", "UNITY_2023_1_OR_NEWER", "UNITY_6000_0_OR_NEWER"]
    total = 0
    total += compile_files(stubs("Runtime") + stubs("InputSystem") + runtime, base + ["ENABLE_INPUT_SYSTEM"],
                           "joueur + nouvel Input System", stubs_root, scripts_root)
    total += compile_files(stubs("Runtime") + runtime, base + ["ENABLE_LEGACY_INPUT_MANAGER"],
                           "joueur + ancien Input Manager", stubs_root, scripts_root)
    total += compile_files(stubs("Runtime") + stubs("InputSystem") + runtime,
                           base + ["ENABLE_INPUT_SYSTEM", "ENABLE_LEGACY_INPUT_MANAGER"],
                           "joueur + les deux (Both)", stubs_root, scripts_root)
    total += compile_files(stubs("Runtime") + stubs("InputSystem") + stubs("Editor") + runtime + editor,
                           base + ["ENABLE_INPUT_SYSTEM", "UNITY_EDITOR"], "éditeur (menu Greffe)", stubs_root, scripts_root)
    print("TOTAL ERREURS :", total)
    sys.exit(1 if total else 0)


if __name__ == "__main__":
    main()
