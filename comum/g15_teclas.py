#!/usr/bin/env python3
"""
g15-teclas — mostra na tela as teclas apertadas, para gravar tutoriais (OBS etc.)
Projeto: https://github.com/gillemosai/dell-g15-keyboard-backlight-solution

Uso:
    g15-teclas            liga se estiver desligado, desliga se estiver ligado
    g15-teclas --mostrar  liga
    g15-teclas --parar    desliga
    g15-teclas --tudo     liga mostrando também o que você digita (aparecem senhas!)

Sem --tudo, só aparecem atalhos (Ctrl+C, Win+E) e teclas especiais (F5, Enter, setas).
Nada é gravado nem enviado: as teclas só existem na memória até sumirem da tela.
"""
import json
import os
import queue
import re
import subprocess
import sys
import threading
import time

WINDOWS = os.name == "nt"
TITULO = "G15-Teclas"
TEMPO_NA_TELA = 2.5   # segundos
MAXIMO = 5            # quantas teclas ou atalhos aparecem ao mesmo tempo
SUPER = "Win" if WINDOWS else "Super"

if WINDOWS:
    PASTA = os.path.join(os.environ.get("LOCALAPPDATA", os.path.expanduser("~")), "G15-Teclado")
else:
    PASTA = os.path.expanduser("~/.config/g15-teclado")
CONFIG = os.path.join(PASTA, "teclas.json")
PID = os.path.join(PASTA, "teclas.pid")
LEITOR = "/usr/local/lib/g15-teclado/g15-ler-teclas"


def aparece(mods, digitacao, tudo):
    """Letras, números e símbolos só aparecem dentro de um atalho, a não ser com "tudo"."""
    return tudo or not digitacao or any(m in mods for m in ("Ctrl", "Alt", SUPER))


# ---------- Leitura das teclas ----------
# As duas classes colocam na fila: (modificadores, nome da tecla, é digitação?, está repetindo?)

class LeitorWindows(threading.Thread):
    ESPECIAIS = {
        0x03: "Pause", 0x09: "Tab", 0x0C: "Clear", 0x0D: "Enter", 0x13: "Pause", 0x14: "Caps Lock",
        0x1B: "Esc", 0x21: "Page Up", 0x22: "Page Down", 0x23: "End", 0x24: "Home", 0x25: "←",
        0x26: "↑", 0x27: "→", 0x28: "↓", 0x2C: "Print Screen", 0x2D: "Insert", 0x2E: "Delete",
        0x5D: "Menu", 0x90: "Num Lock", 0x91: "Scroll Lock", 0xAD: "Mudo", 0xAE: "Volume −",
        0xAF: "Volume +", 0xB0: "Próxima", 0xB1: "Anterior", 0xB2: "Parar", 0xB3: "Play/Pause",
        **{0x6F + n: f"F{n}" for n in range(1, 25)},
        0x80: "Tecla G",  # a tecla G do Dell G15 chega ao Windows como F17
    }
    DIGITACAO = {0x08: "Backspace", 0x20: "Espaço"}
    MODIFICADORES = {0x10, 0x11, 0x12, 0x5B, 0x5C, 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5}

    def __init__(self, fila):
        super().__init__(daemon=True)
        self.fila = fila
        self.baixadas = {}
        self.super_sozinha = False

    def run(self):
        import ctypes
        from ctypes import wintypes as w

        class Evento(ctypes.Structure):
            _fields_ = [("vk", w.DWORD), ("scan", w.DWORD), ("flags", w.DWORD),
                        ("tempo", w.DWORD), ("extra", ctypes.c_size_t)]

        u = self.u = ctypes.WinDLL("user32", use_last_error=True)
        k = ctypes.WinDLL("kernel32")
        funcao = ctypes.WINFUNCTYPE(ctypes.c_ssize_t, ctypes.c_int, w.WPARAM, w.LPARAM)
        u.SetWindowsHookExW.argtypes = [ctypes.c_int, funcao, w.HINSTANCE, w.DWORD]
        u.SetWindowsHookExW.restype = w.HHOOK
        u.CallNextHookEx.argtypes = [w.HHOOK, ctypes.c_int, w.WPARAM, w.LPARAM]
        u.CallNextHookEx.restype = ctypes.c_ssize_t
        u.GetForegroundWindow.restype = w.HWND
        u.GetWindowThreadProcessId.argtypes = [w.HWND, ctypes.c_void_p]
        u.GetKeyboardLayout.argtypes, u.GetKeyboardLayout.restype = [w.DWORD], ctypes.c_void_p
        u.MapVirtualKeyExW.argtypes, u.MapVirtualKeyExW.restype = [w.UINT, w.UINT, ctypes.c_void_p], w.UINT
        u.GetAsyncKeyState.restype = ctypes.c_short
        k.GetModuleHandleW.argtypes, k.GetModuleHandleW.restype = [w.LPCWSTR], w.HMODULE

        def ao_teclar(codigo, mensagem, ponteiro):
            if codigo == 0:
                try:
                    vk = ctypes.cast(ponteiro, ctypes.POINTER(Evento)).contents.vk
                    self.tecla(vk, mensagem in (0x100, 0x104))
                except Exception as e:  # um erro aqui não pode atrapalhar o teclado
                    print(f"{type(e).__name__}: {e}", file=sys.stderr)
            return u.CallNextHookEx(None, codigo, mensagem, ponteiro)

        self.retorno = funcao(ao_teclar)  # guardado para o Python não descartar
        if not u.SetWindowsHookExW(13, self.retorno, k.GetModuleHandleW(None), 0):
            self.fila.put(f"O Windows não deixou ler as teclas (erro {ctypes.get_last_error()}).")
            return
        self.fila.put("pronto")
        msg = w.MSG()
        while u.GetMessageW(ctypes.byref(msg), None, 0, 0) > 0:
            pass

    def modificadores(self):
        # Pergunta ao Windows em vez de anotar: ao bloquear a tela, o "soltar" da tecla se perde.
        def baixa(*vks):
            return any(self.u.GetAsyncKeyState(vk) & 0x8000 for vk in vks)
        altgr = baixa(0xA5) and baixa(0xA2)  # no ABNT2, AltGr chega como Ctrl + Alt direito
        mods = []
        if baixa(0xA3) or (baixa(0xA2) and not altgr):
            mods.append("Ctrl")
        if baixa(0xA4) or (baixa(0xA5) and not altgr):
            mods.append("Alt")
        if altgr:
            mods.append("AltGr")
        if baixa(0xA0, 0xA1):
            mods.append("Shift")
        if baixa(0x5B, 0x5C):
            mods.append(SUPER)
        return tuple(mods)

    def tecla(self, vk, desceu):
        if vk in (0x5B, 0x5C):
            if desceu:
                self.super_sozinha = True
            elif self.super_sozinha:
                self.super_sozinha = False
                self.fila.put(((), SUPER, False, False))
            return
        if vk in self.MODIFICADORES:
            return
        if not desceu:
            self.baixadas.pop(vk, None)
            return
        self.super_sozinha = False
        agora = time.monotonic()
        repetindo = agora - self.baixadas.get(vk, -9) < 1
        self.baixadas[vk] = agora
        nome, digitacao = self.nome(vk)
        if nome:
            self.fila.put((self.modificadores(), nome, digitacao, repetindo))

    def nome(self, vk):
        if vk in self.ESPECIAIS:
            return self.ESPECIAIS[vk], False
        if vk in self.DIGITACAO:
            return self.DIGITACAO[vk], True
        # Pega a letra no idioma de teclado da janela que está em uso (ABNT2, inglês...)
        layout = self.u.GetKeyboardLayout(self.u.GetWindowThreadProcessId(self.u.GetForegroundWindow(), None))
        letra = self.u.MapVirtualKeyExW(vk, 2, layout) & 0xFFFF
        return (chr(letra).upper(), True) if letra > 32 else (None, False)


class LeitorLinux(threading.Thread):
    """Recebe os códigos do g15-ler-teclas, que roda como administrador (o Wayland não
    deixa um programa comum ver as teclas dos outros)."""
    ESPECIAIS = {
        1: "Esc", 15: "Tab", 28: "Enter", 58: "Caps Lock", 69: "Num Lock", 70: "Scroll Lock",
        96: "Enter", 99: "Print Screen", 102: "Home", 103: "↑", 104: "Page Up", 105: "←", 106: "→",
        107: "End", 108: "↓", 109: "Page Down", 110: "Insert", 111: "Delete", 113: "Mudo",
        114: "Volume −", 115: "Volume +", 119: "Pause", 127: "Menu", 163: "Próxima",
        164: "Play/Pause", 165: "Anterior", 166: "Parar", 149: "Tecla G", 87: "F11", 88: "F12",
        **{58 + n: f"F{n}" for n in range(1, 11)},
    }
    DIGITACAO = {14: "Backspace", 57: "Espaço", 55: "*", 74: "-", 78: "+", 83: ".", 98: "/", 121: ".",
                 **dict(zip((82, 79, 80, 81, 75, 76, 77, 71, 72, 73), "0123456789"))}
    MODIFICADORES = {29: "Ctrl", 97: "Ctrl", 56: "Alt", 100: "AltGr", 42: "Shift", 54: "Shift",
                     125: SUPER, 126: SUPER}
    ORDEM = ("Ctrl", "Alt", "AltGr", "Shift", SUPER)
    # Usado só se a biblioteca xkbcommon não estiver disponível (teclado em inglês)
    RESERVA = {**dict(zip(range(2, 14), "1234567890-=")), **dict(zip(range(16, 28), "QWERTYUIOP[]")),
               **dict(zip(range(30, 42), "ASDFGHJKL;'`")), **dict(zip(range(43, 54), "\\ZXCVBNM,./")),
               86: "\\", 89: "/"}
    ACENTOS = {0xFE50: "`", 0xFE51: "´", 0xFE52: "^", 0xFE53: "~", 0xFE57: "¨", 0xFE5B: "¸"}

    def __init__(self, fila, comando=None):
        super().__init__(daemon=True)
        self.fila = fila
        self.comando = comando or ["pkexec", LEITOR]
        self.baixados = set()
        self.super_sozinha = False
        self.processo = None
        self.xkb = None

    def run(self):
        try:
            self.abrir_xkb(*layout_linux())
        except (OSError, AttributeError) as e:
            print(f"Sem xkbcommon, usando o teclado em inglês: {e}", file=sys.stderr)
        try:
            self.processo = subprocess.Popen(self.comando, stdin=subprocess.PIPE, stdout=subprocess.PIPE, text=True)
        except OSError as e:
            self.fila.put(f"Não foi possível abrir o leitor de teclas: {e}")
            return
        for linha in self.processo.stdout:
            if linha.strip() == "pronto":
                self.fila.put("pronto")
                continue
            codigo, valor = linha.split()
            self.tecla(int(codigo), int(valor))
        r = self.processo.wait()
        self.fila.put("O leitor de teclas foi fechado." if r not in (126, 127) else
                      "Sem a senha de administrador não é possível mostrar as teclas.")

    def fechar(self):
        # O leitor roda como administrador, então não dá para encerrá-lo daqui:
        # ele sai sozinho quando a entrada dele é fechada.
        if self.processo:
            self.processo.stdin.close()

    def tecla(self, codigo, valor):  # valor: 0 = soltou, 1 = apertou, 2 = repetindo
        if codigo in self.MODIFICADORES:
            nome = self.MODIFICADORES[codigo]
            if valor:
                self.baixados.add(codigo)
                self.super_sozinha = nome == SUPER
            else:
                self.baixados.discard(codigo)
                if nome == SUPER and self.super_sozinha:
                    self.super_sozinha = False
                    self.fila.put(((), SUPER, False, False))
            return
        if not valor:
            return
        self.super_sozinha = False
        ativos = {self.MODIFICADORES[c] for c in self.baixados}
        mods = tuple(m for m in self.ORDEM if m in ativos)
        nome, digitacao = self.nome(codigo)
        if nome:
            self.fila.put((mods, nome, digitacao, valor == 2))

    def nome(self, codigo):
        if codigo in self.ESPECIAIS:
            return self.ESPECIAIS[codigo], False
        if codigo in self.DIGITACAO:
            return self.DIGITACAO[codigo], True
        if self.xkb:
            simbolo = self.xkb.xkb_state_key_get_one_sym(self.estado_xkb, codigo + 8)
            letra = self.ACENTOS.get(simbolo) or chr(self.xkb.xkb_keysym_to_utf32(simbolo))
            return (letra.upper(), True) if letra > " " else (None, False)
        return self.RESERVA.get(codigo), True

    def abrir_xkb(self, layout, variante):
        import ctypes
        from ctypes import c_char_p, c_int, c_uint32, c_void_p

        class Nomes(ctypes.Structure):
            _fields_ = [(n, c_char_p) for n in ("rules", "model", "layout", "variant", "options")]

        x = ctypes.CDLL("libxkbcommon.so.0")
        x.xkb_context_new.argtypes, x.xkb_context_new.restype = [c_int], c_void_p
        x.xkb_keymap_new_from_names.argtypes = [c_void_p, ctypes.POINTER(Nomes), c_int]
        x.xkb_keymap_new_from_names.restype = c_void_p
        x.xkb_state_new.argtypes, x.xkb_state_new.restype = [c_void_p], c_void_p
        x.xkb_state_key_get_one_sym.argtypes = [c_void_p, c_uint32]
        x.xkb_state_key_get_one_sym.restype = c_uint32
        x.xkb_keysym_to_utf32.argtypes, x.xkb_keysym_to_utf32.restype = [c_uint32], c_uint32
        nomes = Nomes(None, None, layout.encode(), variante.encode(), None)
        mapa = x.xkb_keymap_new_from_names(x.xkb_context_new(0), ctypes.byref(nomes), 0)
        if not mapa:
            raise OSError(f"teclado {layout}({variante}) não encontrado")
        self.estado_xkb = x.xkb_state_new(mapa)
        self.xkb = x


def layout_linux():
    """Idioma do teclado em uso: (layout, variante). Ex.: ("br", "")."""
    def rodar(*cmd):
        try:
            return subprocess.run(cmd, capture_output=True, text=True, timeout=5).stdout
        except (OSError, subprocess.TimeoutExpired):
            return ""
    if "GNOME" in os.environ.get("XDG_CURRENT_DESKTOP", ""):
        for chave in ("mru-sources", "sources"):
            achado = re.search(r"\('xkb', '([^'+]+)\+?([^']*)'\)",
                               rodar("gsettings", "get", "org.gnome.desktop.input-sources", chave))
            if achado:
                return achado.group(1), achado.group(2)
    saida = rodar("localectl", "status")
    layout = re.search(r"X11 Layout: *([^\s,]+)", saida)
    variante = re.search(r"X11 Variant: *([^\s,]+)", saida)
    return layout.group(1) if layout else "br", variante.group(1) if variante else ""


# ---------- Quadro na tela ----------

class Quadro:
    FUNDO, TECLA, TEXTO, APAGADO, ALERTA = "#15171c", "#2b2f38", "#ffffff", "#9aa0ab", "#ff6b57"
    TRANSPARENTE = "#010203"

    def __init__(self, tudo=False, leitor=None):
        import tkinter as tk
        from tkinter import font

        if WINDOWS:
            import ctypes
            ctypes.windll.user32.SetProcessDPIAware()
        self.itens = []  # [modificadores, nome, vezes, momento]
        self.fila = queue.Queue()
        self.raiz = r = tk.Tk(className="g15-teclas")
        r.withdraw()
        r.title(TITULO)
        r.overrideredirect(True)
        r.attributes("-topmost", True)
        fundo = self.TRANSPARENTE if WINDOWS else self.FUNDO
        if WINDOWS:
            r.attributes("-transparentcolor", fundo)
        self.tela = tk.Canvas(r, bg=fundo, highlightthickness=0, cursor="fleur")
        self.tela.pack()
        familia = "Segoe UI" if WINDOWS else "sans"
        self.fonte = font.Font(root=r, family=familia, size=20, weight="bold")
        self.miuda = font.Font(root=r, family=familia, size=9)
        self.tudo = tk.BooleanVar(r, value=tudo)
        self.menu = tk.Menu(r, tearoff=0)
        self.menu.add_checkbutton(label="Mostrar tudo o que eu digito (aparecem senhas!)",
                                  variable=self.tudo, command=self.desenhar)
        self.menu.add_command(label="Voltar para o meio da tela", command=self.centralizar)
        self.menu.add_separator()
        self.menu.add_command(label="Parar de mostrar as teclas", command=self.fechar)
        r.bind("<ButtonPress-1>", self.pegar)
        r.bind("<B1-Motion>", self.arrastar)
        r.bind("<ButtonRelease-1>", lambda e: self.guardar_posicao())
        r.bind("<Button-3>", lambda e: self.menu.tk_popup(e.x_root, e.y_root))
        r.protocol("WM_DELETE_WINDOW", self.fechar)
        self.x, self.y = self.posicao_inicial()
        self.leitor = leitor(self.fila) if leitor else (LeitorWindows if WINDOWS else LeitorLinux)(self.fila)
        self.leitor.start()
        r.after(30, self.atualizar)

    # x e y são o meio da borda de baixo do quadro, que cresce para cima e para os lados
    def centro(self):
        return self.raiz.winfo_screenwidth() // 2, int(self.raiz.winfo_screenheight() * 0.9)

    def posicao_inicial(self):
        try:
            with open(CONFIG, encoding="utf-8") as f:
                c = json.load(f)
            x, y = int(c["x"]), int(c["y"])
        except (OSError, ValueError, KeyError, TypeError):
            return self.centro()
        if WINDOWS:  # o monitor onde o quadro ficava pode ter sido desligado
            import ctypes
            from ctypes import wintypes as w
            f = ctypes.windll.user32.MonitorFromPoint
            f.argtypes, f.restype = [w.POINT, w.DWORD], ctypes.c_void_p
            visivel = bool(f(w.POINT(x, y - 10), 0))
        else:
            visivel = 0 <= x <= self.raiz.winfo_screenwidth() and 0 < y <= self.raiz.winfo_screenheight()
        return (x, y) if visivel else self.centro()

    def guardar_posicao(self):
        try:
            os.makedirs(PASTA, exist_ok=True)
            with open(CONFIG, "w", encoding="utf-8") as f:
                json.dump({"x": self.x, "y": self.y}, f)
        except OSError as e:
            print(f"Posição não guardada: {e}", file=sys.stderr)

    def centralizar(self):
        self.x, self.y = self.centro()
        self.guardar_posicao()
        self.desenhar()

    def pegar(self, e):
        self.pego = (e.x_root - self.x, e.y_root - self.y)

    def arrastar(self, e):
        self.x, self.y = e.x_root - self.pego[0], e.y_root - self.pego[1]
        self.posicionar()

    def posicionar(self):
        largura, altura = int(self.tela["width"]), int(self.tela["height"])
        self.raiz.geometry(f"{largura}x{altura}+{self.x - largura // 2}+{self.y - altura}")

    def atualizar(self):
        mudou = False
        while True:
            try:
                evento = self.fila.get_nowait()
            except queue.Empty:
                break
            if evento == "pronto":
                self.aparecer()
            elif isinstance(evento, str):
                self.erro(evento)
                return
            else:
                mudou = self.receber(*evento) or mudou
        limite = time.monotonic() - TEMPO_NA_TELA
        restantes = [i for i in self.itens if i[3] > limite]
        if mudou or len(restantes) != len(self.itens):
            self.itens = restantes
            self.desenhar()
        self.raiz.after(30, self.atualizar)

    def receber(self, mods, nome, digitacao, repetindo):
        if not aparece(mods, digitacao, self.tudo.get()):
            return False
        agora = time.monotonic()
        ultimo = self.itens[-1] if self.itens else None
        if ultimo and ultimo[:2] == [mods, nome]:
            ultimo[2] += not repetindo  # segurar a tecla não conta como apertar de novo
            ultimo[3] = agora
        else:
            self.itens = (self.itens + [[mods, nome, 1, agora]])[-MAXIMO:]
        return True

    def aparecer(self):
        self.desenhar()
        self.raiz.deiconify()
        if WINDOWS:
            # Não rouba o foco ao clicar e continua visível na lista de janelas do OBS
            import ctypes
            u = ctypes.windll.user32
            u.GetParent.restype = ctypes.c_void_p
            h = ctypes.c_void_p(u.GetParent(self.raiz.winfo_id()) or self.raiz.winfo_id())
            estilo = u.GetWindowLongW(h, -20)
            u.SetWindowLongW(h, -20, (estilo | 0x08000000) & ~0x80)

    def caixa(self, x1, y1, x2, y2, raio, cor):
        p = (x1 + raio, y1, x2 - raio, y1, x2, y1, x2, y1 + raio, x2, y2 - raio, x2, y2,
             x2 - raio, y2, x1 + raio, y2, x1, y2, x1, y2 - raio, x1, y1 + raio, x1, y1)
        self.tela.create_polygon(p, smooth=True, fill=cor, outline="")

    def desenhar(self):
        t = self.tela
        t.delete("all")
        if not self.itens:
            # Marca discreta: mostra que está ligado e serve para arrastar e abrir o menu
            texto, cor = ("● mostrando tudo", self.ALERTA) if self.tudo.get() else ("● teclas", self.APAGADO)
            largura = self.miuda.measure(texto) + 20
            altura = self.miuda.metrics("linespace") + 10
            self.caixa(0, 0, largura, altura, altura // 2, self.FUNDO)
            t.create_text(largura // 2, altura // 2, text=texto, fill=cor, font=self.miuda)
        else:
            m = self.fonte.metrics("linespace")
            folga, alto = m // 3, m + m // 3
            pecas, x = [], folga
            for n, (mods, nome, vezes, _) in enumerate(self.itens):
                if n:
                    x += folga * 2
                for i, tecla in enumerate((*mods, nome)):
                    if i:
                        pecas.append(("+", x, self.fonte.measure("+")))
                        x += pecas[-1][2] + folga // 2
                    w = max(alto, self.fonte.measure(tecla) + folga * 2)
                    pecas.append((tecla, x, w, True))
                    x += w + folga // 2
                if vezes > 1:
                    pecas.append((f"×{vezes}", x, self.fonte.measure(f"×{vezes}")))
                    x += pecas[-1][2] + folga // 2
            largura, altura = x + folga - folga // 2, alto + folga * 2
            self.caixa(0, 0, largura, altura, folga * 2, self.FUNDO)
            for texto, px, w, *tecla in pecas:
                if tecla:
                    self.caixa(px, folga, px + w, folga + alto, folga, self.TECLA)
                t.create_text(px + w // 2, altura // 2, text=texto, font=self.fonte,
                              fill=self.TEXTO if tecla else self.APAGADO)
        t.config(width=largura, height=altura)
        self.posicionar()
        self.raiz.attributes("-topmost", True)
        self.raiz.lift()

    def erro(self, texto):
        from tkinter import messagebox
        print(texto, file=sys.stderr)
        messagebox.showerror("Teclas na tela", texto)
        self.fechar()

    def fechar(self):
        if hasattr(self.leitor, "fechar"):
            self.leitor.fechar()
        self.raiz.destroy()


# ---------- Ligar e desligar ----------

def _janela_aberta():
    import ctypes
    from ctypes import wintypes as w
    f = ctypes.windll.user32.FindWindowW
    f.argtypes, f.restype = [w.LPCWSTR, w.LPCWSTR], w.HWND
    return f(None, TITULO)


def _pid_aberto():
    try:
        with open(PID, encoding="ascii") as f:
            pid = int(f.read())
        with open(f"/proc/{pid}/cmdline", "rb") as f:
            return pid if b"g15-teclas" in f.read() else None
    except (OSError, ValueError):
        return None


def aberto():
    return bool(_janela_aberta() if WINDOWS else _pid_aberto())


def parar():
    if WINDOWS:
        import ctypes
        from ctypes import wintypes as w
        f = ctypes.windll.user32.PostMessageW
        f.argtypes = [w.HWND, w.UINT, w.WPARAM, w.LPARAM]
        janela = _janela_aberta()
        if janela:
            f(janela, 0x10, 0, 0)  # WM_CLOSE
    else:
        import signal
        pid = _pid_aberto()
        if pid:
            os.kill(pid, signal.SIGTERM)


def mostrar(tudo=False):
    """Mostra o quadro e só volta quando ele for fechado."""
    if aberto():
        return
    try:
        quadro = Quadro(tudo)
    except ImportError:
        sys.exit("Falta o tkinter. Instale o pacote python3-tk (no Fedora, python3-tkinter; no Arch, tk).")
    if not WINDOWS:
        import signal
        os.makedirs(PASTA, exist_ok=True)
        with open(PID, "w", encoding="ascii") as f:
            f.write(str(os.getpid()))
        signal.signal(signal.SIGTERM, lambda *_: quadro.fechar())
    quadro.raiz.mainloop()


def main(args):
    acao = args[0] if args else "--alternar"
    if acao == "--alternar":
        acao = "--parar" if aberto() else "--mostrar"
    if acao in ("--mostrar", "--tudo"):
        mostrar(tudo=acao == "--tudo")
    elif acao == "--parar":
        parar()
    else:
        print(__doc__.strip())
        sys.exit(0 if acao in ("--ajuda", "-h", "--help") else 1)


if __name__ == "__main__":
    main(sys.argv[1:])
