// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OperatorModTool
{
    static class Programa
    {
        [STAThread]
        static void Main()
        {
            bool primeiro;
            using (new System.Threading.Mutex(true, "OperatorModTool", out primeiro))
            {
                if (!primeiro) { MessageBox.Show("O Operator Mod Tool já está aberto.", "Operator Mod Tool"); return; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new Janela());
            }
        }
    }

    static class Cor
    {
        public static readonly Color Fundo = Color.FromArgb(24, 27, 26), Cartao = Color.FromArgb(35, 39, 37), Borda = Color.FromArgb(54, 60, 57),
            Texto = Color.FromArgb(236, 238, 233), Fraco = Color.FromArgb(158, 166, 160), Acento = Color.FromArgb(232, 163, 61), Escuro = Color.FromArgb(28, 22, 10),
            Certo = Color.FromArgb(126, 190, 138), Ruim = Color.FromArgb(232, 122, 98), Botao = Color.FromArgb(52, 58, 55);
    }

    class Botao : Button
    {
        public bool Forte;
        bool _em;
        public Botao(string t, bool forte = false)
        {
            Text = t; Forte = forte; FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Cursor = Cursors.Hand; AccessibleName = t;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }
        protected override void OnMouseEnter(EventArgs e) { _em = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _em = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Cor.Fundo);
            Color f = Forte && Enabled ? Cor.Acento : Cor.Botao;
            if (_em && Enabled) f = ControlPaint.Light(f, 0.25f);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var p = Desenho.Redondo(r, Height / 7)) using (var b = new SolidBrush(f)) g.FillPath(b, p);
            if (Focused && ShowFocusCues) using (var p = Desenho.Redondo(Rectangle.Inflate(r, -2, -2), Height / 8)) using (var c = new Pen(Forte ? Cor.Escuro : Cor.Texto)) g.DrawPath(c, p);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, !Enabled ? Cor.Fraco : Forte ? Cor.Escuro : Cor.Texto,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    static class Desenho
    {
        public static GraphicsPath Redondo(Rectangle r, int raio)
        {
            var p = new GraphicsPath(); int d = Math.Max(2, raio * 2);
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }
    }

    class Barra : Control
    {
        double _v; public double Valor { get { return _v; } set { _v = value; Invalidate(); } }
        public Barra() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Cor.Borda);
            int w = _v < 0 ? Width : (int)(Width * Math.Min(1, _v));
            using (var b = new SolidBrush(_v < 0 ? Color.FromArgb(140, 104, 50) : Cor.Acento)) e.Graphics.FillRectangle(b, 0, 0, w, Height);
        }
    }

    /// Um mod da lista.
    class Cartao : Panel
    {
        public readonly ModInfo Mod;
        public readonly Botao Fazer = new Botao("", true), Tirar = new Botao("Remover"), Extra;
        readonly Label _nome = new Label(), _estado = new Label(), _desc = new Label();
        readonly Func<int, int> S;
        public Situacao Estado;

        public Cartao(ModInfo m, Func<int, int> s, Font forte)
        {
            Mod = m; S = s; BackColor = Cor.Cartao; DoubleBuffered = true;
            foreach (var l in new[] { _nome, _estado, _desc }) { l.AutoSize = false; l.UseMnemonic = false; l.BackColor = Cor.Cartao; Controls.Add(l); }
            _nome.Font = forte; _nome.ForeColor = Cor.Texto; _nome.Text = m.nome; _nome.AutoSize = true;
            _desc.ForeColor = Cor.Fraco;
            _desc.Text = m.descricao + (string.IsNullOrEmpty(m.novidades) ? "" : "\nNovo na " + m.versao + ": " + m.novidades);
            Controls.Add(Fazer); Controls.Add(Tirar);
            if (m.tipo == "brasileb") { Extra = new Botao("Desbloquear tudo"); Controls.Add(Extra); }
        }

        public void Mostrar(Situacao e, string versao, bool livre)
        {
            Estado = e;
            string v = versao == "?" ? "versão antiga" : versao;
            _estado.Text = e == Situacao.Fora ? "Não instalado  ·  versão " + Mod.versao + "  ·  " + Rede.Mb(Mod.Tamanho)
                : e == Situacao.EmDia ? "Instalado, versão " + versao : "Instalado: " + v + "  ·  nova: " + Mod.versao;
            _estado.ForeColor = e == Situacao.Fora ? Cor.Fraco : e == Situacao.EmDia ? Cor.Certo : Cor.Acento;
            Fazer.Text = e == Situacao.Fora ? "Instalar" : e == Situacao.EmDia ? "Em dia" : "Atualizar";
            Fazer.AccessibleName = Fazer.Text + " " + Mod.nome; Tirar.AccessibleName = "Remover " + Mod.nome;
            Fazer.Enabled = livre && e != Situacao.EmDia;
            Tirar.Visible = e != Situacao.Fora; Tirar.Enabled = livre;
            if (Extra != null) { Extra.Visible = e != Situacao.Fora; Extra.Enabled = livre; }
        }

        public int Arrumar(int largura)
        {
            int bw = S(118), bh = S(32), m = S(16), tw = largura - bw - m * 3;
            _nome.Location = new Point(m, S(12));
            _estado.SetBounds(m, S(38), tw, S(20));
            int h = TextRenderer.MeasureText(_desc.Text, _desc.Font, new Size(tw, 9999), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + S(4);
            _desc.SetBounds(m, S(62), tw, h);
            int x = largura - bw - m;
            Fazer.SetBounds(x, S(14), bw, bh); Tirar.SetBounds(x, S(14) + bh + S(8), bw, bh);
            int alto = Math.Max(S(62) + h + S(12), S(14) + bh * 2 + S(8) + S(14));
            if (Extra != null) { Extra.SetBounds(x, S(14) + (bh + S(8)) * 2, bw, bh); alto = Math.Max(alto, S(14) + (bh + S(8)) * 3 + S(6)); }
            Size = new Size(largura, alto);
            return alto;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var p = new Pen(Cor.Borda)) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }
    }

    class Rolagem : Panel
    {
        public Rolagem() { DoubleBuffered = true; AutoScroll = true; }
        // sem isto a lista pula quando um botao e desligado e o foco muda de lugar
        protected override Point ScrollToControl(Control c)
        {
            var r = RectangleToClient(c.RectangleToScreen(c.ClientRectangle));
            return r.Top >= 0 && r.Bottom <= ClientSize.Height || !_tecla ? AutoScrollPosition : base.ScrollToControl(c);
        }
        bool _tecla;
        public void PorTecla(bool sim) { _tecla = sim; }
    }

    public class Janela : Form
    {
        readonly float _f; int S(int n) { return (int)Math.Round(n * _f); }
        readonly Label _titulo = new Label(), _pasta = new Label(), _aviso = new Label(), _codigo = new Label(), _fala = new Label();
        readonly Botao _tudo = new Botao("Instalar tudo", true), _jogar = new Botao("Abrir o jogo"), _mais = new Botao("Mais"), _acao = new Botao("", true), _copiar = new Botao("Copiar");
        readonly Panel _faixa = new Panel(); readonly Rolagem _lista = new Rolagem(); readonly Barra _barra = new Barra();
        readonly ContextMenuStrip _menu = new ContextMenuStrip();
        readonly List<Cartao> _cartoes = new List<Cartao>();
        readonly Font _forte;
        Catalogo _cat; Jogo _jogo; bool _ocupado, _guardado; string _conjunto; Action _aoClicar;

        public Janela()
        {
            using (var g = CreateGraphics()) _f = g.DpiX / 96f;
            Text = "Operator Mod Tool"; BackColor = Cor.Fundo; ForeColor = Cor.Texto; AutoScaleMode = AutoScaleMode.None;
            Font = new Font("Segoe UI", 9.75f); _forte = new Font("Segoe UI Semibold", 12f);
            StartPosition = FormStartPosition.CenterScreen; DoubleBuffered = true;
            var tela = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(S(880), tela.Width - S(40)), Math.Min(S(760), tela.Height - S(60)));
            MinimumSize = new Size(S(680), S(480));
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            _titulo.Text = "Operator Mod Tool"; _titulo.Font = new Font("Segoe UI Semibold", 17f); _titulo.AutoSize = true;
            _pasta.ForeColor = Cor.Fraco; _pasta.AutoEllipsis = true; _pasta.UseMnemonic = false;
            _faixa.BackColor = Color.FromArgb(62, 48, 24); _aviso.ForeColor = Cor.Texto; _aviso.UseMnemonic = false; _aviso.BackColor = _faixa.BackColor;
            _faixa.Controls.Add(_aviso); _faixa.Controls.Add(_acao); _faixa.Visible = false;
            _codigo.ForeColor = Cor.Fraco; _codigo.UseMnemonic = false; _fala.ForeColor = Cor.Texto; _fala.UseMnemonic = false; _fala.AutoEllipsis = true;
            _barra.Visible = false;
            Controls.AddRange(new Control[] { _titulo, _pasta, _tudo, _jogar, _mais, _faixa, _lista, _barra, _fala, _codigo, _copiar });

            _tudo.Click += (s, e) => InstalarTudo();
            _jogar.Click += (s, e) => Abrir("steam://rungameid/" + Jogo.Appid);
            _mais.Click += (s, e) => { MontarMenu(); _menu.Show(_mais, new Point(0, _mais.Height)); };
            _acao.Click += (s, e) => { if (_aoClicar != null) _aoClicar(); };
            _copiar.Click += (s, e) => { try { Clipboard.SetText(_conjunto); Falar("Código copiado. Quem tem o mesmo código está com os mesmos mods."); } catch { } };
            Resize += (s, e) => Arrumar();
            Activated += (s, e) => { if (!_ocupado && _cat != null) Atualizar(); };
            FormClosing += (s, e) =>
            {
                if (_ocupado && MessageBox.Show(this, "Uma instalação está em andamento. Fechar agora pode deixá-la pela metade. Fechar mesmo assim?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) e.Cancel = true;
            };
            AllowDrop = true;
            DragEnter += (s, e) => e.Effect = !_ocupado && _cat != null && _jogo != null && Zips(e.Data).Length > 0 ? DragDropEffects.Copy : DragDropEffects.None;
            DragDrop += (s, e) => { var z = Zips(e.Data); BeginInvoke((Action)(() => Importar(z))); };
            Shown += (s, e) => { string p = Jogo.Achar(); if (p != null) _jogo = new Jogo(p); Carregar(); };
            Atualizar();
        }

        protected override bool ProcessDialogKey(Keys k)
        {
            _lista.PorTecla(true);
            try { return base.ProcessDialogKey(k); } finally { _lista.PorTecla(false); }
        }

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string a, string b);

        /// Barra de titulo e rolagem escuras, onde o Windows souber fazer.
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int sim = 1; DwmSetWindowAttribute(Handle, 20, ref sim, 4); SetWindowTheme(_lista.Handle, "DarkMode_Explorer", null); } catch { }
        }

        void Falar(string t) { _fala.Text = t; }
        static void Abrir(string alvo) { try { Process.Start(new ProcessStartInfo(alvo) { UseShellExecute = true }); } catch (Exception e) { MessageBox.Show(e.Message, "Operator Mod Tool"); } }

        // ---- lista ----

        void Carregar()
        {
            bool guardado = false; Catalogo novo = null;
            Rodar("Buscando a lista de mods...", d => novo = Catalogo.Buscar(out guardado), () =>
            {
                _cat = novo; _guardado = guardado;
                Montar();
                try { Rede.Limpar(_cat); } catch { }
                Falar(_guardado ? "Sem internet: usando a última lista baixada." : "Mod novo? Arraste o ZIP dele para esta janela.");
            });
        }

        void Montar()
        {
            _lista.Controls.Clear();
            foreach (var c in _cartoes) c.Dispose();
            _cartoes.Clear();
            foreach (var m in _cat.mods)
            {
                var c = new Cartao(m, S, _forte); var mm = m;
                c.Fazer.Click += (s, e) => Instalar(new[] { mm });
                c.Tirar.Click += (s, e) => Remover(mm);
                if (c.Extra != null) c.Extra.Click += (s, e) => Desbloquear(mm);
                _cartoes.Add(c); _lista.Controls.Add(c);
            }
        }

        /// Tarefa fora da janela, uma por vez.
        async void Rodar(string texto, Action<Andamento> faz, Action depois = null)
        {
            if (_ocupado) return;
            _ocupado = true; _barra.Visible = true; _barra.Valor = -1; Falar(texto); Atualizar();
            Andamento diz = (t, v) => { try { BeginInvoke((Action)(() => { if (_ocupado) { Falar(t); _barra.Valor = v; } })); } catch (InvalidOperationException) { } };
            Exception erro = null;
            try { await Task.Run(() => faz(diz)); } catch (Exception e) { erro = e; }
            if (IsDisposed) return;
            _ocupado = false; _barra.Visible = false; Falar("");
            if (erro == null && depois != null) depois();
            Atualizar();
            if (erro != null)
            {
                Falar("Não terminou.");
                Registrar(erro);
                MessageBox.Show(this, Explicar(erro), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        static string Explicar(Exception e)
        {
            if (e is Aviso) return e.Message;
            if (e is UnauthorizedAccessException) return "O Windows não deixou escrever na pasta do jogo.\nFeche o jogo. Se continuar, clique com o botão direito no Operator Mod Tool e escolha Executar como administrador.\n(" + e.Message + ")";
            // 0x800700E1 / E2: o Windows Defender barrou o arquivo
            if (e.HResult == unchecked((int)0x800700E1) || e.HResult == unchecked((int)0x800700E2)) return "O antivírus barrou um dos arquivos, e a instalação parou.\nAbra Segurança do Windows > Histórico de proteção, veja o nome da ameaça e avise a equipe para reportarmos o engano à Microsoft.\n(" + e.Message + ")";
            return "Deu erro: " + e.Message;
        }

        static void Registrar(Exception e) { try { File.AppendAllText(Path.Combine(Pastas.Dados, "erros.txt"), DateTime.Now + "\r\n" + e + "\r\n\r\n"); } catch { } }

        void Atualizar()
        {
            bool livre = !_ocupado && _jogo != null && _cat != null;
            _pasta.Text = _jogo != null ? _jogo.Raiz : "Pasta do OPERATOR não encontrada";
            int falta = 0;
            foreach (var c in _cartoes)
            {
                var e = Situacao.Fora; string v = null;
                if (!_ocupado && _jogo != null) try { e = Mods.Ver(_jogo, c.Mod, out v); } catch { } else { c.Fazer.Enabled = false; c.Tirar.Enabled = false; if (c.Extra != null) c.Extra.Enabled = false; if (_jogo != null && c.Fazer.Text != "") { if (c.Estado != Situacao.EmDia) falta++; continue; } }
                c.Mostrar(e, v, livre);
                if (e != Situacao.EmDia) falta++;
            }
            _tudo.Enabled = livre && falta > 0; _tudo.Text = _cartoes.Count > 0 && falta == 0 ? "Tudo em dia" : _cartoes.Any(c => c.Estado == Situacao.Antigo) ? "Atualizar tudo" : "Instalar tudo";
            _jogar.Enabled = !_ocupado; _mais.Enabled = !_ocupado;
            if (!_ocupado) { Faixa(); Codigo(); }
            Arrumar();
        }

        void Faixa()
        {
            string t = null, b = null; _aoClicar = null;
            Version nova;
            if (_jogo == null) { t = "Não achei o OPERATOR neste PC. Na Steam: botão direito no jogo > Gerenciar > Explorar arquivos locais mostra a pasta."; b = "Escolher pasta"; _aoClicar = EscolherPasta; }
            else if (_cat == null) { t = "Não consegui baixar a lista de mods. Confira a internet."; b = "Tentar de novo"; _aoClicar = Carregar; }
            else if (Carregador.FaltaDotNet(_jogo).Count > 0)
            {
                var f = Carregador.FaltaDotNet(_jogo);
                t = "Falta o .NET " + string.Join(" e o .NET ", f) + ", programa gratuito da Microsoft que os mods precisam para rodar."; b = "Instalar .NET"; _aoClicar = () => DotNet(f);
            }
            else if (_cat.launcher != null && Version.TryParse(_cat.launcher.versao, out nova) && nova > new Version(typeof(Janela).Assembly.GetName().Version.ToString(3)))
            { t = "Saiu o Operator Mod Tool " + nova + "."; b = "Ver a página"; _aoClicar = () => Abrir(Catalogo.Pagina + "/releases/latest"); }
            else
            {
                var x = Mods.Estranhos(_jogo, _cat);
                if (x.Count > 0) { t = "Há mods fora desta lista: " + string.Join(", ", x.Take(3)) + (x.Count > 3 ? " e mais " + (x.Count - 3) : "") + ". Só entra na mesma sala quem tiver os mesmos arquivos."; b = "Abrir a pasta"; _aoClicar = () => Abrir(_jogo.Mods); }
            }
            _faixa.Visible = t != null; if (t != null) { _aviso.Text = t; _acao.Text = b; }
        }

        void Codigo()
        {
            try { _conjunto = _jogo != null ? _jogo.Conjunto() : null; } catch { _conjunto = null; }
            _codigo.Text = _conjunto != null ? "Código dos seus mods: " + _conjunto + "   (igual ao dos colegas = mesmos mods)" : "";
            _copiar.Visible = _conjunto != null;
        }

        void Arrumar()
        {
            if (_lista == null) return;
            int m = S(20), w = ClientSize.Width, h = ClientSize.Height, bh = S(36);
            SuspendLayout();
            _titulo.Location = new Point(m - S(2), S(14));
            int bx = w - m - S(130);
            _tudo.SetBounds(bx, S(20), S(130), bh); _jogar.SetBounds(bx - S(10) - S(116), S(20), S(116), bh); _mais.SetBounds(bx - S(20) - S(116) - S(64), S(20), S(64), bh);
            _pasta.SetBounds(m, S(50), Math.Max(S(100), _mais.Left - m - S(12)), S(20));
            int y = S(84);
            if (_faixa.Visible)
            {
                int tw = w - m * 2 - S(170);
                int th = TextRenderer.MeasureText(_aviso.Text, Font, new Size(tw, 999), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
                int fh = Math.Max(S(52), th + S(20));
                _faixa.SetBounds(m, y, w - m * 2, fh);
                _aviso.SetBounds(S(14), (fh - th) / 2, tw, th + S(2)); _acao.SetBounds(_faixa.Width - S(140), (fh - S(32)) / 2, S(128), S(32));
                y += fh + S(12);
            }
            int rodape = S(64);
            _lista.SetBounds(m, y, w - m, h - y - rodape);
            int yy = 0, lw = w - m * 2 - S(4), pos = _lista.AutoScrollPosition.Y;
            foreach (var c in _cartoes) { int a = c.Arrumar(lw - S(6)); c.Location = new Point(0, yy + pos); yy += a + S(10); }
            _barra.SetBounds(0, h - rodape + S(2), w, S(3));
            _fala.SetBounds(m, h - rodape + S(10), w - m * 2, S(20));
            _codigo.SetBounds(m, h - S(29), w - m * 2 - S(90), S(20)); _copiar.SetBounds(w - m - S(80), h - S(33), S(80), S(26));
            ResumeLayout();
        }

        // ---- acoes ----

        void Instalar(IEnumerable<ModInfo> quais)
        {
            var l = quais.ToList(); var j = _jogo; var c = _cat;
            var falta = Carregador.FaltaDotNet(j);
            if (falta.Count > 0 && l.Any(m => m.tipo == "dll")) { DotNet(falta); return; }
            string nova = null;
            Rodar("Começando...", d =>
            {
                j.ExigirFechado();
                if (c.jogoTestado != null && l.Any(m => m.tipo == "dll") && Motor.Sha(j.Em("GameAssembly.dll")) != c.jogoTestado) nova = "sim";
                foreach (var m in l) Mods.Instalar(j, c, m, d);
            }, () =>
            {
                Falar(!Carregador.Gerado(j) && l.Any(m => m.tipo == "dll")
                    ? "Pronto. A primeira abertura do jogo demora alguns minutos e mostra uma janela preta com texto: é normal, não feche."
                    : "Pronto. Pode abrir o jogo.");
                if (nova != null) MessageBox.Show(this, "Instalado, mas a sua versão do OPERATOR é diferente da que a equipe testou. Algum mod pode falhar até sair uma atualização.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            });
        }

        static string[] Zips(IDataObject d)
        {
            var f = d.GetData(DataFormats.FileDrop) as string[];
            return f == null ? new string[0] : f.Where(x => x.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)).ToArray();
        }

        /// ZIPs da equipe arrastados para a janela: guarda e ja instala.
        void Importar(string[] zips)
        {
            if (zips.Length == 0 || _cat == null || _jogo == null) return;
            var c = _cat; var ids = new List<string>();
            Rodar("Lendo o ZIP...", d => { foreach (var z in zips) ids.Add(Importados.Trazer(z, c, d).id); }, () =>
            {
                Catalogo.Juntar(_cat, Importados.Lista());
                Montar(); Atualizar();
                Instalar(_cat.mods.Where(m => ids.Contains(m.id)));
            });
        }

        void EscolherZip()
        {
            using (var d = new OpenFileDialog { Title = "Escolha o ZIP do mod", Filter = "ZIP do mod|*.zip", Multiselect = true })
                if (d.ShowDialog(this) == DialogResult.OK) Importar(d.FileNames);
        }

        void InstalarTudo()
        {
            bool algum = _cartoes.Any(c => c.Estado != Situacao.Fora);
            var l = _cartoes.Where(c => c.Estado == Situacao.Antigo || (!algum && c.Estado == Situacao.Fora)).Select(c => c.Mod).ToList();
            if (l.Count == 0)
            {
                l = _cartoes.Where(c => c.Estado == Situacao.Fora).Select(c => c.Mod).ToList();
                if (MessageBox.Show(this, "Os mods instalados já estão em dia. Instalar também: " + string.Join(", ", l.Select(m => m.nome)) + "?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            }
            Instalar(l);
        }

        void Remover(ModInfo m)
        {
            if (MessageBox.Show(this, "Remover " + m.nome + "? As configurações dele ficam guardadas.", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            var j = _jogo; Rodar("Removendo...", d => Mods.Remover(j, m, d), () => Falar(m.nome + " removido."));
        }

        void Desbloquear(ModInfo m)
        {
            if (MessageBox.Show(this, "Isto troca o seu progresso e as suas conquistas do OPERATOR por um save com missões e itens de desafio liberados.\n\nSeus equipamentos salvos não mudam, e uma cópia da pasta Saves é guardada antes. O jogo pode marcar o save como alterado e desligar placares e conquistas.\n\nContinuar?",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            var j = _jogo; string copia = null;
            Rodar("Desbloqueando...", d => copia = BrasilEB.Desbloquear(j, m, d), () => { Falar("Pronto. Cópia dos saves: " + copia); });
        }

        void DotNet(List<int> quais)
        {
            if (MessageBox.Show(this, "Instalar o .NET " + string.Join(" e o .NET ", quais) + " (Runtime x64) agora?\n\nO Windows baixa e instala direto da Microsoft pelo winget, e pode pedir permissão.", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Rodar("Instalando o .NET...", d =>
            {
                foreach (int v in quais)
                {
                    d("Instalando o .NET " + v + " pelo winget. Se o Windows pedir permissão, aceite.", -1);
                    try
                    {
                        using (var p = Process.Start(new ProcessStartInfo("winget", "install --id Microsoft.DotNet.Runtime." + v + " --exact --architecture x64 --source winget --accept-source-agreements") { UseShellExecute = false }))
                            p.WaitForExit();
                    }
                    catch (System.ComponentModel.Win32Exception) { }          // Windows sem winget
                    if (!Carregador.TemDotNet(v))
                    {
                        Abrir("https://dotnet.microsoft.com/download/dotnet/" + v + ".0");
                        throw new Aviso("O .NET " + v + " não foi instalado automaticamente. Abri a página da Microsoft: em \".NET Runtime\", baixe o instalador Windows x64, instale e volte aqui.");
                    }
                }
            }, () => Falar("O .NET foi instalado."));
        }

        void EscolherPasta()
        {
            using (var d = new FolderBrowserDialog { Description = "Escolha a pasta do OPERATOR (a que tem OPERATOR.exe)", ShowNewFolderButton = false })
            {
                if (_jogo != null) d.SelectedPath = _jogo.Raiz;
                if (d.ShowDialog(this) != DialogResult.OK) return;
                if (!Jogo.Serve(d.SelectedPath)) { MessageBox.Show(this, "Essa pasta não tem uma instalação completa do OPERATOR.", Text); return; }
                Jogo.Lembrar(d.SelectedPath); _jogo = new Jogo(d.SelectedPath); Atualizar();
            }
        }

        void MontarMenu()
        {
            _menu.Items.Clear();
            _menu.Items.Add("Procurar atualizações", null, (s, e) => Carregar());
            _menu.Items.Add("Trocar a pasta do jogo...", null, (s, e) => EscolherPasta());
            if (_jogo != null)
            {
                _menu.Items.Add("Abrir a pasta do jogo", null, (s, e) => Abrir(_jogo.Raiz));
                if (_cat != null) _menu.Items.Add("Instalar de um ZIP...", null, (s, e) => EscolherZip());
                if (_cat != null) _menu.Items.Add("Reinstalar o MelonLoader...", null, (s, e) => ReporCarregador());
            }
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add("Página do projeto", null, (s, e) => Abrir(Catalogo.Pagina));
        }

        void ReporCarregador()
        {
            var falta = Carregador.FaltaDotNet(_jogo); if (!Carregador.TemDotNet(8) && !falta.Contains(8)) falta.Add(8);
            if (falta.Count > 0) { DotNet(falta); return; }
            if (MessageBox.Show(this, "Reinstalar o MelonLoader? Use se o jogo parou de carregar os mods, por exemplo depois de uma atualização.\n\nSeus mods e configurações ficam. A próxima abertura do jogo demora alguns minutos.", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            var j = _jogo; var c = _cat;
            Rodar("Reinstalando o MelonLoader...", d => Carregador.Instalar(j, c.carregador, d), () => Falar("MelonLoader reinstalado. A próxima abertura do jogo demora alguns minutos."));
        }
    }
}
