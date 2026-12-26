# Tira os dados de depuracao embutidos (PDB) das DLLs de um ZIP. O codigo das DLLs nao muda.
import sys, struct, zipfile, zlib
def limpar(d):
    d = bytearray(d); pe = struct.unpack_from('<I', d, 0x3c)[0]
    if d[pe:pe+4] != b'PE\0\0': return d, 0
    n, opt = struct.unpack_from('<H', d, pe+6)[0], pe+24
    osz = struct.unpack_from('<H', d, pe+20)[0]
    dirs = opt + (112 if struct.unpack_from('<H', d, opt)[0] == 0x20b else 96)
    rva, size = struct.unpack_from('<II', d, dirs+6*8)
    if not rva: return d, 0
    off = None
    for i in range(n):
        s = opt+osz+i*40; vs, va, rs, ro = struct.unpack_from('<IIII', d, s+8)
        if va <= rva < va+max(vs, rs): off = rva-va+ro
    k = 0
    for e in range(off, off+size, 28):
        tipo, tam, _, p = struct.unpack_from('<IIII', d, e+12)
        if tipo in (2, 17) and p:
            d[p:p+tam] = bytes(tam); k += 1
        d[e:e+28] = bytes(28)
    struct.pack_into('<II', d, dirs+6*8, 0, 0)
    return d, k
ent, sai = sys.argv[1:3]
with zipfile.ZipFile(ent) as a, zipfile.ZipFile(sai, 'w', zipfile.ZIP_DEFLATED, compresslevel=9) as b:
    for i in a.infolist():
        d = a.read(i); k = 0
        if i.filename.endswith('.dll') and b'MPDB' in d: d, k = limpar(d); print(i.filename.split('/')[-1], k)
        z = zipfile.ZipInfo(i.filename, i.date_time); z.compress_type = zipfile.ZIP_DEFLATED; z.external_attr = i.external_attr
        b.writestr(z, bytes(d))
