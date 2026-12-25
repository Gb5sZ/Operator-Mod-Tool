// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

using static OperatorModTool.Lingua;

namespace OperatorModTool
{
    /// Nome e versao que todo mod do MelonLoader traz dentro da DLL (atributo MelonInfo). Le os bytes, nao executa nada.
    public class Melon
    {
        public string Nome, Versao;

        public static Melon Ler(byte[] d)
        {
            if (d.Length < 64 || d[0] != 'M' || d[1] != 'Z' || Achar(d, "MelonInfoAttribute") < 0) return null;
            for (int i = 0; i + 8 < d.Length; i++)
            {
                if (d[i] != 1 || d[i + 1] != 0) continue;
                int p = i + 2;
                string tipo = Texto(d, ref p); if (tipo == null || !Regex.IsMatch(tipo, @"^[\w.+`]+(,.*)?$")) continue;
                string nome = Texto(d, ref p); if (nome == null) continue;
                string ver = Texto(d, ref p); if (ver == null || !Regex.IsMatch(ver, @"^v?\d+(\.\d+)*[\w.+ -]*$")) continue;
                if (Texto(d, ref p) == null) continue;               // autor
                return new Melon { Nome = nome.Trim(), Versao = ver.TrimStart('v').Trim() };
            }
            return null;
        }

        static string Texto(byte[] d, ref int p)
        {
            if (p >= d.Length) return null;
            int n = d[p++];
            if (n == 0 || n == 0xFF) return null;
            if ((n & 0x80) != 0) { if ((n & 0xC0) != 0x80 || p >= d.Length) return null; n = (n & 0x3F) << 8 | d[p++]; }
            if (n > 400 || p + n > d.Length) return null;
            for (int i = p; i < p + n; i++) if (d[i] < 32) return null;
            string s = Encoding.UTF8.GetString(d, p, n); p += n;
            return s.IndexOf('\uFFFD') >= 0 ? null : s;
        }

        public static int Achar(byte[] d, string t)
        {
            var b = Encoding.ASCII.GetBytes(t);
            for (int i = Array.IndexOf(d, b[0]); i >= 0 && i + b.Length <= d.Length; i = Array.IndexOf(d, b[0], i + 1))
            { int k = 1; while (k < b.Length && d[i + k] == b[k]) k++; if (k == b.Length) return i; }
            return -1;
        }
    }

    /// Um mod instalado por este programa.
    public class Mod
    {
        public const string EB = "brasil-eb";
        public string id { get; set; }
        public string nome { get; set; }
        public string versao { get; set; }
        public string descricao { get; set; }
        public List<string> arquivos { get; set; }                       // relativos a pasta do jogo, ex.: Mods/X.dll
        [ScriptIgnore] public Dictionary<string, byte[]> Conteudo;       // so ao ler o ZIP
        [ScriptIgnore] public string Zip;
        [ScriptIgnore] public bool Pacote { get { return id == EB; } }
    }

    /// Le um ZIP (ou DLL) de mod, sem mexer no jogo.
    public static class Leitor
    {
        class Ficha { public string nome { get; set; } public string nomeEn { get; set; } public string versao { get; set; } public string dll { get; set; } public string sha { get; set; } public string descricao { get; set; } public string descricaoEn { get; set; } }

        static readonly Encoding Latino = Encoding.GetEncoding(1252);

        public static List<Mod> Ler(string caminho)
        {
            string arq = Path.GetFileName(caminho);
            if (caminho.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            {
                var d = File.ReadAllBytes(caminho); var m = Melon.Ler(d);
                if (m == null) throw NaoServe(arq, d);
                return new List<Mod> { Novo(m, arq, d, null, "") };
            }
            try
            {
                using (var z = ZipFile.OpenRead(caminho))
                {
                    var tudo = z.Entries.Where(e => e.Name.Length > 0).ToList();
                    if (tudo.Any(e => Rel(e).EndsWith("dados/lista.tsv"))) return new List<Mod> { LerEB(tudo, caminho) };

                    var json = tudo.FirstOrDefault(e => e.Name.Equals("mod.json", StringComparison.OrdinalIgnoreCase));
                    Ficha f = null;
                    if (json != null) try { f = new JavaScriptSerializer().Deserialize<Ficha>(Texto(json)); } catch (Exception) { }
                    string desc = f != null ? (Pt ? f.descricao ?? f.descricaoEn : f.descricaoEn ?? f.descricao) : null;
                    if (string.IsNullOrEmpty(desc)) desc = Resumo(tudo);

                    var mods = new List<Mod>(); var extras = new Dictionary<string, byte[]>(); byte[] outra = null;
                    foreach (var e in tudo.Where(x => x.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)))
                    {
                        var pastas = Rel(e).Split('/').Reverse().Skip(1).ToList();
                        if (pastas.Any(p => p.Equals("MelonLoader", StringComparison.OrdinalIgnoreCase))) continue;     // quem cuida do carregador e o programa
                        if (!Regex.IsMatch(e.Name, @"^[\w][\w .()+-]{0,100}\.dll$")) continue;
                        var d = Bytes(e);
                        string casa = pastas.FirstOrDefault(p => p.Equals("Plugins", StringComparison.OrdinalIgnoreCase) || p.Equals("UserLibs", StringComparison.OrdinalIgnoreCase));
                        if (casa != null) { extras[(casa.Equals("Plugins", StringComparison.OrdinalIgnoreCase) ? "Plugins/" : "UserLibs/") + e.Name] = d; continue; }
                        var m = Melon.Ler(d);
                        if (m == null) { outra = d; continue; }
                        bool dela = f != null && e.Name.Equals(f.dll, StringComparison.OrdinalIgnoreCase);
                        if (dela && !string.IsNullOrEmpty(f.sha) && !Sha(d).Equals(f.sha, StringComparison.OrdinalIgnoreCase)) throw Defeito(arq);
                        mods.Add(Novo(m, e.Name, d, dela ? f : null, desc));
                    }
                    if (mods.Count == 0 && extras.Count > 0)
                    {   // so plugin ou biblioteca
                        string n = Path.GetFileNameWithoutExtension(extras.Keys.First()); var m = extras.Values.Select(Melon.Ler).FirstOrDefault(x => x != null);
                        mods.Add(new Mod { id = "x:" + n.ToLowerInvariant(), nome = m != null ? m.Nome : n, versao = m != null ? m.Versao : "", descricao = desc, arquivos = new List<string>(), Conteudo = new Dictionary<string, byte[]>() });
                    }
                    if (mods.Count == 0) throw NaoServe(arq, outra);
                    foreach (var x in extras) { mods[0].Conteudo[x.Key] = x.Value; mods[0].arquivos.Add(x.Key); }
                    return mods;
                }
            }
            catch (InvalidDataException) { throw new Aviso(arq + T(" está incompleto ou não é um ZIP. Baixe de novo.", " is incomplete or not a ZIP. Download it again.")); }
        }

        static Mod Novo(Melon m, string arquivo, byte[] d, Ficha f, string desc)
        {
            string nome = f != null ? (Pt ? f.nome ?? f.nomeEn : f.nomeEn ?? f.nome) : null, rel = "Mods/" + arquivo;
            return new Mod
            {
                id = m.Nome.ToLowerInvariant(), nome = Regex.Replace(string.IsNullOrEmpty(nome) ? m.Nome : nome, @"^OPERATOR\s*-\s*", ""),
                versao = f != null && !string.IsNullOrEmpty(f.versao) ? f.versao : m.Versao, descricao = desc,
                arquivos = new List<string> { rel }, Conteudo = new Dictionary<string, byte[]> { { rel, d } }
            };
        }

        static Mod LerEB(List<ZipArchiveEntry> tudo, string caminho)
        {
            var v = tudo.FirstOrDefault(e => Rel(e).EndsWith("dados/versao.json")); string ver = null;
            if (v != null) try { ver = new JavaScriptSerializer { MaxJsonLength = 8 << 20 }.Deserialize<Dictionary<string, object>>(Texto(v))["versao"] as string; } catch (Exception) { }
            if (string.IsNullOrEmpty(ver)) throw Defeito(Path.GetFileName(caminho));
            return new Mod { id = Mod.EB, nome = "Brasil EB", versao = ver, descricao = Resumo(tudo), arquivos = new List<string>(), Zip = caminho };
        }

        /// Primeira frase do LEIA-ME, para a lista dizer o que o mod faz.
        static string Resumo(List<ZipArchiveEntry> tudo)
        {
            var nomes = Pt ? new[] { "LEIA", "README" } : new[] { "README", "LEIA" };
            var e = nomes.Select(n => tudo.FirstOrDefault(x => x.Name.StartsWith(n, StringComparison.OrdinalIgnoreCase) && x.Length < 200000 && Regex.IsMatch(x.Name, @"\.(txt|md)$", RegexOptions.IgnoreCase))).FirstOrDefault(x => x != null);
            if (e == null) return "";
            var linhas = Texto(e).Replace("\r", "").Split('\n'); var s = new StringBuilder(); bool dentro = false;
            foreach (var l in linhas)
            {
                string t = l.Trim();
                if (!dentro) { dentro = Regex.IsMatch(t, @"^\W*(O QUE FAZ|O QUE TEM|WHAT IT DOES|WHAT IT ADDS|DESCRI(ÇÃO|CAO|PTION))\W*$", RegexOptions.IgnoreCase); continue; }
                if (t.Length == 0) { if (s.Length > 0) break; continue; }
                if (t.StartsWith("- ") || t.StartsWith("* ")) { if (s.Length > 0 && s[s.Length - 1] != ':') { if (s[s.Length - 1] != '.') s.Append('.'); } t = t.Substring(2); }
                s.Append(s.Length > 0 ? " " : "").Append(t);
            }
            string r = s.ToString();
            if (r.Length <= 200) return r;
            int f = r.LastIndexOf(". ", 200, StringComparison.Ordinal);
            return f > 60 ? r.Substring(0, f + 1) : r.Substring(0, r.LastIndexOf(' ', 195)) + "...";
        }

        static Aviso Defeito(string arq) { return new Aviso(arq + T(" veio com defeito. Baixe o ZIP de novo.", " is damaged. Download the ZIP again.")); }

        static Aviso NaoServe(string arq, byte[] dll)
        {
            if (dll != null && Melon.Achar(dll, "BepInPlugin") >= 0) return new Aviso(arq + T(" é um mod para o BepInEx. Este programa instala mods do MelonLoader.", " is a BepInEx mod. This program installs MelonLoader mods."));
            return new Aviso(arq + T(" não parece um mod: não achei dentro dele uma DLL feita para o MelonLoader.", " does not look like a mod: there is no DLL made for MelonLoader inside it."));
        }

        static string Rel(ZipArchiveEntry e) { return e.FullName.Replace('\\', '/'); }
        static byte[] Bytes(ZipArchiveEntry e)
        {
            if (e.Length > 300L << 20) throw new Aviso(e.Name + T(" é grande demais.", " is too large."));
            using (var s = e.Open()) using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
        }
        static string Texto(ZipArchiveEntry e)
        {
            var b = Bytes(e); string t = Encoding.UTF8.GetString(b);
            return (t.IndexOf('\uFFFD') >= 0 ? Latino.GetString(b) : t).TrimStart('\uFEFF');
        }
        public static string Sha(byte[] d) { using (var s = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(s.ComputeHash(d)).Replace("-", "").ToLowerInvariant(); }
    }

    /// O que este programa instalou. So entra aqui o que a pessoa arrastou.
    public static class Mods
    {
        static string Lista { get { return Path.Combine(Pastas.Dados, "mods.json"); } }

        static List<Mod> Tudo()
        {
            try { return File.Exists(Lista) ? new JavaScriptSerializer().Deserialize<List<Mod>>(File.ReadAllText(Lista)) ?? new List<Mod>() : new List<Mod>(); }
            catch { return new List<Mod>(); }
        }
        static void Gravar(List<Mod> l) { File.WriteAllText(Lista, new JavaScriptSerializer().Serialize(l)); }

        static string Em(Jogo j, string rel)
        {
            if (!Regex.IsMatch(rel, @"^(Mods|Plugins|UserLibs)/[^/\\:]+\.dll$", RegexOptions.IgnoreCase)) throw new Aviso(T("Caminho inválido: ", "Invalid path: ") + rel);
            return Path.Combine(j.Raiz, rel.Replace('/', Path.DirectorySeparatorChar));
        }

        /// Instalados e ainda presentes no jogo.
        public static List<Mod> Listar(Jogo j)
        {
            return Tudo().Where(m => m.Pacote ? BrasilEB.Instalada(j) != null : m.arquivos != null && m.arquivos.Count > 0 && m.arquivos.Any(a => File.Exists(Em(j, a)))).ToList();
        }

        /// Mods que estao no jogo mas nao passaram por aqui.
        public static List<string> DeFora(Jogo j)
        {
            var l = Listar(j); var nossos = new HashSet<string>(l.SelectMany(m => m.arquivos).Select(a => Path.GetFullPath(Em(j, a))), StringComparer.OrdinalIgnoreCase);
            var r = j.Codigos().Where(f => !nossos.Contains(Path.GetFullPath(f))).Select(Path.GetFileName).ToList();
            if (BrasilEB.Instalada(j) != null && !l.Any(m => m.Pacote)) r.Add("Brasil EB");
            return r;
        }

        public static void Instalar(Jogo j, Mod m, Andamento diz)
        {
            j.ExigirFechado();
            if (m.Pacote) BrasilEB.Instalar(j, m.versao, m.Zip, diz);
            else
            {
                Carregador.Garantir(j, diz);
                diz(T("Instalando ", "Installing ") + m.nome + "...", -1);
                var antes = Tudo().Where(x => x.id == m.id && x.arquivos != null).SelectMany(x => x.arquivos).ToList();
                antes.AddRange(MesmoMod(j, m));
                foreach (var c in m.Conteudo) Gravar(Em(j, c.Key), c.Value);
                foreach (var a in antes.Distinct(StringComparer.OrdinalIgnoreCase))
                    if (!m.Conteudo.Keys.Contains(a, StringComparer.OrdinalIgnoreCase) && !Usado(a, m.id) && File.Exists(Em(j, a))) File.Delete(Em(j, a));
                Thread.Sleep(300);
                foreach (var c in m.Conteudo)
                    if (!File.Exists(Em(j, c.Key)) || Motor.Sha(Em(j, c.Key)) != Leitor.Sha(c.Value))
                        throw new Aviso(T("O arquivo ", "The file ") + c.Key + T(" sumiu ou mudou logo depois de copiado. Quase sempre é o antivírus.\nAbra o histórico de proteção dele, veja o nome da ameaça e avise quem fez o mod.", " disappeared or changed right after it was copied. It is almost always the antivirus.\nOpen its protection history, note the threat name and tell the mod's author."));
            }
            var l = Tudo(); l.RemoveAll(x => x.id == m.id); l.Add(m); Gravar(l);
        }

        static void Gravar(string alvo, byte[] d)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(alvo));
            string novo = alvo + ".novo";
            File.WriteAllBytes(novo, d);
            if (File.Exists(alvo)) File.Delete(alvo);
            File.Move(novo, alvo);
        }

        /// O mesmo mod com outro nome de arquivo carregaria duas vezes.
        static IEnumerable<string> MesmoMod(Jogo j, Mod m)
        {
            if (!Directory.Exists(j.Mods) || m.id.StartsWith("x:")) return new string[0];
            return Directory.GetFiles(j.Mods, "*.dll").Where(f => { var x = Melon.Ler(File.ReadAllBytes(f)); return x != null && x.Nome.ToLowerInvariant() == m.id; }).Select(f => "Mods/" + Path.GetFileName(f)).ToList();
        }

        static bool Usado(string arquivo, string menos) { return Tudo().Any(x => x.id != menos && x.arquivos != null && x.arquivos.Contains(arquivo, StringComparer.OrdinalIgnoreCase)); }

        public static void Remover(Jogo j, Mod m, Andamento diz)
        {
            j.ExigirFechado();
            diz(T("Removendo ", "Removing ") + m.nome + "...", -1);
            Aviso aviso = null;
            if (m.Pacote) try { BrasilEB.Remover(j, diz); } catch (Aviso a) { if (BrasilEB.Instalada(j) != null) throw; aviso = a; }
            else
            {
                foreach (var a in m.arquivos) if (!Usado(a, m.id) && File.Exists(Em(j, a))) File.Delete(Em(j, a));
                Carregador.TirarSeSobrou(j);
            }
            var l = Tudo(); l.RemoveAll(x => x.id == m.id); Gravar(l);
            if (aviso != null) throw aviso;
        }

        /// Deixa o jogo sem mod nenhum, venha de onde vier. O que sai vai para a Lixeira.
        public static void Limpar(Jogo j, Andamento diz)
        {
            j.ExigirFechado();
            Aviso aviso = null;
            if (BrasilEB.Instalada(j) != null) try { BrasilEB.Remover(j, diz); } catch (Aviso a) { if (BrasilEB.Instalada(j) != null) throw; aviso = a; }
            diz(T("Tirando os mods...", "Removing the mods..."), -1);
            foreach (var n in new[] { "Mods", "Plugins", "UserLibs", "UserData" }) Lixeira(j.Em(n));
            Carregador.Tirar(j);
            foreach (var d in Directory.GetDirectories(j.Raiz, "_BrasilEB_backup-*")) Lixeira(d);
            Gravar(new List<Mod>());
            if (aviso != null) throw aviso;
        }

        static void Lixeira(string p)
        {
            if (!Directory.Exists(p)) return;
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) { Directory.Delete(p, true); return; }
            ParaLixeira(p);
        }
        static void ParaLixeira(string p)
        { Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(p, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin); }
    }
}
