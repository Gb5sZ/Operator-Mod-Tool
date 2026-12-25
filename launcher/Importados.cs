// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

using static OperatorModTool.Lingua;

namespace OperatorModTool
{
    /// Mods trazidos de um ZIP da equipe (o mesmo que antes vinha com .bat).
    public static class Importados
    {
        class Ficha { public string nome { get; set; } public string versao { get; set; } public string dll { get; set; } public string sha { get; set; } }

        static string Arquivo { get { return Path.Combine(Pastas.Importados, "lista.json"); } }

        public static List<ModInfo> Lista()
        {
            try
            {
                if (!File.Exists(Arquivo)) return new List<ModInfo>();
                var l = new JavaScriptSerializer().Deserialize<List<ModInfo>>(File.ReadAllText(Arquivo));
                return l.Where(m => m.partes != null && m.partes.Count == 1 && File.Exists(Guardado(m.partes[0].sha256))).ToList();
            }
            catch { return new List<ModInfo>(); }
        }

        static string Guardado(string sha) { return Path.Combine(Pastas.Importados, sha.Substring(0, 24) + ".dat"); }

        static string Texto(ZipArchiveEntry e) { using (var r = new StreamReader(e.Open())) return r.ReadToEnd(); }

        static string Versao(string v)
        {
            v = (v ?? "").Trim();
            if (!Regex.IsMatch(v, @"^\d{1,5}(\.\d{1,5}){1,3}$")) throw new Aviso(T("Não consegui descobrir a versão do mod dentro do ZIP.", "Could not find the mod's version inside the ZIP."));
            return v;
        }

        public static ModInfo Trazer(string zip, Catalogo c, Andamento diz)
        {
            string nomeZip = Path.GetFileName(zip);
            diz(T("Lendo ", "Reading ") + nomeZip + "...", -1);
            ModInfo m;
            string tmp = Path.Combine(Pastas.Importados, "entrada.tmp");
            try
            {
                using (var z = ZipFile.OpenRead(zip))
                {
                    var tudo = z.Entries.Where(e => e.Name.Length > 0).ToList();
                    var eb = tudo.FirstOrDefault(e => e.FullName.Replace('\\', '/').EndsWith("dados/lista.tsv"));
                    if (eb != null)
                    {
                        var ficha = tudo.FirstOrDefault(e => e.FullName == eb.FullName.Replace("lista.tsv", "versao.json"));
                        if (ficha == null) throw new Aviso(T("Falta o versao.json no ZIP do Brasil EB.", "versao.json is missing from the Brasil EB ZIP."));
                        var v = new JavaScriptSerializer { MaxJsonLength = 8 << 20 }.Deserialize<Dictionary<string, object>>(Texto(ficha));
                        m = Novo(c, "brasileb", "Brasil EB", "brasileb", null, Versao(v["versao"] as string));
                    }
                    else
                    {
                        var ficha = tudo.FirstOrDefault(e => e.Name == "mod.json");
                        var info = ficha != null ? new JavaScriptSerializer().Deserialize<Ficha>(Texto(ficha)) : null;
                        var dlls = tudo.Where(e => info != null ? e.Name.Equals(info.dll, StringComparison.OrdinalIgnoreCase)
                            : c.mods.Any(x => e.Name.Equals(x.arquivo, StringComparison.OrdinalIgnoreCase))).ToList();
                        if (dlls.Count != 1 || !Regex.IsMatch(dlls[0].Name, @"^[A-Za-z0-9][A-Za-z0-9._-]{0,60}\.dll$"))
                            throw new Aviso(nomeZip + T(" não parece um ZIP de mod da equipe: não achei a DLL do mod dentro dele.", " does not look like one of the team's mod ZIPs: the mod's DLL is not inside it."));
                        string dll = dlls[0].Name, ver = info != null ? info.versao : null;
                        if (ver == null)
                        {   // pacotes sem mod.json trazem a versao no LEIA-ME
                            var leia = tudo.FirstOrDefault(e => e.Name.StartsWith("LEIA-ME", StringComparison.OrdinalIgnoreCase));
                            var a = leia != null ? Regex.Match(Texto(leia), @"\b\d+\.\d+\.\d+\b") : Match.Empty;
                            ver = a.Success ? a.Value : null;
                        }
                        var ja = c.mods.FirstOrDefault(x => dll.Equals(x.arquivo, StringComparison.OrdinalIgnoreCase));
                        string id = ja != null ? ja.id : Regex.Replace(Path.GetFileNameWithoutExtension(dll).ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
                        string nome = ja != null ? ja.nome : Regex.Replace(info != null ? info.nome ?? id : id, @"^OPERATOR\s*-\s*", "");
                        m = Novo(c, id, nome, "dll", ja != null ? ja.arquivo : dll, Versao(ver));
                        dlls[0].ExtractToFile(tmp, true);
                        if (info != null && !string.IsNullOrEmpty(info.sha) && !Motor.Sha(tmp).Equals(info.sha, StringComparison.OrdinalIgnoreCase))
                            throw new Aviso(nomeZip + T(" veio com defeito. Baixe o ZIP de novo.", " is damaged. Download the ZIP again."));
                    }
                }
                if (m.tipo == "brasileb") { diz(T("Copiando ", "Copying ") + nomeZip + "...", -1); File.Copy(zip, tmp, true); }
                var p = new Parte { sha256 = Motor.Sha(tmp), tam = new FileInfo(tmp).Length, url = "" };
                m.partes = new List<Parte> { p };
                string fim = Guardado(p.sha256);
                if (File.Exists(fim)) File.Delete(fim);
                File.Move(tmp, fim);
            }
            catch (InvalidDataException) { throw new Aviso(nomeZip + T(" está incompleto ou não é um ZIP. Baixe de novo.", " is incomplete or not a ZIP. Download it again.")); }
            finally { try { File.Delete(tmp); } catch { } }

            var l = Lista(); l.RemoveAll(x => x.id == m.id); l.Add(m);
            File.WriteAllText(Arquivo, new JavaScriptSerializer().Serialize(l));
            var usa = new HashSet<string>(l.Select(x => Path.GetFileName(Guardado(x.partes[0].sha256))));
            foreach (var f in Directory.GetFiles(Pastas.Importados, "*.dat")) if (!usa.Contains(Path.GetFileName(f))) try { File.Delete(f); } catch { }
            return m;
        }

        static ModInfo Novo(Catalogo c, string id, string nome, string tipo, string arquivo, string versao)
        {
            var ja = c.mods.FirstOrDefault(x => x.id == id);
            if (ja != null && new Version(versao) < new Version(ja.versao)) throw new Aviso(T("Esse ZIP é do ", "This ZIP is ") + ja.nome + " " + versao + T(", mas já existe a versão ", ", but version ") + ja.versao + T(". Peça o ZIP novo no grupo.", " is already out. Ask the team for the new ZIP."));
            return new ModInfo { id = id, nome = ja != null ? ja.nome : nome, tipo = tipo, arquivo = arquivo, versao = versao, autor = ja != null ? ja.autor : "", descricao = ja != null ? ja.descricao : T("Mod trazido de um ZIP.", "Mod added from a ZIP.") };
        }
    }
}
