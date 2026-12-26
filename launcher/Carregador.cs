// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;

using static OperatorModTool.Lingua;

namespace OperatorModTool
{
    /// MelonLoader oficial, sem mudanca, mais o gerador (Cpp2IL). Os dois vem no ZIP do programa.
    public static class Carregador
    {
        const string Versao075 = "0.7.5";
        static readonly string[,] Zips =
        {
            { "MelonLoader.x64.zip", "d9907a43f57b8301e5564273e06c143b2acff10df1dfa3722f07ef7ad628e9fc" },
            { "gerador-cpp2il.zip", "e5ea936e42e35b8bd74cdb0a3a7c138f37232e37c1374bf3781a7173a108baa1" }
        };
        // marcas deixadas por este programa e pelos instaladores .bat antigos
        const string Marca = "instalado-pelo-pacote.txt", MarcaAliados = "instalado_pelo_aliados.txt";

        static string Pasta(Jogo j) { return j.Em("MelonLoader"); }
        static string Ligador(Jogo j) { return j.Em("winhttp.dll"); }
        static bool Nosso(Jogo j) { return File.Exists(Path.Combine(Pasta(j), Marca)) || File.Exists(Path.Combine(Pasta(j), MarcaAliados)); }
        public static bool Gerado(Jogo j) { return File.Exists(Path.Combine(Pasta(j), "Il2CppAssemblies", "Assembly-CSharp.dll")); }

        public static string Versao(Jogo j)
        {
            string m = Path.Combine(Pasta(j), "net6", "MelonLoader.dll");
            try { return File.Exists(m) ? FileVersionInfo.GetVersionInfo(m).FileVersion : null; } catch { return null; }
        }

        /// Verdadeiro se o que esta na pasta do jogo serve para rodar os mods.
        public static bool Pronto(Jogo j)
        {
            Version v;
            return File.Exists(Ligador(j)) && Version.TryParse(Versao(j) ?? "", out v) && v >= new Version(0, 7, 5) && (Nosso(j) || Gerado(j));
        }

        public static bool TemDotNet(int qual)
        {
            string pf = Environment.GetEnvironmentVariable("OMT_DOTNET") ?? Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet");
            string p = Path.Combine(pf, "shared", "Microsoft.NETCore.App");
            return Directory.Exists(p) && Directory.GetDirectories(p, qual + ".*").Length > 0;
        }

        /// O MelonLoader roda no .NET 6; o gerador dele, usado na primeira abertura, roda no 8.
        public static List<int> FaltaDotNet(Jogo j)
        {
            var l = new List<int>();
            if (!TemDotNet(6)) l.Add(6);
            if (!TemDotNet(8) && !(j != null && Gerado(j))) l.Add(8);
            return l;
        }

        public static void Garantir(Jogo j, Andamento diz)
        {
            if (Pronto(j)) return;
            if (Directory.Exists(j.Em("BepInEx"))) throw new Aviso(T("Já existe outro carregador de mods (BepInEx) na pasta do jogo. Dois juntos travam o jogo, então nada foi alterado.", "There is already another mod loader (BepInEx) in the game folder. Two at once crash the game, so nothing was changed."));
            if (Directory.Exists(Pasta(j)) && !Nosso(j))
                throw new Aviso(T("Já existe um MelonLoader neste jogo, mas ele está incompleto, antigo ou nunca abriu com o OPERATOR. Nada foi alterado.\nPara trocar, use Mais > Reinstalar o MelonLoader.", "This game already has a MelonLoader, but it is incomplete, outdated or never ran with OPERATOR. Nothing was changed.\nTo replace it, use More > Reinstall MelonLoader."));
            if (!Directory.Exists(Pasta(j)) && File.Exists(Ligador(j)))
                throw new Aviso(T("Já existe um winhttp.dll de outro programa na pasta do jogo. Nada foi alterado.", "There is already a winhttp.dll from another program in the game folder. Nothing was changed."));
            Instalar(j, diz);
        }

        /// Troca a pasta inteira. Mods e configuracoes ficam em outras pastas e nao sao tocados.
        public static void Instalar(Jogo j, Andamento diz)
        {
            j.ExigirFechado();
            var zips = new List<string>();
            diz(T("Conferindo ", "Checking ") + "MelonLoader...", -1);
            for (int i = 0; i < Zips.GetLength(0); i++)
            {
                string z = Path.Combine(Pastas.Carregador, Zips[i, 0]);
                if (!File.Exists(z)) throw new Aviso(T("Falta a pasta \"carregador\" ao lado do programa. Extraia o ZIP inteiro do Operator Mod Tool para uma pasta e abra de lá.", "The \"carregador\" folder is missing next to the program. Extract the whole Operator Mod Tool ZIP to a folder and open it from there."));
                if (Motor.Sha(z) != Zips[i, 1]) throw new Aviso(Zips[i, 0] + T(" está com defeito. Baixe o Operator Mod Tool de novo.", " is damaged. Download Operator Mod Tool again."));
                zips.Add(z);
            }
            diz(T("Instalando o MelonLoader ", "Installing MelonLoader ") + Versao075 + "...", -1);
            string t = j.Em("_carregador_temp"), velho = j.Em("_carregador_antigo");
            Apagar(t); Apagar(velho);
            try
            {
                foreach (var z in zips) Extrair(z, t);
                string w = Path.Combine(t, "winhttp.dll"), ml = Path.Combine(t, "MelonLoader");
                if (!File.Exists(w) || !File.Exists(Path.Combine(ml, "net6", "MelonLoader.dll")))
                    throw new Aviso(T("Faltou arquivo do MelonLoader depois de extrair. Quase sempre é o antivírus.\nAbra o histórico de proteção dele, veja o nome da ameaça e avise quem fez este programa.", "A MelonLoader file is missing after extraction. It is almost always the antivirus.\nOpen its protection history, note the threat name and tell the author of this program."));
                File.WriteAllText(Path.Combine(ml, Marca), Motor.Sha(w).ToUpperInvariant());
                j.ExigirFechado();
                if (File.Exists(Ligador(j))) File.Delete(Ligador(j));
                if (Directory.Exists(Pasta(j))) Directory.Move(Pasta(j), velho);
                try { Directory.Move(ml, Pasta(j)); }
                catch { if (Directory.Exists(velho) && !Directory.Exists(Pasta(j))) Directory.Move(velho, Pasta(j)); throw; }
                File.Move(w, Ligador(j));                            // por ultimo: e ele que liga o carregador
            }
            finally { Apagar(t); Apagar(velho); }
        }

        static void Extrair(string zip, string para)
        {
            string raiz = Path.GetFullPath(para) + Path.DirectorySeparatorChar;
            using (var z = ZipFile.OpenRead(zip))
                foreach (var e in z.Entries)
                {
                    string f = Path.GetFullPath(Path.Combine(para, e.FullName.Replace('\\', '/')));
                    if (!f.StartsWith(raiz, StringComparison.OrdinalIgnoreCase)) throw new Aviso(T("O pacote do carregador é inválido.", "The loader package is invalid."));
                    if (e.FullName.EndsWith("/") || e.FullName.EndsWith("\\")) { Directory.CreateDirectory(f); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(f));
                    e.ExtractToFile(f, true);
                }
        }

        /// Sem nenhum mod, tira o carregador que nos mesmos colocamos.
        public static void TirarSeSobrou(Jogo j)
        {
            if (!Nosso(j) || j.Codigos().Count > 0) return;
            if (File.Exists(Ligador(j))) File.Delete(Ligador(j));
            Apagar(Pasta(j));
            foreach (var n in new[] { "Mods", "Plugins", "UserLibs" })
                if (Directory.Exists(j.Em(n)) && !Directory.EnumerateFileSystemEntries(j.Em(n)).Any()) Directory.Delete(j.Em(n));
        }

        /// Tira o carregador mesmo que nao tenha sido posto por este programa.
        public static void Tirar(Jogo j)
        {
            if (!Directory.Exists(Pasta(j))) return;             // sem ele, um winhttp.dll e de outro programa
            if (File.Exists(Ligador(j))) File.Delete(Ligador(j));
            Apagar(Pasta(j));
        }

        static void Apagar(string p) { if (Directory.Exists(p)) Directory.Delete(p, true); }
    }
}
