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

using static OperatorModTool.Lingua;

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
                if (!primeiro) { MessageBox.Show(T("O Operator Mod Tool já está aberto.", "Operator Mod Tool is already open."), "Operator Mod Tool"); return; }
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
        public readonly Mod Mod;
        public readonly Botao Tirar = new Botao(T("Remover", "Remove")), Extra;
        readonly Label _nome = new Label(), _estado = new Label(), _desc = new Label();
        readonly Func<int, int> S;

        public Cartao(Mod m, Func<int, int> s, Font forte)
        {
            Mod = m; S = s; BackColor = Cor.Cartao; DoubleBuffered = true;
            foreach (var l in new[] { _nome, _estado, _desc }) { l.AutoSize = false; l.UseMnemonic = false; l.BackColor = Cor.Cartao; Controls.Add(l); }
            _nome.Font = forte; _nome.ForeColor = Cor.Texto; _nome.Text = m.nome; _nome.AutoSize = true;
            _estado.ForeColor = Cor.Certo; _estado.Text = string.IsNullOrEmpty(m.versao) ? T("Instalado", "Installed") : T("Instalado, versão ", "Installed, version ") + m.versao;
            _desc.ForeColor = Cor.Fraco; _desc.Text = m.descricao ?? "";
            Tirar.AccessibleName = T("Remover ", "Remove ") + m.nome; Controls.Add(Tirar);
            if (m.Pacote && BrasilEB.PodeDesbloquear) { Extra = new Botao(T("Desbloquear tudo", "Unlock all")); Controls.Add(Extra); }
        }

        public void Liberar(bool sim) { Tirar.Enabled = sim; if (Extra != null) Extra.Enabled = sim; }

        public int Arrumar(int largura)
        {
            int bw = S(126), bh = S(32), m = S(16), tw = largura - bw - m * 3;
            _nome.Location = new Point(m, S(12));
            _estado.SetBounds(m, S(38), tw, S(20));
            int h = _desc.Text.Length == 0 ? 0 : TextRenderer.MeasureText(_desc.Text, _desc.Font, new Size(tw, 9999), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + S(4);
            _desc.SetBounds(m, S(62), tw, h); _desc.Visible = h > 0;
            int x = largura - bw - m;
            Tirar.SetBounds(x, S(18), bw, bh);
            int alto = Math.Max(S(62) + h + S(h > 0 ? 12 : 6), S(68));
            if (Extra != null) { Extra.SetBounds(x, S(18) + bh + S(8), bw, bh); alto = Math.Max(alto, S(18) + bh * 2 + S(8) + S(16)); }
            Size = new Size(largura, alto);
            return alto;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var p = new Pen(Cor.Borda)) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }
    }

    /// Lista vazia: onde soltar o ZIP.
    class Vazio : Control
    {
        public Font Forte;
        public Vazio() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); Cursor = Cursors.Hand; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Cor.Fundo);
            using (var p = new Pen(Cor.Borda, 2) { DashStyle = DashStyle.Dash }) using (var c = Desenho.Redondo(new Rectangle(2, 2, Width - 5, Height - 5), 8)) g.DrawPath(p, c);
            int m = Height / 2, a = Forte.Height;
            TextRenderer.DrawText(g, T("Arraste para cá o ZIP de um mod", "Drag a mod's ZIP here"), Forte, new Rectangle(0, m - a - 4, Width, a + 4), Cor.Texto, TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g, T("Não precisa extrair. Ele é instalado na hora.", "No need to extract it. It is installed right away."), Font, new Rectangle(0, m + 6, Width, a + 4), Cor.Fraco, TextFormatFlags.HorizontalCenter);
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
        readonly Vazio _vazio = new Vazio();
        readonly Botao _tudo = new Botao(T("Adicionar mod", "Add mod"), true), _jogar = new Botao(T("Abrir o jogo", "Open the game")), _mais = new Botao(T("Mais", "More")), _acao = new Botao("", true), _copiar = new Botao(T("Copiar", "Copy"));
        readonly Panel _faixa = new Panel(); readonly Rolagem _lista = new Rolagem(); readonly Barra _barra = new Barra();
        readonly ContextMenuStrip _menu = new ContextMenuStrip();
        readonly List<Cartao> _cartoes = new List<Cartao>();
        readonly Font _forte;
        Jogo _jogo; bool _ocupado; string _conjunto; Action _aoClicar;

        public Janela()
        {
            using (var g = CreateGraphics()) _f = g.DpiX / 96f;
            Text = "Operator Mod Tool 1.1.0"; BackColor = Cor.Fundo; ForeColor = Cor.Texto; AutoScaleMode = AutoScaleMode.None;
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
            Controls.AddRange(new Control[] { _titulo, _pasta, _tudo, _jogar, _mais, _faixa, _vazio, _lista, _barra, _fala, _codigo, _copiar });

            _vazio.Font = Font; _vazio.Forte = _forte; _vazio.Click += (s, e) => { if (!_ocupado && _jogo != null) EscolherZip(); };
            _tudo.Click += (s, e) => EscolherZip();
            _jogar.Click += (s, e) => Abrir("steam://rungameid/" + Jogo.Appid);
            _mais.Click += (s, e) => { MontarMenu(); _menu.Show(_mais, new Point(0, _mais.Height)); };
            _acao.Click += (s, e) => { if (_aoClicar != null) _aoClicar(); };
            _copiar.Click += (s, e) => { try { Clipboard.SetText(_conjunto); Falar(T("Código copiado. Quem tem o mesmo código está com os mesmos mods.", "Code copied. Anyone with the same code has the same mods.")); } catch { } };
            Resize += (s, e) => Arrumar();
            Activated += (s, e) => { if (!_ocupado) Atualizar(); };
            FormClosing += (s, e) =>
            {
                if (_ocupado && MessageBox.Show(this, T("Uma instalação está em andamento. Fechar agora pode deixá-la pela metade. Fechar mesmo assim?", "An installation is in progress. Closing now may leave it half done. Close anyway?"), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) e.Cancel = true;
            };
            AllowDrop = true;
            DragEnter += (s, e) => e.Effect = !_ocupado && _jogo != null && Zips(e.Data).Length > 0 ? DragDropEffects.Copy : DragDropEffects.None;
            DragDrop += (s, e) => { var z = Zips(e.Data); BeginInvoke((Action)(() => Importar(z))); };
            Shown += (s, e) => { string p = Jogo.Achar(); if (p != null) _jogo = new Jogo(p); Atualizar(); };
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

        void Montar()
        {
            var l = _jogo == null ? new List<Mod>() : Mods.Listar(_jogo);
            string marca = string.Join("|", l.Select(m => m.id + m.versao + m.descricao)) + BrasilEB.PodeDesbloquear;
            if (marca == _marca) return;                         // nada mudou: nao piscar
            _marca = marca;
            _lista.SuspendLayout(); _lista.Controls.Clear();
            foreach (var c in _cartoes) c.Dispose();
            _cartoes.Clear();
            foreach (var m in l)
            {
                var c = new Cartao(m, S, _forte); var mm = m;
                c.Tirar.Click += (s, e) => Remover(mm);
                if (c.Extra != null) c.Extra.Click += (s, e) => Desbloquear();
                _cartoes.Add(c); _lista.Controls.Add(c);
            }
            _lista.ResumeLayout();
        }
        string _marca;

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
                Falar(T("Não terminou.", "Did not finish."));
                Registrar(erro);
                MessageBox.Show(this, Explicar(erro), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        static string Explicar(Exception e)
        {
            if (e is Aviso) return e.Message;
            if (e is UnauthorizedAccessException) return T("O Windows não deixou escrever na pasta do jogo.\nFeche o jogo. Se continuar, clique com o botão direito no Operator Mod Tool e escolha Executar como administrador.\n(", "Windows blocked writing to the game folder.\nClose the game. If it keeps happening, right-click Operator Mod Tool and choose Run as administrator.\n(") + e.Message + ")";
            // 0x800700E1 / E2: o Windows Defender barrou o arquivo
            if (e.HResult == unchecked((int)0x800700E1) || e.HResult == unchecked((int)0x800700E2)) return T("O antivírus barrou um dos arquivos, e a instalação parou.\nAbra Segurança do Windows > Histórico de proteção, veja o nome da ameaça e avise quem fez o mod.\n(", "The antivirus blocked one of the files and the installation stopped.\nOpen Windows Security > Protection history, note the threat name and tell the mod's author.\n(") + e.Message + ")";
            return T("Deu erro: ", "Error: ") + e.Message;
        }

        static void Registrar(Exception e) { try { File.AppendAllText(Path.Combine(Pastas.Dados, "erros.txt"), DateTime.Now + "\r\n" + e + "\r\n\r\n"); } catch { } }

        void Atualizar()
        {
            bool livre = !_ocupado && _jogo != null;
            _pasta.Text = _jogo != null ? _jogo.Raiz : T("Pasta do OPERATOR não encontrada", "OPERATOR folder not found");
            if (!_ocupado) try { Montar(); } catch (Exception e) { Registrar(e); }
            foreach (var c in _cartoes) c.Liberar(livre);
            _lista.Visible = _cartoes.Count > 0; _vazio.Visible = _cartoes.Count == 0;
            _tudo.Enabled = livre; _jogar.Enabled = !_ocupado; _mais.Enabled = !_ocupado;
            if (!_ocupado) { Faixa(); Codigo(); }
            Arrumar();
        }

        void Faixa()
        {
            string t = null, b = null; _aoClicar = null;
            if (_jogo == null) { t = T("Não achei o OPERATOR neste PC. Na Steam: botão direito no jogo > Gerenciar > Explorar arquivos locais mostra a pasta.", "OPERATOR was not found on this PC. In Steam: right-click the game > Manage > Browse local files shows the folder."); b = T("Escolher pasta", "Choose folder"); _aoClicar = EscolherPasta; }
            else if (Carregador.FaltaDotNet(_jogo).Count > 0)
            {
                var f = Carregador.FaltaDotNet(_jogo);
                t = T("Falta o .NET ", "Missing .NET ") + string.Join(T(" e o .NET ", " and .NET "), f) + T(", programa gratuito da Microsoft que os mods precisam para rodar.", ", free software from Microsoft that the mods need to run."); b = T("Instalar .NET", "Install .NET"); _aoClicar = () => DotNet(f);
            }
            else
            {
                List<string> x; try { x = Mods.DeFora(_jogo); } catch { x = new List<string>(); }
                if (x.Count > 0) { t = T("Há mods no jogo que não foram instalados por aqui: ", "The game has mods that were not installed from here: ") + string.Join(", ", x.Take(4)) + (x.Count > 4 ? T(" e mais ", " and more: ") + (x.Count - 4) : "") + T(". Arraste o ZIP deles para que apareçam na lista.", ". Drag their ZIPs in to have them listed."); b = T("Abrir a pasta", "Open folder"); _aoClicar = () => Abrir(_jogo.Raiz); }
            }
            _faixa.Visible = t != null; if (t != null) { _aviso.Text = t; _acao.Text = b; }
        }

        void Codigo()
        {
            try { _conjunto = _jogo != null ? _jogo.Conjunto() : null; } catch { _conjunto = null; }
            _codigo.Text = _conjunto != null ? T("Código dos seus mods: ", "Your mods code: ") + _conjunto + T("   (igual ao dos colegas = mesmos mods)", "   (same as your teammates' = same mods)") : "";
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
            _lista.SetBounds(m, y, w - m, h - y - rodape); _vazio.SetBounds(m, y, w - m * 2, h - y - rodape - S(10));
            int yy = 0, lw = w - m * 2 - S(4), pos = _lista.AutoScrollPosition.Y;
            foreach (var c in _cartoes) { int a = c.Arrumar(lw - S(6)); c.Location = new Point(0, yy + pos); yy += a + S(10); }
            _barra.SetBounds(0, h - rodape + S(2), w, S(3));
            _fala.SetBounds(m, h - rodape + S(10), w - m * 2, S(20));
            _codigo.SetBounds(m, h - S(29), w - m * 2 - S(90), S(20)); _copiar.SetBounds(w - m - S(80), h - S(33), S(80), S(26));
            ResumeLayout();
        }

        // ---- acoes ----

        static string[] Zips(IDataObject d)
        {
            var f = d.GetData(DataFormats.FileDrop) as string[];
            return f == null ? new string[0] : f.Where(x => x.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || x.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).ToArray();
        }

        /// ZIPs arrastados: le todos, confere e so entao instala.
        void Importar(string[] zips)
        {
            if (zips.Length == 0 || _jogo == null || _ocupado) return;
            var j = _jogo; var novos = new List<Mod>(); var ruins = new List<string>();
            Rodar(T("Lendo o ZIP...", "Reading the ZIP..."), d =>
            {
                foreach (var z in zips) { d(T("Lendo ", "Reading ") + Path.GetFileName(z) + "...", -1); try { novos.AddRange(Leitor.Ler(z)); } catch (Aviso a) { ruins.Add(a.Message); } }
            }, () =>
            {
                if (ruins.Count > 0) MessageBox.Show(this, string.Join("\n\n", ruins), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                foreach (var m in novos.ToList())
                {
                    var a = Mods.Listar(j).FirstOrDefault(x => x.id == m.id); Version va, vm;
                    if (a != null && Version.TryParse(a.versao, out va) && Version.TryParse(m.versao, out vm) && vm < va
                        && MessageBox.Show(this, m.nome + T(": você tem a versão ", ": you have version ") + a.versao + T(", e esse ZIP é da ", ", and this ZIP is ") + m.versao + T(", mais antiga. Trocar mesmo assim?", ", which is older. Replace it anyway?"), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) novos.Remove(m);
                }
                if (novos.Count > 0) Instalar(novos);
            });
        }

        void Instalar(List<Mod> l)
        {
            var j = _jogo; bool melon = l.Any(m => !m.Pacote);
            var falta = Carregador.FaltaDotNet(j);
            if (falta.Count > 0 && melon) { DotNet(falta, () => Instalar(l)); return; }
            Rodar(T("Começando...", "Starting..."), d => { j.ExigirFechado(); foreach (var m in l) Mods.Instalar(j, m, d); }, () =>
                Falar((l.Count == 1 ? l[0].nome + T(" instalado. ", " installed. ") : l.Count + T(" mods instalados. ", " mods installed. ")) + (melon && !Carregador.Gerado(j)
                    ? T("A primeira abertura do jogo demora: não feche a janela preta.", "The first launch of the game is slow: do not close the black window.")
                    : T("Pode abrir o jogo.", "You can open the game."))));
        }

        void EscolherZip()
        {
            using (var d = new OpenFileDialog { Title = T("Escolha o ZIP do mod", "Choose the mod's ZIP"), Filter = T("Mod (ZIP ou DLL)", "Mod (ZIP or DLL)") + "|*.zip;*.dll", Multiselect = true })
                if (d.ShowDialog(this) == DialogResult.OK) Importar(d.FileNames);
        }

        void Remover(Mod m)
        {
            if (MessageBox.Show(this, T("Remover ", "Remove ") + m.nome + T("? As configurações dele ficam guardadas.", "? Its settings will be kept."), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            var j = _jogo; Rodar(T("Removendo...", "Removing..."), d => Mods.Remover(j, m, d), () => Falar(m.nome + T(" removido.", " removed.")));
        }

        void Desbloquear()
        {
            if (MessageBox.Show(this, T("Isto troca o seu progresso e as suas conquistas do OPERATOR por um save com missões e itens de desafio liberados.\n\nSeus equipamentos salvos não mudam, e uma cópia da pasta Saves é guardada antes. O jogo pode marcar o save como alterado e desligar placares e conquistas.\n\nContinuar?", "This replaces your OPERATOR progress and achievements with a save that has missions and challenge items unlocked.\n\nYour saved loadouts do not change, and a copy of the Saves folder is made first. The game may flag the save as modified and turn off leaderboards and achievements.\n\nContinue?"),
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            var j = _jogo; string copia = null;
            Rodar(T("Desbloqueando...", "Unlocking..."), d => copia = BrasilEB.Desbloquear(j), () => { Falar(T("Pronto. Cópia dos saves: ", "Done. Copy of your saves: ") + copia); });
        }

        void DotNet(List<int> quais, Action depois = null)
        {
            if (MessageBox.Show(this, T("Instalar o .NET ", "Install .NET ") + string.Join(T(" e o .NET ", " and .NET "), quais) + T(" (Runtime x64) agora?\n\nO Windows baixa e instala direto da Microsoft pelo winget, e pode pedir permissão.", " (Runtime x64) now?\n\nWindows downloads and installs it straight from Microsoft using winget, and may ask for permission."), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Rodar(T("Instalando o .NET...", "Installing .NET..."), d =>
            {
                foreach (int v in quais)
                {
                    d(T("Instalando o .NET ", "Installing .NET ") + v + T(" pelo winget. Se o Windows pedir permissão, aceite.", " using winget. If Windows asks for permission, accept."), -1);
                    try
                    {
                        using (var p = Process.Start(new ProcessStartInfo("winget", "install --id Microsoft.DotNet.Runtime." + v + " --exact --architecture x64 --source winget --accept-source-agreements") { UseShellExecute = false }))
                            p.WaitForExit();
                    }
                    catch (System.ComponentModel.Win32Exception) { }          // Windows sem winget
                    if (!Carregador.TemDotNet(v))
                    {
                        Abrir("https://dotnet.microsoft.com/download/dotnet/" + v + ".0");
                        throw new Aviso(T("O .NET ", ".NET ") + v + T(" não foi instalado automaticamente. Abri a página da Microsoft: em \".NET Runtime\", baixe o instalador Windows x64, instale e volte aqui.", " was not installed automatically. The Microsoft page is now open: under \".NET Runtime\", download the Windows x64 installer, install it and come back here."));
                    }
                }
            }, () => { Falar(T("O .NET foi instalado.", ".NET was installed.")); if (depois != null) depois(); });
        }

        void EscolherPasta()
        {
            using (var d = new FolderBrowserDialog { Description = T("Escolha a pasta do OPERATOR (a que tem OPERATOR.exe)", "Choose the OPERATOR folder (the one with OPERATOR.exe)"), ShowNewFolderButton = false })
            {
                if (_jogo != null) d.SelectedPath = _jogo.Raiz;
                if (d.ShowDialog(this) != DialogResult.OK) return;
                if (!Jogo.Serve(d.SelectedPath)) { MessageBox.Show(this, T("Essa pasta não tem uma instalação completa do OPERATOR.", "That folder does not have a complete OPERATOR installation."), Text); return; }
                Jogo.Lembrar(d.SelectedPath); _jogo = new Jogo(d.SelectedPath); Atualizar();
            }
        }

        void MontarMenu()
        {
            _menu.Items.Clear();
            _menu.Items.Add(T("Trocar a pasta do jogo...", "Change the game folder..."), null, (s, e) => EscolherPasta());
            if (_jogo != null)
            {
                _menu.Items.Add(T("Abrir a pasta do jogo", "Open the game folder"), null, (s, e) => Abrir(_jogo.Raiz));
                _menu.Items.Add(T("Instalar de um ZIP...", "Install from a ZIP..."), null, (s, e) => EscolherZip());
                _menu.Items.Add(T("Limpar o jogo...", "Clean the game..."), null, (s, e) => Limpar());
                _menu.Items.Add(T("Reinstalar o MelonLoader...", "Reinstall MelonLoader..."), null, (s, e) => ReporCarregador());
            }
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(T("Página do projeto", "Project page"), null, (s, e) => Abrir("https://github.com/Gb5sZ/Operator-Mod-Tool"));
        }

        void Limpar()
        {
            if (MessageBox.Show(this, T("Deixar o OPERATOR sem nenhum mod?\n\nSaem todos os mods, inclusive os que não foram instalados por aqui, o MelonLoader e as configurações dos mods (pasta UserData). As pastas Mods, Plugins, UserLibs e UserData vão para a Lixeira. O Brasil EB é desfeito com os arquivos originais guardados.\n\nSeus saves não mudam.",
                "Leave OPERATOR with no mods at all?\n\nThis removes every mod, including those not installed from here, MelonLoader and the mods' settings (UserData folder). The Mods, Plugins, UserLibs and UserData folders go to the Recycle Bin. Brasil EB is undone using the saved original files.\n\nYour saves do not change."),
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            var j = _jogo;
            Rodar(T("Limpando o jogo...", "Cleaning the game..."), d => Mods.Limpar(j, d), () => Falar(T("Pronto. O jogo está sem mods.", "Done. The game has no mods.")));
        }

        void ReporCarregador()
        {
            var falta = Carregador.FaltaDotNet(_jogo); if (!Carregador.TemDotNet(8) && !falta.Contains(8)) falta.Add(8);
            if (falta.Count > 0) { DotNet(falta); return; }
            if (MessageBox.Show(this, T("Reinstalar o MelonLoader? Use se o jogo parou de carregar os mods, por exemplo depois de uma atualização.\n\nSeus mods e configurações ficam. A próxima abertura do jogo demora alguns minutos.", "Reinstall MelonLoader? Use this if the game stopped loading mods, for example after an update.\n\nYour mods and settings stay. The next launch of the game takes a few minutes."), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            var j = _jogo;
            Rodar(T("Reinstalando o MelonLoader...", "Reinstalling MelonLoader..."), d => Carregador.Instalar(j, d), () => Falar(T("MelonLoader reinstalado. A próxima abertura do jogo demora alguns minutos.", "MelonLoader reinstalled. The next launch of the game takes a few minutes.")));
        }
    }
}
