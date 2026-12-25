// Mesma logica do instalador original do pacote Brasil EB (mod.ps1), em C#.
// Usa a mesma pasta de backup, entao assume uma instalacao feita pelo .bat.
// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

namespace OperatorModTool
{
    public static class BrasilEB
    {
        class Item { public string Dif, Dest, Tipo, Mod, Fonte, Modo, Orig; public bool Ok; }
        class Velho { public string Dest, Tipo, Mod, Orig; }

        static string Dados(Jogo j) { return j.Em("OPERATOR_Data"); }
        static string Copia(Jogo j) { return j.Em("_BrasilEB_backup"); }
        static string Lista(Jogo j) { return Path.Combine(Copia(j), "instalado.tsv"); }
        static string Junto(string raiz, string rel)
        {
            if (rel.Contains("..") || Path.IsPathRooted(rel) || rel.Contains(":")) throw new Aviso("O pacote Brasil EB tem um caminho inválido.");
            return Path.Combine(raiz, rel.Replace('/', Path.DirectorySeparatorChar));
        }

        public static string Instalada(Jogo j)
        {
            if (!File.Exists(Lista(j))) return null;
            string v = Path.Combine(Copia(j), "versao.txt");
            return File.Exists(v) ? File.ReadAllText(v).Trim() : "?";
        }

        static List<Velho> LerInstalado(Jogo j)
        {
            return File.ReadAllLines(Lista(j)).Where(l => l.Length > 0).Select(l => l.Split('\t'))
                .Select(c => new Velho { Dest = c[0], Tipo = c[1], Mod = c[2], Orig = c.Length > 3 ? c[3] : "" }).ToList();
        }

        static bool Tem(string lista, string sha) { return lista.Split('|').Contains(sha); }

        static void Copiar(string de, string para)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(para));
            File.Copy(de, para, true);
        }

        /// Todos os arquivos dos zips baixados, pelo nome.
        sealed class Pacote : IDisposable
        {
            readonly List<ZipArchive> _z = new List<ZipArchive>();
            readonly Dictionary<string, ZipArchiveEntry> _e = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
            public Pacote(IEnumerable<string> zips)
            { foreach (var f in zips) { var z = ZipFile.OpenRead(f); _z.Add(z); foreach (var e in z.Entries) if (e.Name.Length > 0)
              {   // aceita o ZIP da equipe, com tudo dentro de .../dados/
                  string n = e.FullName.Replace('\\', '/'); int i = n.LastIndexOf("dados/", StringComparison.OrdinalIgnoreCase);
                  _e[i >= 0 ? n.Substring(i + 6) : n] = e;
              } } }
            public ZipArchiveEntry Pega(string nome)
            { ZipArchiveEntry e; if (!_e.TryGetValue(nome, out e)) throw new Aviso("O pacote Brasil EB está incompleto (" + nome + "). Nada foi alterado."); return e; }
            public string[] Linhas(string nome) { using (var r = new StreamReader(Pega(nome).Open())) return r.ReadToEnd().Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries); }
            public void Dispose() { foreach (var z in _z) z.Dispose(); }
        }

        static Pacote Abrir(ModInfo m, Andamento diz)
        {
            int i = 0;
            return new Pacote(m.partes.Select(p => Rede.Trazer(p, m.nome + (m.partes.Count > 1 ? " (" + ++i + "/" + m.partes.Count + ")" : ""), diz)).ToList());
        }

        public static void Instalar(Jogo j, ModInfo m, Andamento diz) { using (var pac = Abrir(m, diz)) Instalar(j, m.versao, pac, diz); }

        static void Instalar(Jogo j, string versao, Pacote pac, Andamento diz)
        {
            string D = Dados(j), BK = Copia(j), M = Lista(j), TMP = j.Em("_BrasilEB_temp");
            var L = pac.Linhas("lista.tsv").Select(l => l.Split('\t'))
                .Select(c => new Item { Dif = c[0], Dest = c[1], Tipo = c[2], Mod = c[3], Fonte = c[4], Modo = c[5], Orig = c[6] }).ToList();
            foreach (var x in L) if (!Regex.IsMatch(x.Dif, @"^[A-Za-z0-9]+\.dat$")) throw new Aviso("O pacote Brasil EB tem um item inválido.");

            // o que uma versao anterior deixou no jogo; os originais dela estao no backup
            bool sobe = File.Exists(M);
            var antes = new Dictionary<string, Velho>(StringComparer.OrdinalIgnoreCase);
            if (sobe) foreach (var v in LerInstalado(j)) antes[v.Dest] = v;
            var visto = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Func<string, string> agora = r =>
            { string s; if (!visto.TryGetValue(r, out s)) { string f = Junto(D, r); visto[r] = s = File.Exists(f) ? Motor.Sha(f) : ""; } return s; };
            Func<string, string> original = r =>
            { Velho a; return antes.TryGetValue(r, out a) && a.Tipo == "troca" && Tem(a.Mod, agora(r)) ? Junto(BK, r) : Junto(D, r); };

            // 1. conferir a versao do jogo
            var fontes = new HashSet<string>(StringComparer.OrdinalIgnoreCase); int n = 0;
            foreach (var x in L)
            {
                diz("Brasil EB: conferindo a versão do jogo...", 0.2 * n++ / L.Count);
                if (!fontes.Add(x.Fonte)) continue;
                string f = original(x.Fonte);
                if (!File.Exists(f) || Motor.Sha(f) != x.Orig)
                    throw new Aviso("O arquivo " + x.Fonte + " não é o original da versão que o Brasil EB usa. Ou o jogo atualizou, ou já tem outro mod.\n"
                        + "Remova o Brasil EB aqui, se ele já estava instalado. Depois, na Steam: Propriedades > Arquivos instalados > Verificar integridade. Então instale de novo.\n"
                        + "Se continuar, o mod precisa ser refeito para a versão nova. Nada foi alterado.");
            }
            foreach (var x in L)
            {
                string hj = agora(x.Dest); x.Ok = hj == x.Mod;
                Velho a;
                if (x.Tipo == "novo" && hj != "" && !x.Ok && !(antes.TryGetValue(x.Dest, out a) && Tem(a.Mod, hj)))
                    throw new Aviso("Já existe um arquivo diferente em " + x.Dest + ". Nada foi alterado.");
            }
            var dest = new HashSet<string>(L.Select(x => x.Dest), StringComparer.OrdinalIgnoreCase);
            var sobra = antes.Values.Where(v => !dest.Contains(v.Dest)).ToList();
            var faz = L.Where(x => !x.Ok).ToList();

            Action<bool> grava = trans =>
            {
                var w = new List<string>();
                foreach (var x in L)
                {
                    string m2 = x.Mod; Velho a;
                    if (trans && antes.TryGetValue(x.Dest, out a)) m2 = string.Join("|", new[] { x.Mod }.Concat(a.Mod.Split('|')).Distinct());
                    w.Add(string.Join("\t", x.Dest, x.Tipo, m2, x.Orig));
                }
                if (trans) w.AddRange(sobra.Select(v => string.Join("\t", v.Dest, v.Tipo, v.Mod, v.Orig)));
                File.WriteAllLines(M, w);
            };
            if (sobe && faz.Count == 0 && sobra.Count == 0) { grava(false); File.WriteAllText(Path.Combine(BK, "versao.txt"), versao); return; }
            if (new DriveInfo(Path.GetPathRoot(Path.GetFullPath(j.Raiz))).AvailableFreeSpace < 2L << 30) throw new Aviso("Precisa de 2 GB livres no disco do jogo. Nada foi alterado.");

            try
            {
                // 2. montar tudo numa pasta temporaria e conferir
                if (Directory.Exists(TMP)) Directory.Delete(TMP, true);
                Directory.CreateDirectory(TMP);
                n = 0;
                foreach (var x in faz)
                {
                    diz("Brasil EB: montando os arquivos, " + (n + 1) + " de " + faz.Count, 0.2 + 0.6 * n++ / faz.Count);
                    string dif = Path.Combine(TMP, "entrada.tmp"), t = Path.Combine(TMP, x.Dif);
                    pac.Pega(x.Dif).ExtractToFile(dif, true);
                    Motor.Aplica(original(x.Fonte), x.Modo, dif, t);
                    if (Motor.Sha(t) != x.Mod) throw new Aviso("A conferência de " + x.Dest + " falhou. Nada foi alterado.");
                }
                // 3. backup dos originais
                j.ExigirFechado();
                if (!sobe) { if (Directory.Exists(BK)) Directory.Move(BK, BK + "-incompleto-" + Hora()); Directory.CreateDirectory(BK); }
                n = 0;
                foreach (var x in L)
                {
                    diz("Brasil EB: guardando os originais...", 0.8 + 0.1 * n++ / L.Count);
                    if (x.Tipo != "troca") continue;
                    string o = Junto(BK, x.Dest);
                    if (File.Exists(o) && Motor.Sha(o) == x.Orig) continue;
                    Copiar(Junto(D, x.Dest), o);
                    if (Motor.Sha(o) != x.Orig) throw new Aviso("O backup de " + x.Dest + " falhou. O jogo não foi alterado.");
                }
                grava(true);
                // 4. trocar
                try
                {
                    n = 0;
                    foreach (var x in faz)
                    {
                        diz("Brasil EB: instalando...", 0.9 + 0.1 * n++ / faz.Count);
                        string a = Junto(D, x.Dest);
                        Copiar(Path.Combine(TMP, x.Dif), a);
                        if (Motor.Sha(a) != x.Mod) throw new IOException("cópia falhou: " + x.Dest);
                    }
                    foreach (var v in sobra)
                    {
                        string a = Junto(D, v.Dest);
                        if (!Tem(v.Mod, agora(v.Dest))) continue;
                        if (v.Tipo == "troca") { Copiar(Junto(BK, v.Dest), a); if (Motor.Sha(a) != v.Orig) throw new IOException("cópia falhou: " + v.Dest); }
                        else File.Delete(a);
                    }
                }
                catch (Exception e)
                {
                    diz("Deu erro no meio, desfazendo...", -1);
                    int ruim = 0;
                    foreach (var v in L.Select(x => new Velho { Dest = x.Dest, Tipo = x.Tipo, Orig = x.Orig }).Concat(sobra))
                        try
                        {
                            string a = Junto(D, v.Dest);
                            if (v.Tipo == "troca") { if (Motor.Sha(a) != v.Orig) Copiar(Junto(BK, v.Dest), a); }
                            else if (File.Exists(a)) File.Delete(a);
                        }
                        catch { ruim++; }
                    if (ruim > 0) throw new Aviso("A instalação falhou e " + ruim + " arquivo(s) não voltaram ao original.\nFeche o jogo e outros programas que usem a pasta dele e clique em Remover no Brasil EB para terminar.\n(" + e.Message + ")");
                    Directory.Move(BK, BK + "-incompleto-" + Hora());
                    throw new Aviso("A instalação falhou e o jogo voltou ao original, sem o Brasil EB.\nFeche outros programas que usem a pasta do jogo e tente de novo.\n(" + e.Message + ")");
                }
                grava(false);
                File.WriteAllText(Path.Combine(BK, "versao.txt"), versao);
            }
            finally { try { if (Directory.Exists(TMP)) Directory.Delete(TMP, true); } catch { } }
        }

        public static void Remover(Jogo j, Andamento diz)
        {
            if (!File.Exists(Lista(j))) throw new Aviso("O Brasil EB não está instalado.");
            string D = Dados(j), BK = Copia(j); int pulou = 0, n = 0;
            var tudo = LerInstalado(j);
            foreach (var v in tudo)
            {
                diz("Removendo o Brasil EB...", (double)n++ / tudo.Count);
                string a = Junto(D, v.Dest);
                if (v.Tipo == "novo") { if (File.Exists(a) && Tem(v.Mod, Motor.Sha(a))) File.Delete(a); continue; }
                if (File.Exists(a)) { string s = Motor.Sha(a); if (!Tem(v.Mod, s)) { if (s != v.Orig) pulou++; continue; } }
                string o = Junto(BK, v.Dest);
                if (!File.Exists(o) || Motor.Sha(o) != v.Orig) throw new Aviso("O backup de " + v.Dest + " está danificado.\nNa Steam, use Propriedades > Arquivos instalados > Verificar integridade.");
                Copiar(o, a);
            }
            Directory.Move(BK, BK + "-usado-" + Hora());
            if (pulou > 0) throw new Aviso("O Brasil EB foi removido, mas não mexi em " + pulou + " arquivo(s) que o jogo atualizou.\nSe algo parecer errado, na Steam use Propriedades > Arquivos instalados > Verificar integridade.");
        }

        /// Libera missoes e itens de desafio. Guarda uma copia dos saves antes.
        public static string Desbloquear(Jogo j, ModInfo m, Andamento diz, string saves = null)
        {
            j.ExigirFechado();
            saves = saves ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow", "VECTOR INTERACTIVE", "OPERATOR", "Saves");
            if (!Directory.Exists(saves)) throw new Aviso("Abra o OPERATOR uma vez, entre no menu, feche e tente de novo.");
            using (var pac = Abrir(m, diz))
            {
                string b = saves + "-backup-" + Hora();
                foreach (var f in Directory.GetFiles(saves, "*", SearchOption.AllDirectories)) Copiar(f, b + f.Substring(saves.Length));
                Directory.CreateDirectory(Path.Combine(saves, "Save0"));
                pac.Pega("desbloqueio/Achievements.es3").ExtractToFile(Path.Combine(saves, "Achievements.es3"), true);
                pac.Pega("desbloqueio/GameProgression.es3").ExtractToFile(Path.Combine(saves, "Save0", "GameProgression.es3"), true);
                return b;
            }
        }

        static string Hora() { return DateTime.Now.ToString("yyyyMMdd-HHmmss"); }
    }
}
