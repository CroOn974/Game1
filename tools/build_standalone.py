"""Construit une version AUTONOME du prototype web : un seul fichier HTML (CSS + JS intégrés).
On peut l'ouvrir d'un double-clic (aucun serveur), l'envoyer par e-mail ou l'héberger tel quel.

Usage : python3 tools/build_standalone.py
Sortie : prototype/greffe-autonome.html (à régénérer après chaque modification du prototype).
"""
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))
PROTO = os.path.join(HERE, "..", "prototype")
OUT = os.path.join(PROTO, "greffe-autonome.html")


def main():
    html = open(os.path.join(PROTO, "index.html"), encoding="utf-8").read()
    css = open(os.path.join(PROTO, "style.css"), encoding="utf-8").read()
    js = open(os.path.join(PROTO, "game.js"), encoding="utf-8").read()
    if "</script" in js.lower() or "</style" in css.lower():
        raise SystemExit("Balise fermante dans le CSS/JS : intégration impossible sans échappement.")

    link = re.compile(r'<link rel="stylesheet" href="style\.css"\s*/?>')
    script = re.compile(r'<script src="game\.js"></script>')
    if not link.search(html) or not script.search(html):
        raise SystemExit("index.html ne référence plus style.css / game.js comme prévu.")

    html = link.sub(lambda _: "<style>\n" + css + "\n</style>", html, count=1)
    html = script.sub(lambda _: "<script>\n" + js + "\n</script>", html, count=1)
    banner = "<!-- GREFFE — version autonome générée par tools/build_standalone.py : ne pas modifier à la main. -->\n"
    # Le commentaire va APRÈS le <!DOCTYPE html> (ligne 1) pour ne jamais perturber le mode de rendu du navigateur.
    first, _, rest = html.partition("\n")
    if first.strip().lower().startswith("<!doctype"):
        html = first + "\n" + banner + rest
    else:
        html = banner + html
    open(OUT, "w", encoding="utf-8").write(html)
    print(f"OK : {os.path.relpath(OUT)} ({os.path.getsize(OUT) // 1024} Ko)")


if __name__ == "__main__":
    main()
