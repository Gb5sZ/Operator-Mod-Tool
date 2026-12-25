// Operator Mod Tool - instalador dos mods da equipe para o OPERATOR
// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

using static OperatorModTool.Lingua;

namespace OperatorModTool
{
    /// Problema esperado, com texto pronto para a pessoa ler.
    public class Aviso : Exception { public Aviso(string t) : base(t) { } }

    public delegate void Andamento(string texto, double fracao);     // fracao < 0: sem medida

    // ---- catalogo publicado no GitHub ----

    public class Parte { public string url { get; set; } public string sha256 { get; set; } public long tam { get; set; } }

    public class ModInfo
    {
        public string id { get; set; }
        public string nome { get; set; }
        public string autor { get; set; }
        public string versao { get; set; }
        public string descricao { get; set; }
        public string novidades { get; set; }
        public string nomeEn { get; set; }
        public string descricaoEn { get; set; }
        public string novidadesEn { get; set; }
        public string tipo { get; set; }                // "dll" ou "brasileb"
        public string arquivo { get; set; }             // nome do .dll em Mods
        public List<Parte> partes { get; set; }
        public Dictionary<string, string> antigas { get; set; }     // sha256 -> versao, para dizer qual esta instalada
        /// Mod conhecido, mas sem arquivo ainda: a pessoa precisa trazer o ZIP.
        [ScriptIgnore] public bool SemArquivo { get { return partes.Count == 0; } }
        [ScriptIgnore] public long Tamanho { get { return partes.Sum(p => p.tam); } }
    }

    public class CarregadorInfo { public string versao { get; set; } public List<Parte> partes { get; set; } }
    public class LauncherInfo { public string versao { get; set; } public string pagina { get; set; } }

    public class Catalogo
    {
        public int formato { get; set; }
        public LauncherInfo launcher { get; set; }
        public string jogoTestado { get; set; }         // sha256 do GameAssembly.dll
        public CarregadorInfo carregador { get; set; }
        public List<ModInfo> mods { get; set; }

        public const string Endereco = "https://raw.githubusercontent.com/Gb5sZ/Operator-Mod-Tool/main/catalogo.json";
        public const string Pagina = "https://github.com/Gb5sZ/Operator-Mod-Tool";

        /// Catalogo de teste: caminho de um arquivo local. Sem isso, so o endereco oficial vale.
        public static readonly string Teste = Environment.GetEnvironmentVariable("OMT_CATALOGO");

        public static Catalogo Ler(string texto)
        {
            Catalogo c;
            try { c = new JavaScriptSerializer { MaxJsonLength = 8 << 20 }.Deserialize<Catalogo>(texto); }
            catch (Exception) { throw new Aviso(T("A lista de mods veio com defeito. Tente de novo em alguns minutos.", "The mod list arrived damaged. Try again in a few minutes.")); }
            if (c == null || c.mods == null || c.carregador == null || c.carregador.partes == null) throw new Aviso(T("A lista de mods veio incompleta. Tente de novo em alguns minutos.", "The mod list arrived incomplete. Try again in a few minutes."));
            if (c.formato > 1) throw new Aviso(T("Esta versão do Operator Mod Tool é antiga demais para a lista atual. Baixe a nova em ", "This version of Operator Mod Tool is too old for the current list. Get the new one at ") + Pagina);
            foreach (var p in c.carregador.partes) Confere(p);
            c.mods.RemoveAll(m => m == null);
            foreach (var m in c.mods)
            {
                if (m.partes == null) m.partes = new List<Parte>();
                if (Pt) continue;
                m.nome = m.nomeEn ?? m.nome; m.descricao = m.descricaoEn ?? m.descricao; m.novidades = m.novidadesEn;
            }
            var ids = new HashSet<string>(); var nomes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in c.mods)
            {
                if (!Regex.IsMatch(m.id ?? "", "^[a-z0-9-]{1,40}$") || !ids.Add(m.id)
                    || !Regex.IsMatch(m.versao ?? "", @"^\d+(\.\d+){1,3}$") || string.IsNullOrEmpty(m.nome)) throw new Aviso(T("A lista de mods tem um item inválido.", "The mod list has an invalid item."));
                if (m.tipo == "dll" && (!Regex.IsMatch(m.arquivo ?? "", @"^[A-Za-z0-9][A-Za-z0-9._-]{0,60}\.dll$") || m.partes.Count > 1 || !nomes.Add(m.arquivo))) throw new Aviso(T("A lista de mods tem um item inválido.", "The mod list has an invalid item."));
                foreach (var p in m.partes) Confere(p);
            }
            c.mods.RemoveAll(m => m.tipo != "dll" && m.tipo != "brasileb");       // tipo de uma versao futura
            return c;
        }

        static void Confere(Parte p)
        {
            p.sha256 = (p.sha256 ?? "").ToLowerInvariant();
            if (!Regex.IsMatch(p.sha256, "^[a-f0-9]{64}$") || p.tam <= 0 || (Teste == null && !(p.url ?? "").StartsWith("https://github.com/", StringComparison.Ordinal)))
                throw new Aviso(T("A lista de mods tem um endereço inválido.", "The mod list has an invalid address."));
        }

        public static Catalogo Buscar(out bool guardado)
        {
            guardado = false;
            if (Teste != null) return Juntar(Ler(File.ReadAllText(Teste)), Importados.Lista());
            Catalogo junto = null;
            string perto = Path.Combine(Pastas.Pacotes, "catalogo.json");         // veio no mesmo ZIP do programa
            if (File.Exists(perto)) try { junto = Ler(File.ReadAllText(perto)); } catch (Aviso) { }
            Catalogo rede;
            try { rede = DaRede(out guardado); }
            catch (Aviso) when (junto != null) { rede = null; guardado = false; }
            if (rede == null) return Juntar(junto, Importados.Lista());
            if (junto != null) rede = Juntar(rede, junto.mods, false);
            return Juntar(rede, Importados.Lista());
        }

        /// Fica com a versao mais nova de cada mod. Empate: vale a segunda lista, que ja esta no PC.
        public static Catalogo Juntar(Catalogo c, List<ModInfo> outros, bool importados = true)
        {
            foreach (var m in outros)
            {
                int i = c.mods.FindIndex(x => x.id == m.id);
                if (i < 0) { c.mods.Add(m); continue; }
                var a = c.mods[i];
                if (new Version(m.versao) < new Version(a.versao)) { Lembra(a, m); continue; }
                Lembra(m, a);
                if (importados) { m.nome = a.nome; m.descricao = a.descricao; }        // no idioma de agora
                if (string.IsNullOrEmpty(m.novidades) && m.versao == a.versao) m.novidades = a.novidades;
                c.mods[i] = m;
            }
            return c;
        }

        static void Lembra(ModInfo novo, ModInfo velho)
        {
            if (novo.tipo != "dll" || velho.tipo != "dll") return;
            if (novo.antigas == null) novo.antigas = new Dictionary<string, string>();
            if (!velho.SemArquivo) novo.antigas[velho.partes[0].sha256] = velho.versao;
            if (velho.antigas != null) foreach (var kv in velho.antigas) if (!novo.antigas.ContainsKey(kv.Key)) novo.antigas[kv.Key] = kv.Value;
        }

        static Catalogo DaRede(out bool guardado)
        {
            guardado = false;
            string copia = Path.Combine(Pastas.Dados, "catalogo.json");
            try
            {
                string t = Rede.Texto(Endereco + "?t=" + DateTime.UtcNow.Ticks);
                var c = Ler(t);
                File.WriteAllText(copia, t);
                return c;
            }
            catch (Exception e) when (!(e is Aviso))
            {
                if (!File.Exists(copia)) throw new Aviso(T("Não consegui baixar a lista de mods. Confira a internet e clique em Tentar de novo.\n(", "Could not download the mod list. Check your internet connection and click Try again.\n(") + Rede.Motivo(e) + ")");
                guardado = true;
                return Ler(File.ReadAllText(copia));
            }
        }
    }

    public static class Pastas
    {
        public static string Dados
        {
            get
            {
                string p = Environment.GetEnvironmentVariable("OMT_DADOS")
                    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Operator Mod Tool");
                Directory.CreateDirectory(p);
                return p;
            }
        }
        /// Pasta ao lado do programa, com o MelonLoader que vem no ZIP.
        public static string Pacotes { get { return Environment.GetEnvironmentVariable("OMT_PACOTES") ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "carregador"); } }
        public static string Importados { get { string p = Path.Combine(Dados, "importados"); Directory.CreateDirectory(p); return p; } }
        public static string Baixados { get { string p = Path.Combine(Dados, "baixados"); Directory.CreateDirectory(p); return p; } }
    }

    public static class Rede
    {
        static readonly HttpClient _c = Criar();
        static HttpClient Criar()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var c = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            c.DefaultRequestHeaders.UserAgent.ParseAdd("OperatorModTool");
            return c;
        }

        public static string Motivo(Exception e) { while (e.InnerException != null) e = e.InnerException; return e.Message; }

        public static string Texto(string url)
        {
            using (var t = new CancellationTokenSource(TimeSpan.FromSeconds(20)))
            using (var r = _c.GetAsync(url, t.Token).GetAwaiter().GetResult())
            { r.EnsureSuccessStatusCode(); return r.Content.ReadAsStringAsync().GetAwaiter().GetResult(); }
        }

        /// Baixa e confere pelo SHA-256. O que ja foi baixado e esta certo e reaproveitado.
        public static string Trazer(Parte p, string nome, Andamento diz)
        {
            foreach (var aqui in new[] { Path.Combine(Pastas.Importados, p.sha256.Substring(0, 24) + ".dat"), Path.Combine(Pastas.Pacotes, Path.GetFileName(p.url ?? "x")) })
                if (File.Exists(aqui) && new FileInfo(aqui).Length == p.tam)
                {
                    diz(T("Conferindo ", "Checking ") + nome + "...", -1);
                    if (Motor.Sha(aqui) == p.sha256) return aqui;
                }
            string fim = Path.Combine(Pastas.Baixados, p.sha256.Substring(0, 24) + ".dat");
            if (File.Exists(fim) && new FileInfo(fim).Length == p.tam && Motor.Sha(fim) == p.sha256) return fim;
            string tmp = fim + ".parcial";
            Exception erro = null;
            for (int vez = 0; vez < 3; vez++)
            {
                try
                {
                    if (vez > 0) Thread.Sleep(1500 * vez);
                    if (Catalogo.Teste != null && File.Exists(p.url)) File.Copy(p.url, tmp, true);
                    else Baixar(p, nome, tmp, diz);
                    if (Motor.Sha(tmp) != p.sha256) throw new IOException(T("o arquivo chegou diferente do publicado", "the file does not match the published one"));
                    if (File.Exists(fim)) File.Delete(fim);
                    File.Move(tmp, fim);
                    return fim;
                }
                catch (Exception e) { erro = e; try { File.Delete(tmp); } catch { } }
            }
            throw new Aviso(T("Não consegui baixar ", "Could not download ") + nome + T(". Nada foi alterado no jogo.\n", ". Nothing was changed in the game.\n") + (Directory.Exists(Pastas.Pacotes) ? T("Confira a internet e tente de novo.", "Check your internet connection and try again.") : T("Se você abriu o programa de dentro do ZIP, extraia o ZIP inteiro para uma pasta e abra de lá.", "If you opened the program from inside the ZIP, extract the whole ZIP to a folder and open it from there.")) + "\n(" + Motivo(erro) + ")");
        }

        static void Baixar(Parte p, string nome, string tmp, Andamento diz)
        {
            using (var espera = new CancellationTokenSource(TimeSpan.FromSeconds(40)))
            using (var r = _c.GetAsync(p.url, HttpCompletionOption.ResponseHeadersRead, espera.Token).GetAwaiter().GetResult())
            {
                r.EnsureSuccessStatusCode();
                using (var de = r.Content.ReadAsStreamAsync().GetAwaiter().GetResult())
                using (var para = File.Create(tmp))
                {
                    var b = new byte[128 * 1024]; long feito = 0; var relogio = Stopwatch.StartNew(); long ultimo = -1000;
                    while (true)
                    {
                        espera.CancelAfter(TimeSpan.FromSeconds(40));          // conta de novo a cada pedaco
                        int n = de.ReadAsync(b, 0, b.Length, espera.Token).GetAwaiter().GetResult();
                        if (n <= 0) break;
                        para.Write(b, 0, n); feito += n;
                        if (feito > p.tam) throw new IOException(T("o arquivo e maior que o esperado", "the file is larger than expected"));
                        if (relogio.ElapsedMilliseconds - ultimo > 100)
                        { ultimo = relogio.ElapsedMilliseconds; diz(T("Baixando ", "Downloading ") + nome + ": " + Mb(feito) + T(" de ", " of ") + Mb(p.tam), (double)feito / p.tam); }
                    }
                }
            }
        }

        public static string Mb(long n) { return n < 1 << 20 ? Math.Max(1, n / 1024) + " KB" : (n / 1048576.0).ToString("0.0") + " MB"; }

        /// Apaga downloads que a lista atual nao usa mais.
        public static void Limpar(Catalogo c)
        {
            var usa = new HashSet<string>(c.mods.SelectMany(m => m.partes).Concat(c.carregador.partes).Select(p => p.sha256.Substring(0, 24) + ".dat"));
            foreach (var f in Directory.GetFiles(Pastas.Baixados)) if (!usa.Contains(Path.GetFileName(f))) try { File.Delete(f); } catch { }
        }
    }

    // ---- o jogo ----

    public class Jogo
    {
        public const string Appid = "1913370";
        public readonly string Raiz;
        public Jogo(string raiz) { Raiz = raiz; }
        public string Em(string rel) { return Path.Combine(Raiz, rel); }
        public string Mods { get { return Em("Mods"); } }

        public static bool Serve(string p)
        {
            try { return !string.IsNullOrEmpty(p) && File.Exists(Path.Combine(p, "OPERATOR.exe")) && File.Exists(Path.Combine(p, "GameAssembly.dll")); }
            catch { return false; }
        }

        static string Lembrete { get { return Path.Combine(Pastas.Dados, "pasta-do-jogo.txt"); } }
        public static void Lembrar(string p) { try { File.WriteAllText(Lembrete, p); } catch { } }

        public static string Achar()
        {
            try { if (File.Exists(Lembrete)) { string l = File.ReadAllText(Lembrete).Trim(); if (Serve(l)) return l; } } catch { }
            var steam = new List<string>();
            foreach (var k in new[] { @"HKEY_CURRENT_USER\Software\Valve\Steam|SteamPath", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam|InstallPath", @"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam|InstallPath" })
                try { var a = k.Split('|'); var v = Registry.GetValue(a[0], a[1], null) as string; if (!string.IsNullOrEmpty(v)) steam.Add(v.Replace('/', '\\')); } catch { }
            foreach (var s in steam)
            {
                var libs = new List<string> { s };
                try
                {
                    string v = Path.Combine(s, "steamapps", "libraryfolders.vdf");
                    if (File.Exists(v)) foreach (Match m in Regex.Matches(File.ReadAllText(v), "\"path\"\\s+\"([^\"]+)\"")) libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
                }
                catch { }
                foreach (var l in libs) { string g = Path.Combine(l, "steamapps", "common", "OPERATOR"); if (Serve(g)) return g; }
            }
            return null;
        }

        public bool Aberto
        {
            get
            {
                try { return Process.GetProcessesByName("OPERATOR").Length > 0; } catch { return false; }
            }
        }
        public void ExigirFechado() { if (Aberto) throw new Aviso(T("Feche o OPERATOR e tente de novo.", "Close OPERATOR and try again.")); }

        /// Todo codigo de mod que o jogo compara entre os jogadores da sala.
        public List<string> Codigos()
        {
            var l = new List<string>();
            foreach (var n in new[] { "Mods", "Plugins", "UserLibs" })
                if (Directory.Exists(Em(n))) l.AddRange(Directory.GetFiles(Em(n), "*.dll", SearchOption.AllDirectories));
            return l;
        }

        /// Codigo curto para comparar com os colegas: igual quando os mods sao os mesmos, nas mesmas versoes.
        public string Conjunto()
        {
            var linhas = Codigos().Select(f => f.Substring(Raiz.Length).TrimStart('\\', '/').Replace('\\', '/').ToLowerInvariant() + "|" + Motor.Sha(f)).ToList();
            string eb = BrasilEB.Instalada(this);
            if (eb != null) linhas.Add("brasileb|" + eb);
            if (linhas.Count == 0) return null;
            linhas.Sort(StringComparer.Ordinal);
            using (var s = SHA256.Create())
            {
                var h = s.ComputeHash(Encoding.UTF8.GetBytes(string.Join("\n", linhas)));
                const string abc = "23456789ABCDEFGHJKMNPQRSTUVWXYZ"; string r = "";
                for (int i = 0; i < 6; i++) r += (i == 3 ? "-" : "") + abc[h[i] % abc.Length];
                return r;
            }
        }
    }

    public enum Situacao { Fora, Antigo, EmDia }

    public static class Mods
    {
        public static Situacao Ver(Jogo j, ModInfo m, out string versao)
        {
            versao = null;
            if (m.tipo == "brasileb")
            {
                versao = BrasilEB.Instalada(j);
                return versao == null ? Situacao.Fora : versao == m.versao ? Situacao.EmDia : Situacao.Antigo;
            }
            string f = Path.Combine(j.Mods, m.arquivo);
            if (!File.Exists(f)) return Situacao.Fora;
            string sha = Motor.Sha(f);
            if (!m.SemArquivo && sha == m.partes[0].sha256) { versao = m.versao; return Situacao.EmDia; }
            if (m.antigas == null || !m.antigas.TryGetValue(sha, out versao)) versao = "?";
            return versao == m.versao ? Situacao.EmDia : Situacao.Antigo;
        }

        public static void Instalar(Jogo j, Catalogo c, ModInfo m, Andamento diz)
        {
            j.ExigirFechado();
            if (m.SemArquivo) throw new Aviso(T("Arraste o ZIP do ", "Drag the ZIP for ") + m.nome + T(" para a janela do programa.", " into this program's window."));
            if (m.tipo == "brasileb") { BrasilEB.Instalar(j, m, diz); return; }
            string de = Rede.Trazer(m.partes[0], m.nome, diz);       // baixa tudo antes de mexer no jogo
            Carregador.Garantir(j, c.carregador, diz);
            diz(T("Instalando ", "Installing ") + m.nome + "...", -1);
            Directory.CreateDirectory(j.Mods);
            string alvo = Path.Combine(j.Mods, m.arquivo), novo = alvo + ".novo";
            j.ExigirFechado();
            File.WriteAllBytes(novo, File.ReadAllBytes(de));
            if (File.Exists(alvo)) File.Delete(alvo);
            File.Move(novo, alvo);
            Thread.Sleep(300);
            if (!File.Exists(alvo) || Motor.Sha(alvo) != m.partes[0].sha256)
                throw new Aviso(T("O arquivo ", "The file ") + m.arquivo + T(" sumiu ou mudou logo depois de copiado. Quase sempre é o antivírus.\nAbra o histórico de proteção dele, veja o nome da ameaça e avise a equipe para reportarmos o engano.", " disappeared or changed right after it was copied. It is almost always the antivirus.\nOpen its protection history, note the threat name and tell the team so we can report the false alarm."));
        }

        public static void Remover(Jogo j, ModInfo m, Andamento diz)
        {
            j.ExigirFechado();
            diz(T("Removendo ", "Removing ") + m.nome + "...", -1);
            if (m.tipo == "brasileb") { BrasilEB.Remover(j, diz); return; }
            string f = Path.Combine(j.Mods, m.arquivo);
            if (File.Exists(f)) File.Delete(f);
            Carregador.TirarSeSobrou(j);
        }

        /// Arquivos em Mods que nao sao desta lista: quem nao os tiver nao entra na mesma sala.
        public static List<string> Estranhos(Jogo j, Catalogo c)
        {
            var nossos = new HashSet<string>(c.mods.Where(m => m.arquivo != null).Select(m => m.arquivo), StringComparer.OrdinalIgnoreCase);
            return j.Codigos().Select(Path.GetFileName).Where(n => !nossos.Contains(n)).ToList();
        }
    }
}
