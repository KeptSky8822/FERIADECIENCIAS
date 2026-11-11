import re, json, sys
p = r"Assets/Scenes/DueloScene.unity"
try:
    txt = open(p, encoding="utf-8").read()
except Exception as e:
    print(e)
    sys.exit(1)
docs = re.split(r"^--- !u!(\d+) &(\d+).*$", txt, flags=re.M)
objs = {}
for i in range(1, len(docs), 3):
    cls = docs[i]; oid = docs[i+1]; body = docs[i+2]
    objs[oid] = (cls, body)
names = {}
for oid,(cls,body) in objs.items():
    if cls == "1":
        m = re.search(r"m_Name: (.*)", body)
        names[oid] = m.group(1).strip() if m else "?"
rts = {}
for oid,(cls,body) in objs.items():
    if cls == "224":
        g = re.search(r"m_GameObject: \{fileID: (\d+)\}", body)
        chm = re.search(r"m_Children:(.*?)(?:m_Father:|\Z)", body, re.S)
        ch = []
        if chm:
            ch = re.findall(r"- \{fileID: (\d+)\}", chm.group(1))
        fa = re.search(r"m_Father: \{fileID: (\d+)\}", body)
        rts[oid] = (g.group(1) if g else "0", ch, fa.group(1) if fa else "0")
child_of = {}
for rt,(g,ch,fa) in rts.items():
    if g != "0":
        child_of[g] = fa
comps = {}
for oid,(cls,body) in objs.items():
    g = re.search(r"m_GameObject: \{fileID: (\d+)\}", body)
    if cls == "114" and g:
        s = re.search(r"m_Script: \{fileID: \d+, guid: (\w+)", body)
        comps.setdefault(g.group(1), []).append("Mono:"+ (s.group(1) if s else "?"))
    elif g and cls in ("224","222","223","225","1","2"):
        pass
# list components less verbose
def children(g):
    out=[]
    for rt,(gg,ch,fa) in rts.items():
        if gg==g:
            out=ch
    res=[]
    for rt in out:
        gg,ch2,fa = rts[rt]
        res.append(gg)
    return res

def tree(g, depth=0, maxd=12):
    if depth>maxd: return
    nm = names.get(g,"?")
    cs = comps.get(g,[])
    # skip noisy
    csf = []
    for c in cs:
        if c.startswith("Mono:"): csf.append(c)
        elif c not in ("1","2","224","222","223","225"): csf.append(c)
    print("  "*depth + nm + " [" + g + "]" + (" {" + ",".join(csf[:6]) + "}" if csf else ""))
    for c in children(g):
        tree(c, depth+1, maxd)

for g,n in names.items():
    if n in ("HUD_Canvas","MainMenuPanel","panel_Ranking","Optionspanel","WinScreen","LoseScreen","LobbyPanel","rankingPanel"):
        print("=== ", n, g)
        tree(g)
        print()
