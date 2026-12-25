// G15-ModoG — tecla G (Modo G) do Dell G15 no Windows, sem o Alienware Command Center.
// Projeto: https://github.com/gillemosai/dell-g15-keyboard-backlight-solution
//
// Fica em segundo plano e, quando a tecla G é apertada, liga ou desliga:
//   - o Modo G do notebook (perfil térmico 0xAB + Game Shift, os mesmos comandos do driver do Linux);
//   - o modo de energia "Melhor desempenho" do Windows, na tomada;
//   - se a pessoa escolher, as animações e a transparência do Windows ficam desligadas.
// Ao desligar, tudo volta ao que estava antes.
//
// Precisa de administrador, porque o Windows só libera os comandos da Dell assim. Por isso é
// instalado em Arquivos de Programas (que outros programas não conseguem alterar) e iniciado
// por uma tarefa agendada. A tecla é recebida com RegisterHotKey: ele não lê o teclado.
//
// Compilar (C# 5, já vem no Windows): veja compilar-modo-g.bat
//   G15-ModoG.exe --instalar | --desinstalar | --segundo-plano

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("G15 Modo G")]
[assembly: AssemblyProduct("G15 Modo G")]
[assembly: AssemblyVersion("1.1.0.0")]

namespace G15
{
    // ---------------------------------------------------------------- Windows
    static class Api
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct AnimationInfo { public uint Tamanho; public int Animar; }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")]
        public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern uint RegisterWindowMessage(string nome);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool ChangeWindowMessageFilterEx(IntPtr h, uint msg, uint acao, IntPtr s);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindow(string classe, string titulo);
        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, string l, uint modo, uint ms, out IntPtr r);
        [DllImport("user32.dll")]
        public static extern bool SystemParametersInfo(uint acao, uint p, ref AnimationInfo i, uint gravar);
        [DllImport("user32.dll")]
        public static extern bool SystemParametersInfo(uint acao, uint p, out int valor, uint gravar);
        [DllImport("user32.dll")]
        public static extern bool SystemParametersInfo(uint acao, uint p, IntPtr valor, uint gravar);

        [DllImport("powrprof.dll")]
        public static extern uint PowerGetUserConfiguredACPowerMode(out Guid g);
        [DllImport("powrprof.dll")]
        public static extern uint PowerSetUserConfiguredACPowerMode(ref Guid g);
        // Windows 10: só existe a versão que vale para a fonte de energia atual
        [DllImport("powrprof.dll")]
        public static extern uint PowerGetActualOverlayScheme(out Guid g);
        [DllImport("powrprof.dll")]
        public static extern uint PowerSetActiveOverlayScheme(Guid g);
    }

    // ------------------------------------------------- comandos da Dell (WMI)
    class Notebook
    {
        public const uint Falha = 0xFFFFFFFF;
        public const byte ModoG = 0xAB;
#if SIMULAR
        // Notebook de mentira, para testar sem administrador
        static byte perfil = 0xA1; static uint shift = 0;
        public static bool Recusar = Environment.GetEnvironmentVariable("G15_RECUSAR") == "1";
        uint Chamar(string metodo, byte op, byte arg)
        {
            if (metodo == "Thermal_Control") { if (Recusar && arg == ModoG) return Falha; perfil = arg; return 0; }
            if (metodo == "GameShiftStatus") { if (op == 1) shift = 1 - shift; return shift; }
            switch (op)
            {
                case 0x02: return 2 + (2 << 8) + (4 << 24);
                case 0x03: return new uint[] { 0x32, 0x33, 1, 6, 0xA0, 0xA1, 0xA2, 0xA3 }[arg];
                case 0x05: return perfil == ModoG ? 4400u : 2100u;
                case 0x0A: return 0xA0;
                case 0x0B: return perfil;
            }
            return Falha;
        }
#else
        readonly ManagementObject dell;

        public Notebook()
        {
            string modelo = "";
            using (var b = new ManagementObjectSearcher("SELECT Model FROM Win32_ComputerSystem"))
                foreach (ManagementObject o in b.Get()) modelo = Convert.ToString(o["Model"]);
            if (modelo.IndexOf("Dell G", StringComparison.OrdinalIgnoreCase) < 0)
                throw new Exception("O Modo G só existe nos notebooks Dell da linha G (este é: " + modelo + ").");
            try
            {
                using (var b = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM AWCCWmiMethodFunction"))
                    foreach (ManagementObject o in b.Get()) { dell = o; break; }
            }
            catch (ManagementException) { }
            if (dell == null) throw new Exception("Este notebook não respondeu aos comandos do Modo G.");
        }

        // Byte 0 = operação, byte 1 = argumento
        uint Chamar(string metodo, byte op, byte arg)
        {
            using (var entrada = dell.GetMethodParameters(metodo))
            {
                entrada["arg2"] = (uint)(op | (arg << 8));
                using (var saida = dell.InvokeMethod(metodo, entrada, null))
                    return Convert.ToUInt32(saida["argr"]);
            }
        }
#endif
        uint Ler(string metodo, byte op, byte arg, string oque)
        {
            uint v = Chamar(metodo, op, arg);
            if (v == Falha) throw new Exception("O notebook não informou " + oque + ".");
            return v;
        }

        public byte Perfil() { return (byte)Ler("Thermal_Information", 0x0B, 0, "o perfil atual"); }
        public byte Equilibrado() { return (byte)Ler("Thermal_Information", 0x0A, 0, "o perfil equilibrado"); }
        public bool GameShift() { return Ler("GameShiftStatus", 0x02, 0, "o Game Shift") != 0; }

        List<byte> Ids(bool perfis)
        {
            byte[] q = BitConverter.GetBytes(Ler("Thermal_Information", 0x02, 0, "os perfis"));
            int de = perfis ? q[0] + q[1] + q[2] : 0, n = perfis ? q[3] : q[0];
            var ids = new List<byte>();
            for (int i = 0; i < n; i++) ids.Add((byte)Ler("Thermal_Information", 0x03, (byte)(de + i), "os perfis"));
            return ids;
        }

        public bool PerfilValido(byte p) { return Ids(true).Contains(p); }

        public uint[] Rotacoes()
        {
            var r = new List<uint>();
            foreach (byte id in Ids(false)) r.Add(Chamar("Thermal_Information", 0x05, id));
            return r.ToArray();
        }

        public void Definir(byte novoPerfil, bool gameShift)
        {
            // Mesma ordem do driver do Linux: Game Shift e depois o perfil
            if (GameShift() != gameShift) Chamar("GameShiftStatus", 0x01, 0);
            if (Chamar("Thermal_Control", 0x01, novoPerfil) == Falha || Perfil() != novoPerfil)
                throw new Exception("O notebook recusou o perfil 0x" + novoPerfil.ToString("X2") + ".");
        }
    }

    // ----------------------------------------------- energia e efeitos do Windows
    static class Energia
    {
        public static readonly Guid Melhor = new Guid("ded574b5-45a0-4f42-8737-46345c09c238");

        public static Guid Ler()
        {
            Guid g; uint e;
            try { e = Api.PowerGetUserConfiguredACPowerMode(out g); }
            catch (EntryPointNotFoundException) { e = Api.PowerGetActualOverlayScheme(out g); }
            if (e != 0) throw new Win32Exception((int)e);
            return g;
        }

        public static void Definir(Guid g)
        {
            uint e;
            try { e = Api.PowerSetUserConfiguredACPowerMode(ref g); }
            catch (EntryPointNotFoundException) { e = Api.PowerSetActiveOverlayScheme(g); }
            if (e != 0) throw new Win32Exception((int)e);
        }
    }

    static class Efeitos
    {
        const string Tema = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        // "janelas,controles,transparência", cada um 0 ou 1
        public static string Ler()
        {
            var i = new Api.AnimationInfo(); i.Tamanho = 8;
            int controles;
            Api.SystemParametersInfo(0x48, 8, ref i, 0);
            Api.SystemParametersInfo(0x1042, 0, out controles, 0);
            object t = Registry.GetValue(@"HKEY_CURRENT_USER\" + Tema, "EnableTransparency", 1);
            return (i.Animar != 0 ? "1," : "0,") + (controles != 0 ? "1," : "0,") + (t is int && (int)t == 0 ? "0" : "1");
        }

        public static void Definir(string estado)
        {
            string[] v = estado.Split(',');
            if (v.Length != 3 || estado == Ler()) return;
            var i = new Api.AnimationInfo(); i.Tamanho = 8; i.Animar = v[0] == "1" ? 1 : 0;
            Api.SystemParametersInfo(0x49, 8, ref i, 1);
            Api.SystemParametersInfo(0x1043, 0, new IntPtr(v[1] == "1" ? 1 : 0), 1);
            Registry.SetValue(@"HKEY_CURRENT_USER\" + Tema, "EnableTransparency", v[2] == "1" ? 1 : 0, RegistryValueKind.DWord);
            IntPtr r;
            Api.SendMessageTimeout(new IntPtr(0xFFFF), 0x1A, IntPtr.Zero, "ImmersiveColorSet", 2, 100, out r);
        }
    }

    // O Windows avisa cada programa aberto quando as animações mudam, e isso pode levar
    // segundos. Esta fila faz a mudança em ordem, sem travar a tecla G.
    static class Fila
    {
        static readonly BlockingCollection<Action> tarefas = Criar();

        static BlockingCollection<Action> Criar()
        {
            var fila = new BlockingCollection<Action>();
            var t = new Thread(delegate() { foreach (Action a in fila.GetConsumingEnumerable()) a(); });
            t.IsBackground = true;
            t.Start();
            return fila;
        }

        public static void Por(Action a) { tarefas.Add(a); }

        public static void Terminar(int ms)
        {
            var fim = new ManualResetEvent(false);
            Por(delegate { fim.Set(); });
            fim.WaitOne(ms);
        }
    }

    // ------------------------------------------- o que estava antes de ligar
    static class Memoria
    {
#if SIMULAR
        const string Chave = @"HKEY_CURRENT_USER\Software\G15-ModoG-Simulado";
#else
        const string Chave = @"HKEY_CURRENT_USER\Software\G15-ModoG";
#endif
        public static string Ler(string nome) { return Registry.GetValue(Chave, nome, "") as string ?? ""; }
        public static void Gravar(string nome, string valor) { Registry.SetValue(Chave, nome, valor); }
        public static void Apagar() { Registry.CurrentUser.DeleteSubKeyTree(Chave.Substring(18), false); }
    }

    static class Diario
    {
        static readonly string Arquivo = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "G15-ModoG.log");
        public static void Anotar(string texto)
        {
            try
            {
                if (File.Exists(Arquivo) && new FileInfo(Arquivo).Length > 200000) File.Delete(Arquivo);
                File.AppendAllText(Arquivo, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + texto + Environment.NewLine, Encoding.UTF8);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    // ------------------------------------------------------------ liga/desliga
    class Turbo
    {
        Notebook nb;
        public bool Ativo { get; private set; }

        Notebook Nb { get { return nb ?? (nb = new Notebook()); } }

        public bool SemAnimacoes
        {
            get { return Memoria.Ler("SemAnimacoes") == "1"; }
            set
            {
                Memoria.Gravar("SemAnimacoes", value ? "1" : "0");
                if (!Ativo) return;
                if (value) DesligarEfeitos(); else VoltarEfeitos();
            }
        }

        static void DesligarEfeitos()
        {
            Fila.Por(delegate
            {
                Tentar("desligar as animações", delegate
                {
                    if (Memoria.Ler("Efeitos") == "") Memoria.Gravar("Efeitos", Efeitos.Ler());
                    Efeitos.Definir("0,0,0");
                });
            });
        }

        static void VoltarEfeitos()
        {
            Fila.Por(delegate
            {
                Tentar("voltar as animações", delegate
                {
                    string antes = Memoria.Ler("Efeitos");
                    if (antes == "") return;
                    Efeitos.Definir(antes);
                    Memoria.Gravar("Efeitos", "");
                });
            });
        }

        static void VoltarEnergia()
        {
            Guid g;
            string antes = Memoria.Ler("Energia");
            if (antes == "") return;
            // Se a pessoa trocou o modo no meio do caminho, respeita a escolha dela
            if (Guid.TryParse(antes, out g) && Energia.Ler() == Energia.Melhor) Energia.Definir(g);
            Memoria.Gravar("Energia", "");
        }

        // Ao iniciar: o computador pode ter sido desligado com o Modo G ligado
        public void Recuperar()
        {
            bool ligado = Nb.Perfil() == Notebook.ModoG;
            if (ligado) { Ativo = true; Diario.Anotar("iniciou com o Modo G já ligado"); }
            else { Tentar("voltar a energia", VoltarEnergia); VoltarEfeitos(); }
        }

        static void Tentar(string oque, Action acao)
        {
            try { acao(); }
            catch (Exception e) { Diario.Anotar("falha ao " + oque + ": " + e.Message); }
        }

        public void Ligar()
        {
            byte antes = Nb.Perfil();
            if (antes != Notebook.ModoG)
            {
                Memoria.Gravar("Perfil", antes.ToString());
                Memoria.Gravar("GameShift", Nb.GameShift() ? "1" : "0");
            }
            try { Nb.Definir(Notebook.ModoG, true); }
            catch
            {
                Tentar("voltar o perfil", VoltarNotebook);
                throw;
            }
            Ativo = true;
            Tentar("mudar a energia", delegate
            {
                Guid g = Energia.Ler();
                if (g == Energia.Melhor) return;
                if (Memoria.Ler("Energia") == "") Memoria.Gravar("Energia", g.ToString());
                Energia.Definir(Energia.Melhor);
            });
            if (SemAnimacoes) DesligarEfeitos();
            Anotar("LIGADO");
        }

        void VoltarNotebook()
        {
            byte p;
            if (!byte.TryParse(Memoria.Ler("Perfil"), out p) || p == Notebook.ModoG || !Nb.PerfilValido(p)) p = Nb.Equilibrado();
            Nb.Definir(p, Memoria.Ler("GameShift") == "1");
        }

        public void Desligar()
        {
            // Primeiro o Windows: ao desligar o computador, pode não dar tempo de tudo
            Tentar("voltar a energia", VoltarEnergia);
            VoltarEfeitos();
            VoltarNotebook();
            Ativo = false;
            Anotar("desligado");
        }

        // Depois da suspensão, o notebook pode voltar ao perfil comum
        public void Reaplicar()
        {
            if (Ativo && Nb.Perfil() != Notebook.ModoG) { Nb.Definir(Notebook.ModoG, true); Anotar("reaplicado"); }
        }

        public uint[] Rotacoes() { return Nb.Rotacoes(); }

        void Anotar(string estado)
        {
            Tentar("anotar", delegate
            {
                Diario.Anotar(string.Format("{0}: perfil 0x{1:X2}, Game Shift {2}, energia {3}",
                    estado, Nb.Perfil(), Nb.GameShift() ? 1 : 0, Energia.Ler() == Energia.Melhor ? "melhor desempenho" : Energia.Ler().ToString()));
            });
        }
    }

    // ----------------------------------------------------------- aviso na tela
    class Aviso : Form
    {
        readonly Label texto = new Label();
        readonly System.Windows.Forms.Timer relogio = new System.Windows.Forms.Timer();

        public Aviso()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(28, 28, 32);
            Opacity = 0.93;
            texto.AutoSize = true;
            texto.Font = new Font("Segoe UI", 15f, FontStyle.Bold);
            texto.Location = new Point(24, 16);
            Controls.Add(texto);
            relogio.Tick += delegate { relogio.Stop(); Hide(); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams c = base.CreateParams;
                // não rouba o foco do jogo, não recebe cliques e fica por cima
                c.ExStyle |= 0x08000000 | 0x80 | 0x20 | 0x8;
                return c;
            }
        }

        public void Mostrar(string mensagem, Color cor, int ms)
        {
            texto.Text = mensagem;
            texto.ForeColor = cor;
            ClientSize = new Size(texto.PreferredWidth + 48, texto.PreferredHeight + 32);
            Rectangle tela = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(tela.Left + (tela.Width - Width) / 2, tela.Bottom - Height - 80);
            relogio.Stop(); relogio.Interval = ms; relogio.Start();
            Show();
        }
    }

    // ----------------------------------------------------- programa residente
    class Residente : Form
    {
#if SIMULAR
        public const string Titulo = "G15-ModoG-Simulado";
#else
        public const string Titulo = "G15-ModoG";
#endif
        // Pedidos do app "Cor do Teclado" (veja g15_teclado_windows.py)
        public const int PedirEstado = 0, PedirRotacao1 = 1, PedirRotacao2 = 2, Alternar = 10, Ligar = 11,
                         Desligar = 12, SemAnimacoes = 13, ComAnimacoes = 14, MedirRotacao = 15, Encerrar = 20;
        public static readonly uint Mensagem = Api.RegisterWindowMessage("G15-ModoG-Pedido");

        const int WmHotkey = 0x312, WmEndSession = 0x16, WmPowerBroadcast = 0x218;
        const uint TeclaF17 = 0x80, SemRepetir = 0x4000;

        readonly Turbo turbo = new Turbo();
        readonly Aviso aviso = new Aviso();
        readonly NotifyIcon bandeja = new NotifyIcon();
        readonly Icon iconeLigado = Desenhar(Color.FromArgb(230, 60, 40)), iconeDesligado = Desenhar(Color.FromArgb(110, 110, 118));
        readonly ToolStripMenuItem itemModoG = new ToolStripMenuItem("Modo G (tecla G)");
        readonly ToolStripMenuItem itemAnimacoes = new ToolStripMenuItem("Desligar animações do Windows no Modo G");
        uint[] rotacoes = new uint[0];

        public Residente()
        {
            Text = Titulo;
            ShowInTaskbar = false;
            itemModoG.Click += delegate { Executar(Alternar); };
            itemAnimacoes.Click += delegate { Executar(turbo.SemAnimacoes ? ComAnimacoes : SemAnimacoes); };
            var menu = new ContextMenuStrip();
            menu.Items.Add(itemModoG);
            menu.Items.Add(itemAnimacoes);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Sair", null, delegate { Executar(Encerrar); });
            menu.Opening += delegate { Atualizar(); };
            bandeja.ContextMenuStrip = menu;
            bandeja.DoubleClick += delegate { Executar(Alternar); };

            IntPtr h = Handle; // cria a janela escondida que recebe a tecla e os pedidos
            Api.ChangeWindowMessageFilterEx(h, Mensagem, 1, IntPtr.Zero);
            Diario.Anotar("iniciado");
            if (!Api.RegisterHotKey(h, 1, SemRepetir, TeclaF17))
            {
                Diario.Anotar("a tecla G já está em uso por outro programa");
                aviso.Mostrar("A tecla G está em uso por outro programa", Color.Khaki, 4000);
            }
            try { turbo.Recuperar(); }
            catch (Exception e) { Diario.Anotar("ao iniciar: " + e.Message); }
            Atualizar();
            bandeja.Visible = true;
        }

        protected override void SetVisibleCore(bool v) { base.SetVisibleCore(false); }

        static Icon Desenhar(Color fundo)
        {
            using (var b = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(b))
            using (var pincel = new SolidBrush(fundo))
            using (var fonte = new Font("Segoe UI", 20f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var centro = new StringFormat())
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                g.FillEllipse(pincel, 0, 0, 31, 31);
                centro.Alignment = centro.LineAlignment = StringAlignment.Center;
                g.DrawString("G", fonte, Brushes.White, new RectangleF(0, 0, 32, 32), centro);
                return Icon.FromHandle(b.GetHicon());
            }
        }

        void Atualizar()
        {
            bandeja.Icon = turbo.Ativo ? iconeLigado : iconeDesligado;
            bandeja.Text = turbo.Ativo ? "Modo G LIGADO" : "Modo G desligado";
            itemModoG.Checked = turbo.Ativo;
            itemAnimacoes.Checked = turbo.SemAnimacoes;
        }

        void Executar(int pedido)
        {
            try
            {
                switch (pedido)
                {
                    case Alternar: Executar(turbo.Ativo ? Desligar : Ligar); return;
                    case Ligar:
                        turbo.Ligar();
                        aviso.Mostrar("Modo G LIGADO", Color.FromArgb(255, 110, 80), 1800);
                        break;
                    case Desligar:
                        turbo.Desligar();
                        aviso.Mostrar("Modo G desligado", Color.White, 1800);
                        break;
                    case SemAnimacoes: turbo.SemAnimacoes = true; break;
                    case ComAnimacoes: turbo.SemAnimacoes = false; break;
                    case MedirRotacao: rotacoes = turbo.Rotacoes(); break;
                    case Encerrar: Sair(); return;
                }
            }
            catch (Exception e)
            {
                Diario.Anotar("erro: " + e.Message);
                aviso.Mostrar("Modo G: " + e.Message, Color.Khaki, 5000);
            }
            Atualizar();
        }

        void Sair()
        {
            Api.UnregisterHotKey(Handle, 1);
            try { if (turbo.Ativo) turbo.Desligar(); }
            catch (Exception e) { Diario.Anotar("ao sair: " + e.Message); }
            Fila.Terminar(8000);
            bandeja.Visible = false;
            Diario.Anotar("encerrado");
            Application.Exit();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmHotkey) { Executar(Alternar); return; }
            if ((uint)m.Msg == Mensagem)
            {
                int pedido = m.WParam.ToInt32();
                int r = 1;
                if (pedido == PedirEstado) r = 1 | (turbo.Ativo ? 2 : 0) | (turbo.SemAnimacoes ? 4 : 0);
                else if (pedido == PedirRotacao1 || pedido == PedirRotacao2) r = rotacoes.Length >= pedido ? (int)rotacoes[pedido - 1] : 0;
                else BeginInvoke(new Action<int>(Executar), pedido); // responde já e trabalha depois
                m.Result = new IntPtr(r);
                return;
            }
            if (m.Msg == WmEndSession && m.WParam != IntPtr.Zero) Sair();
            if (m.Msg == WmPowerBroadcast && m.WParam.ToInt32() == 0x12)
            {
                var t = new System.Windows.Forms.Timer();
                t.Interval = 5000;
                t.Tick += delegate
                {
                    t.Dispose();
                    try { turbo.Reaplicar(); }
                    catch (Exception e) { Diario.Anotar("ao voltar da suspensão: " + e.Message); }
                };
                t.Start();
            }
            base.WndProc(ref m);
        }
    }

    // ------------------------------------------------ instalar e desinstalar
    static class Instalador
    {
        const string Tarefa = "G15 Modo G";
        static readonly string Pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "G15-ModoG");
        static readonly string Destino = Path.Combine(Pasta, "G15-ModoG.exe");

        static int Rodar(string exe, string args)
        {
            var i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, exe), args);
            i.UseShellExecute = false; i.CreateNoWindow = true;
            using (Process p = Process.Start(i)) { p.WaitForExit(); return p.ExitCode; }
        }

        static bool Esperar(bool aberto, int segundos)
        {
            for (int i = 0; i < segundos * 5; i++)
            {
                if ((Api.FindWindow(null, Residente.Titulo) != IntPtr.Zero) == aberto) return true;
                Thread.Sleep(200);
            }
            return false;
        }

        static void Fechar()
        {
            IntPtr h = Api.FindWindow(null, Residente.Titulo);
            if (h != IntPtr.Zero) Api.PostMessage(h, Residente.Mensagem, new IntPtr(Residente.Encerrar), IntPtr.Zero);
            Esperar(false, 12);
            Rodar("schtasks.exe", "/end /tn \"" + Tarefa + "\"");
            Thread.Sleep(500);
        }

        public static void Instalar()
        {
            var nb = new Notebook(); // confere o notebook antes de mexer em algo
            nb.Perfil(); nb.GameShift(); nb.Equilibrado();

            Fechar();
            Directory.CreateDirectory(Pasta);
            string origem = Assembly.GetExecutingAssembly().Location;
            if (!string.Equals(origem, Destino, StringComparison.OrdinalIgnoreCase)) File.Copy(origem, Destino, true);

            string sid = WindowsIdentity.GetCurrent().User.Value;
            string xml = @"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <RegistrationInfo><Description>Liga e desliga o Modo G do Dell G15 com a tecla G.</Description></RegistrationInfo>
  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + sid + @"</UserId></LogonTrigger></Triggers>
  <Principals><Principal id=""Author""><UserId>" + sid + @"</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>5</Priority>
  </Settings>
  <Actions Context=""Author""><Exec><Command>" + SecurityElement.Escape(Destino) + @"</Command><Arguments>--segundo-plano</Arguments></Exec></Actions>
</Task>";
            string arquivo = Path.Combine(Pasta, "tarefa.xml");
            File.WriteAllText(arquivo, xml, Encoding.Unicode);
            int r = Rodar("schtasks.exe", "/create /f /tn \"" + Tarefa + "\" /xml \"" + arquivo + "\"");
            File.Delete(arquivo);
            if (r != 0) throw new Exception("O Windows não aceitou criar a tarefa de início automático (código " + r + ").");
            Rodar("schtasks.exe", "/run /tn \"" + Tarefa + "\"");
            if (!Esperar(true, 15)) throw new Exception("O programa foi instalado, mas não abriu. Reinicie o computador.");
        }

        public static void Desinstalar()
        {
            Fechar();
            Rodar("schtasks.exe", "/delete /f /tn \"" + Tarefa + "\"");
            Memoria.Apagar();
            if (!Directory.Exists(Pasta)) return;
            // O próprio programa pode estar aberto dessa pasta: apaga logo depois que ele fechar
            var i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                "/c ping -n 3 127.0.0.1 >nul & rmdir /s /q \"" + Pasta + "\"");
            i.UseShellExecute = false; i.CreateNoWindow = true; i.WorkingDirectory = Environment.SystemDirectory;
            Process.Start(i);
        }
    }

    static class Programa
    {
        static bool Administrador()
        {
            return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
        }

        // 0 = certo, 1 = erro, 2 = a pessoa não autorizou
        static int ComoAdministrador(string args)
        {
            var i = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, args);
            i.UseShellExecute = true; i.Verb = "runas";
            try { using (Process p = Process.Start(i)) { p.WaitForExit(); return p.ExitCode; } }
            catch (Win32Exception) { return 2; }
        }

        static void Mensagem(string texto, MessageBoxIcon icone)
        {
            MessageBox.Show(texto, "G15 Modo G", MessageBoxButtons.OK, icone);
        }

        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string opcao = args.Length > 0 ? args[0] : "";
            try
            {
                if (opcao == "--segundo-plano")
                {
                    bool primeiro;
                    using (new Mutex(true, "Local\\" + Residente.Titulo, out primeiro))
                    {
                        if (!primeiro) return 0;
#if !SIMULAR
                        if (!Administrador()) return 1;
#endif
                        var residente = new Residente();
                        Application.Run();
                        GC.KeepAlive(residente);
                    }
                    return 0;
                }
                if (opcao == "--instalar" || opcao == "--desinstalar")
                {
                    if (!Administrador()) return ComoAdministrador(opcao);
                    if (opcao == "--instalar") Instalador.Instalar(); else Instalador.Desinstalar();
                    return 0;
                }
                if (MessageBox.Show("Ativar a tecla G (Modo G) neste notebook?\n\nO programa vai iniciar com o Windows. " +
                        "O Windows vai pedir permissão de administrador uma vez.", "G15 Modo G",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return 2;
                int r = ComoAdministrador("--instalar");
                if (r == 0) Mensagem("Pronto! Aperte a tecla G para ligar e desligar o Modo G.", MessageBoxIcon.Information);
                return r;
            }
            catch (Exception e)
            {
                Mensagem(e.Message, MessageBoxIcon.Warning);
                return 1;
            }
        }
    }
}
