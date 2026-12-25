// Operator Mod Tool - instala mods do OPERATOR a partir do ZIP
// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

using static OperatorModTool.Lingua;

namespace OperatorModTool
{
    /// Problema esperado, com texto pronto para a pessoa ler.
    public class Aviso : Exception { public Aviso(string t) : base(t) { } }

    public delegate void Andamento(string texto, double fracao);     // fracao < 0: sem medida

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
        public static string Carregador { get { return Environment.GetEnvironmentVariable("OMT_CARREGADOR") ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "carregador"); } }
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
}
