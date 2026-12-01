"""Vérifie chaque membre des stubs C# contre les définitions officielles Unity 6 (paquet npm unity-types, généré depuis les DLL).
Rapporte : classes inconnues, membres absents, statique/instance inversé, nombre de paramètres sans surcharge correspondante."""
import re, glob, os, sys
import tree_sitter_c_sharp as cs
from tree_sitter import Language, Parser

CACHE = os.environ.get("GREFFE_CHECK_CACHE", "/tmp/greffe-csharp-check")
DTS_DIR = os.path.join(CACHE, "unity-types", "package")
STUBS = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "stubs")

# ------------------------------------------------------------------ d.ts
classes = {}   # fqcn -> {"parents": [...], "members": {name: [(static, kind, nreq, nmax)]}}
decl_re = re.compile(r'^\s*(?:abstract\s+)?(class|interface|enum)\s+([A-Za-z_][\w$]*)(?:<[^{]*?>)?(?:\s+extends\s+([^{]+?))?(?:\s+implements\s+[^{]+)?\s*\{\s*$')
ns_re = re.compile(r'^\s*namespace\s+([\w.$]+)\s*\{\s*$')

def count_params(plist):
    depth, cur, parts = 0, '', []
    for ch in plist:
        if ch in '<({[':
            depth += 1
        elif ch in '>)}]':
            depth -= 1
        if ch == ',' and depth == 0:
            parts.append(cur); cur = ''
        else:
            cur += ch
    if cur.strip():
        parts.append(cur)
    nreq = nmax = 0
    rest = False
    for p in parts:
        p = p.strip()
        if p.startswith('...'):
            rest = True; continue
        nmax += 1
        if not re.match(r'^\$?\w+\?:', p):
            nreq += 1
    return nreq, (999 if rest else nmax)

def parse_dts(path):
    stack = []  # entries: ('ns', name) or ('cls', fqcn) or ('blk', None)
    for line in open(path, encoding='utf-8'):
        s = line.strip()
        if s.startswith('declare namespace CS'):
            stack.append(('ns', None)); continue
        m = ns_re.match(line)
        if m:
            stack.append(('ns', m.group(1))); continue
        m = decl_re.match(line)
        if m and (not stack or stack[-1][0] == 'ns'):
            kind, name, ext = m.group(1), m.group(2).split('$')[0], m.group(3)
            ns = '.'.join(n for t, n in stack if t == 'ns' and n)
            fq = (ns + '.' if ns else '') + name
            entry = classes.setdefault(fq, {"parents": [], "members": {}, "kind": kind})
            if ext:
                for p in ext.split(','):
                    p = re.sub(r'<.*', '', p.strip()).replace('CS.', '')
                    entry["parents"].append(p.split('$')[0])
            stack.append(('cls', fq)); continue
        if stack and stack[-1][0] == 'cls':
            fq = stack[-1][1]
            if s == '}':
                stack.pop(); continue
            mem = classes[fq]["members"]
            if classes[fq]["kind"] == 'enum':
                mm = re.match(r'^(\w+)\s*=', s)
                if mm: mem.setdefault(mm.group(1), []).append((True, 'enum', 0, 0))
                continue
            if s.startswith('protected') or s.startswith('private'):
                continue
            st = ' static ' in (' ' + s + ' ')
            mm = re.match(r'^(?:public\s+)?(?:static\s+)?(?:readonly\s+)?(?:abstract\s+)?(get|set)\s+(\w+)\s*\(', s)
            if mm:
                mem.setdefault(mm.group(2), []).append((st, 'prop', 0, 0)); continue
            mm = re.match(r'^constructor\s*\((.*)\)\s*;', s)
            if mm:
                nreq, nmax = count_params(mm.group(1))
                mem.setdefault('.ctor', []).append((False, 'ctor', nreq, nmax)); continue
            mm = re.match(r'^(?:public\s+)?(?:static\s+)?(?:readonly\s+)?(?:abstract\s+)?(\w+)\s*(?:<[^(]*>)?\s*\((.*)\)\s*:\s*.*;$', s)
            if mm:
                nreq, nmax = count_params(mm.group(2))
                mem.setdefault(mm.group(1), []).append((st, 'method', nreq, nmax)); continue
            mm = re.match(r'^(?:public\s+)?(?:static\s+)?(?:readonly\s+)?(\w+)\s*\??:\s*', s)
            if mm:
                mem.setdefault(mm.group(1), []).append((st, 'field', 0, 0)); continue
        elif stack and s == '}':
            stack.pop()

for f in sorted(glob.glob(os.path.join(DTS_DIR, '*.d.ts'))):
    parse_dts(f)

def lookup(fq, name, seen=None):
    seen = seen or set()
    if fq in seen or fq not in classes: return []
    seen.add(fq)
    res = list(classes[fq]["members"].get(name, []))
    for p in classes[fq]["parents"]:
        res += lookup(p, name, seen)
    return res

# ------------------------------------------------------------------ stubs
parser = Parser(Language(cs.language()))
problems, checked, unverifiable = [], 0, set()

def text(n, src): return src[n.start_byte:n.end_byte].decode('utf-8')

def modifiers(n, src):
    return {text(c, src) for c in n.children if c.type == 'modifier'}

def nparams(n, src):
    pl = n.child_by_field_name('parameters')
    if pl is None: return 0, 0, False
    ps = [c for c in pl.children if c.type == 'parameter']
    has_params = any('params' in {text(m, src) for m in p.children if m.type == 'modifier'} for p in ps)
    nopt = sum(1 for p in ps if any(c.type == '=' for c in p.children))
    return len(ps) - nopt, len(ps), has_params

def walk(node, src, ns, cls, fname):
    global checked
    for c in node.children:
        t = c.type
        if t in ('namespace_declaration', 'file_scoped_namespace_declaration'):
            name = text(c.child_by_field_name('name'), src)
            body = c.child_by_field_name('body') or c
            walk(body, src, (ns + '.' if ns else '') + name, None, fname)
        elif t in ('class_declaration', 'struct_declaration', 'enum_declaration', 'interface_declaration'):
            name = text(c.child_by_field_name('name'), src)
            fq = (cls + '.' if cls else (ns + '.' if ns else '')) + name if not cls else cls + '.' + name
            if fq not in classes:
                unverifiable.add(fq)
            body = c.child_by_field_name('body')
            if body is not None: walk(body, src, ns, fq, fname)
        elif t == 'declaration_list' or t == 'enum_member_declaration_list':
            walk(c, src, ns, cls, fname)
        elif cls and cls in classes:
            mods = modifiers(c, src)
            static = 'static' in mods or 'const' in mods
            if t == 'method_declaration':
                name = text(c.child_by_field_name('name'), src)
                nreq, nmax, hasp = nparams(c, src)
                cands = [m for m in lookup(cls, name) if m[1] == 'method']
                checked += 1
                if not cands:
                    problems.append(f"{fname}: {cls}.{name}() ABSENT de l'API Unity 6")
                else:
                    if not any(m[0] == static for m in cands):
                        problems.append(f"{fname}: {cls}.{name}() statique={static} mais Unity : statique={cands[0][0]}")
                    if not any(m[2] <= nmax and nreq <= m[3] for m in cands) and not hasp:
                        sig = ', '.join(f"{m[2]}..{m[3]}" for m in cands)
                        problems.append(f"{fname}: {cls}.{name}() {nreq}..{nmax} param. ; surcharges Unity : {sig}")
            elif t == 'constructor_declaration':
                nreq, nmax, _ = nparams(c, src)
                cands = lookup(cls, '.ctor')
                checked += 1
                if cands and not any(m[2] <= nmax and nreq <= m[3] for m in cands):
                    problems.append(f"{fname}: constructeur {cls}({nmax} param.) absent ; Unity : {[ (m[2], m[3]) for m in cands]}")
            elif t in ('property_declaration', 'field_declaration', 'event_field_declaration'):
                if t == 'property_declaration':
                    names = [text(c.child_by_field_name('name'), src)]
                else:
                    vd = [x for x in c.children if x.type == 'variable_declaration']
                    names = [text(v.child_by_field_name('name'), src) for v in vd[0].children if v.type == 'variable_declarator'] if vd else []
                for name in names:
                    cands = [m for m in lookup(cls, name) if m[1] in ('prop', 'field', 'enum')]
                    checked += 1
                    if not cands:
                        problems.append(f"{fname}: {cls}.{name} ABSENT de l'API Unity 6")
                    elif not any(m[0] == static for m in cands):
                        problems.append(f"{fname}: {cls}.{name} statique={static} mais Unity : statique={cands[0][0]}")
            elif t == 'enum_member_declaration':
                name = text(c.child_by_field_name('name'), src)
                checked += 1
                if not lookup(cls, name):
                    problems.append(f"{fname}: valeur d'énumération {cls}.{name} ABSENTE")

for f in sorted(glob.glob(os.path.join(STUBS, '**', '*.cs'), recursive=True)):
    src = open(f, 'rb').read()
    walk(parser.parse(src).root_node, src, '', None, os.path.relpath(f, STUBS))

print(f"Définitions Unity 6 chargées : {len(classes)} types")
print(f"Membres de stubs vérifiés : {checked}")
print(f"\nTypes NON couverts par les définitions (à vérifier autrement) : {len(unverifiable)}")
for u in sorted(unverifiable): print("   ", u)
print(f"\nPROBLÈMES : {len(problems)}")
for p in problems: print("  ✗", p)
