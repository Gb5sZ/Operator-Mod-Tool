#!/usr/bin/env python3
"""Coloca uma versao nova de um mod no catalogo.

  publicar.py <id> <versao> <pacote.zip ou mod.dll> <url base dos arquivos da release> <pasta de saida> [novidades]

Aceita o mesmo ZIP que a equipe ja monta: procura a DLL do mod (ou os dados do Brasil EB) dentro dele.
Escreve em <pasta de saida> os arquivos que vao para a release e atualiza catalogo.json.
"""
import hashlib, io, json, os, re, sys, zipfile

RAIZ = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CATALOGO = os.environ.get("OMT_CATALOGO_SAIDA", os.path.join(RAIZ, "catalogo.json"))
PARTES_EB = os.path.join(os.path.dirname(CATALOGO), "partes-brasileb.json")


def erro(t):
    sys.exit("ERRO: " + t)


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def parte(p, base):
    return {"url": base.rstrip("/") + "/" + os.path.basename(p), "sha256": sha(p), "tam": os.path.getsize(p)}


def num(v):
    return tuple(int(x) for x in v.split("."))


def grava_zip(p, itens):
    # data fixa: o mesmo conteudo da sempre o mesmo zip
    with zipfile.ZipFile(p, "w") as z:
        for nome, dados, comprime in itens:
            i = zipfile.ZipInfo(nome, (2026, 1, 1, 0, 0, 0))
            z.writestr(i, dados, zipfile.ZIP_DEFLATED if comprime else zipfile.ZIP_STORED)


def dll(m, pacote, saida, base):
    if pacote.lower().endswith(".dll"):
        dados = open(pacote, "rb").read()
    else:
        with zipfile.ZipFile(pacote) as z:
            a = [n for n in z.namelist() if n.replace("\\", "/").split("/")[-1].lower() == m["arquivo"].lower()]
            if len(a) != 1:
                erro("esperava um %s no pacote e achei %d" % (m["arquivo"], len(a)))
            dados = z.read(a[0])
    if dados[:2] != b"MZ":
        erro(m["arquivo"] + " nao e uma DLL")
    p = os.path.join(saida, m["arquivo"])
    open(p, "wb").write(dados)
    return [parte(p, base)]


def brasileb(m, versao, pacote, saida, base):
    with zipfile.ZipFile(pacote) as z:
        pasta = [n[: -len("lista.tsv")] for n in z.namelist() if n.endswith("dados/lista.tsv")]
        if len(pasta) != 1:
            erro("nao achei dados/lista.tsv no pacote")
        pasta = pasta[0]
        lista = z.read(pasta + "lista.tsv")
        usa = sorted({l.split("\t")[0] for l in lista.decode("utf-8").splitlines() if l})
        falta = [n for n in usa if pasta + n not in z.NameToInfo]
        if falta:
            erro("faltam arquivos no pacote: " + ", ".join(falta[:5]))
        partes = json.load(open(PARTES_EB, encoding="utf-8")) if os.path.exists(PARTES_EB) else []
        partes = [p for p in partes if set(p["nomes"]) & set(usa)]
        tem = {n for p in partes for n in p["nomes"]}
        novos = [n for n in usa if n not in tem]
        if novos:       # so o que mudou vira download novo; os nomes vem do conteudo
            p = os.path.join(saida, "brasileb-dados-%s.zip" % versao)
            grava_zip(p, ((n, z.read(pasta + n), False) for n in novos))
            partes.append(dict(parte(p, base), nomes=novos))
        ind = os.path.join(saida, "brasileb-indice-%s.zip" % versao)
        itens = [("lista.tsv", lista, True)]
        for n in ("desbloqueio/Achievements.es3", "desbloqueio/GameProgression.es3"):
            itens.append((n, z.read(pasta + n), True))
        grava_zip(ind, itens)
    json.dump(partes, open(PARTES_EB, "w", encoding="utf-8"), indent=1)
    return [{k: p[k] for k in ("url", "sha256", "tam")} for p in partes] + [parte(ind, base)]


def main():
    if len(sys.argv) < 6:
        sys.exit(__doc__)
    mid, versao, pacote, base, saida = sys.argv[1:6]
    # novidade em portugues; uma linha comecando com "EN:" vai para quem usa em ingles
    linhas = (sys.argv[6] if len(sys.argv) > 6 else "").splitlines()
    novidades = " ".join(" ".join(l for l in linhas if not l.strip().upper().startswith("EN:")).split())[:300]
    ingles = " ".join(" ".join(l.strip()[3:] for l in linhas if l.strip().upper().startswith("EN:")).split())[:300]
    if not re.fullmatch(r"\d+(\.\d+){1,3}", versao):
        erro("versao invalida: " + versao)
    c = json.load(open(CATALOGO, encoding="utf-8"))
    m = next((x for x in c["mods"] if x["id"] == mid), None)
    if m is None:
        erro("o mod '%s' nao esta em catalogo.json. Acrescente nome, descricao e arquivo la primeiro." % mid)
    if m.get("partes") and num(versao) < num(m["versao"]):
        erro("a versao %s e mais antiga que a publicada (%s)" % (versao, m["versao"]))
    os.makedirs(saida, exist_ok=True)
    novas = brasileb(m, versao, pacote, saida, base) if m["tipo"] == "brasileb" else dll(m, pacote, saida, base)
    if m["tipo"] == "dll" and m.get("partes") and m["partes"][0]["sha256"] != novas[0]["sha256"]:
        m.setdefault("antigas", {})[m["partes"][0]["sha256"]] = m["versao"]
    m["partes"], m["versao"], m["novidades"] = novas, versao, novidades
    m.pop("novidadesEn", None)
    if ingles:
        m["novidadesEn"] = ingles
    with open(CATALOGO, "w", encoding="utf-8", newline="\n") as f:
        json.dump(c, f, ensure_ascii=False, indent=1)
        f.write("\n")
    print("%s %s: %s" % (m["nome"], versao, ", ".join(sorted(os.listdir(saida)))))


if __name__ == "__main__":
    main()
