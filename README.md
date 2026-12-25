<div align="center">

# ⌨️ dell-g15-keyboard-backlight-solution

**A luz do teclado do seu Dell G15 apagou — no Windows ou no Linux? Este projeto acende de volta e deixa você escolher a cor com um clique. E a tecla G volta a ligar o Modo G.**

[![Licença: MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-blue.svg)](LICENSE)
[![Windows](https://img.shields.io/badge/Windows-11-0078D4?logo=windows&logoColor=white)](#-windows)
[![Linux](https://img.shields.io/badge/Linux-FCC624?logo=linux&logoColor=black)](#-linux)
[![Dell G15](https://img.shields.io/badge/Dell-G15-007DB8?logo=dell&logoColor=white)](#-compatibilidade)
[![Python](https://img.shields.io/badge/Python-3-3776AB?logo=python&logoColor=white)](#-créditos)
[![PRs bem-vindos](https://img.shields.io/badge/PRs-bem--vindos-brightgreen.svg)](#-como-contribuir)
[![Stars](https://img.shields.io/github/stars/gillemosai/dell-g15-keyboard-backlight-solution?style=social)](https://github.com/gillemosai/dell-g15-keyboard-backlight-solution/stargazers)
[![Último commit](https://img.shields.io/github/last-commit/gillemosai/dell-g15-keyboard-backlight-solution)](https://github.com/gillemosai/dell-g15-keyboard-backlight-solution/commits)

[Windows](#-windows) · [Linux](#-linux) · [Compatibilidade](#-compatibilidade) · [Problemas](#-solução-de-problemas) · [English](#-english)

© 2026 **Gil Lemos** · [gillemosai.com](https://gillemosai.com)

<img src="docs/demo.gif" alt="Teclado do Dell G15 passando de apagado para vermelho e azul" width="720">

</div>

---

## 🤔 O problema

Muitos Dell G15 vêm com teclado RGB controlado por um chip da Alienware (`187c:0550`). Quem cuida dele é o Alienware Command Center (AWCC) — e é comum a luz **apagar depois de uma atualização do AWCC**, obrigando a desinstalar e reinstalar tudo. No Linux não existe nada equivalente instalado por padrão: o teclado fica apagado, a tecla **Fn + F10** não resolve e a luz pode sumir de novo depois de suspender o notebook.

Este projeto fala **direto com o chip do teclado**, sem depender do AWCC. A cor fica gravada no próprio teclado, então você escolhe uma vez e ela continua depois de reiniciar.

## 🪟 Windows

Testado no **Dell G15 5511** com **Windows 11**.

### Opção 1: programa pronto (sem instalar nada)

**1.** Baixe o **[G15-Teclado.exe](https://github.com/gillemosai/dell-g15-keyboard-backlight-solution/releases/latest/download/G15-Teclado.exe)** (ou veja todas as versões em [Releases](https://github.com/gillemosai/dell-g15-keyboard-backlight-solution/releases/latest)).

**2.** **Feche o Alienware Command Center** e dê dois cliques no arquivo. Escolha a cor — em alguns segundos a luz acende.

> ⚠️ **O Windows pode mostrar o aviso "O Windows protegeu seu PC" (SmartScreen).** Isso acontece com qualquer programa pequeno e sem assinatura digital paga, e **não significa que o arquivo é perigoso**. Para abrir, clique em **Mais informações** e depois em **Executar assim mesmo**. O código-fonte está neste repositório e o `.exe` é gerado automaticamente pelo [GitHub Actions](.github/workflows/build-windows.yml), então você pode conferir tudo.

### Opção 2: com Python (cria um atalho na Área de Trabalho)

**1.** Baixe este repositório (botão **Code > Download ZIP**) e extraia a pasta.

**2.** Abra a pasta `windows` e dê dois cliques em **`instalar.bat`**. Ele instala a biblioteca necessária (`hidapi`), cria o atalho **Cor do Teclado** na Área de Trabalho e pergunta se você quer ativar a tecla G.

> Precisa do [Python 3](https://www.python.org/downloads/) instalado (marque **Add Python to PATH** na instalação). Se não tiver, o `instalar.bat` avisa e abre a página de download.

**3.** **Feche o Alienware Command Center** e abra o atalho **Cor do Teclado**.

**Pelo terminal** (PowerShell, dentro da pasta `windows`):

| Comando | O que faz |
|---|---|
| `python g15_teclado_windows.py` | Abre a janela de cores |
| `python g15_teclado_windows.py --cor 0x00AAFF` | Aplica uma cor (formato `0xRRGGBB`) |
| `python g15_teclado_windows.py --acender` | Liga em branco |
| `python g15_teclado_windows.py --desligar` | Apaga a luz |
| `python g15_teclado_windows.py --modo-g alternar` | Liga ou desliga o Modo G (também: `ligar`, `desligar`, `status`) |
| `python g15_teclado_windows.py --teclas alternar` | Liga ou desliga as teclas na tela (também: `mostrar`, `tudo`, `parar`) |
| `python g15_teclado_windows.py --diagnostico` | Testa a comunicação e mostra informações para relatar problemas |

Para remover o atalho e a tecla G, use `desinstalar.bat`.

> **Se o AWCC atualizar e a luz apagar de novo,** é só abrir o atalho e escolher a cor outra vez.

### 🚀 Modo G no Windows (tecla G)

Faz a tecla **G** (F9, sem Fn) funcionar **sem o Alienware Command Center**. Abra **Cor do Teclado**, clique em **Ativar a tecla G** e autorize no aviso do Windows. É só uma vez: depois ele inicia com o Windows, com um ícone "G" perto do relógio.

Ao apertar a tecla G (ou o botão na janela):

- 🌀 **Liga o Modo G do notebook:** as ventoinhas aceleram. No G15 5511, foram de cerca de 2.100/2.400 para 4.400/4.700 RPM
- ⚡ **Põe a energia do Windows em "Melhor desempenho"**, quando está na tomada
- 🎞️ **Desliga animações e transparência**, só se você marcar essa opção

Aperte de novo e tudo volta como estava antes.

> **O que esperar:** o ganho certo é de **refrigeração**. Num teste só de processador (i7-11800H, 55 segundos com todos os núcleos ocupados), a velocidade ficou praticamente igual com e sem o Modo G, com diferença de cerca de 2%. Em jogos, com processador e placa de vídeo esquentando juntos, ainda não medimos.

> **Como funciona:** o Windows só libera os comandos do Modo G para administradores. Por isso um programa pequeno ([código](windows/G15-ModoG.cs)) fica em `Arquivos de Programas` e roda em segundo plano. Ele recebe só a tecla G e não lê mais nada do teclado. Para remover, clique em **Desativar a tecla G** na janela.

> O botão aparece no `.exe` a partir da versão **1.1.0**. Se a sua versão for anterior, use a Opção 2.

### 🎬 Teclas na tela (para gravar tutoriais)

Mostra na tela os atalhos que você aperta, como **Ctrl + C** ou **Ctrl + Shift + Esc**, para aparecerem na gravação do OBS. Abra **Cor do Teclado** e clique em **Mostrar as teclas**. Para desligar, clique em **Parar de mostrar**.

- 🔒 **Senhas não aparecem:** por padrão só entram atalhos e teclas especiais (F5, Enter, setas). O que você digita fica de fora
- ⌨️ **Quer mostrar tudo?** Clique com o botão direito no quadro e marque a opção. Uma marca vermelha avisa que está ligado, e ela sempre volta desmarcada
- 🖱️ **Arraste** o quadro para onde quiser: ele lembra o lugar
- 👀 **Sempre dá para ver que está ligado:** sem teclas, fica uma marca pequena "● teclas"

**No OBS,** use a fonte **Captura de tela**, que grava o quadro junto com o resto.

> As teclas não são gravadas nem enviadas a lugar nenhum: existem só na memória, até sumirem da tela ([código](comum/g15_teclas.py)). O quadro não mostra teclas apertadas em programas abertos como administrador.

> O botão aparece no `.exe` a partir da versão **1.2.0**.

## 🐧 Linux

Um instalador que **identifica sozinho** o seu notebook, o sistema e o tipo de luz do teclado, e configura tudo:

- 🔍 **Detecta** o modelo, a distribuição Linux, o gerenciador de pacotes e o controlador de luz
- 🎨 **Atalho "Cor do Teclado"** no menu: abre uma janela com 10 cores prontas + seletor de qualquer cor
- 💾 **Lembra a última cor** e aplica automaticamente ao entrar no sistema
- 😴 **Reaplica a cor ao voltar da suspensão** — a causa mais comum do "apagou de novo"
- 🔐 **Sem senha a cada uso**: cria uma regra de permissão só para o controlador do teclado
- 🚀 **Tecla G (Modo G)**: F9 ou Fn+F9 liga e desliga o desempenho máximo, em sincronia com o menu do sistema
- 🎬 **Teclas na tela**, para gravar tutoriais
- 🩺 **Diagnóstico** com um comando, para relatar problemas
- 🧹 **Desinstalador** que remove tudo o que foi criado

### Instalação

Abra o terminal e rode:

```bash
git clone https://github.com/gillemosai/dell-g15-keyboard-backlight-solution
cd dell-g15-keyboard-backlight-solution
bash install.sh
```

> Rode **sem** `sudo`. O instalador pede a senha só nos passos que precisam.

O instalador mostra o que encontrou e o que vai fazer antes de começar. Exemplo de saída:

```
==> Identificando o notebook
    ✔ Dell Inc. Dell G15 5511
==> Identificando o sistema
    ✔ Zorin OS 17 · kernel 6.8.0 · GNOME
    ✔ Gerenciador de pacotes: apt
==> Procurando o controlador de luz do teclado
    ✔ Teclado RGB com controlador Alienware 187c:0550 (suportado)
```

### Como usar

**Pelo menu:** procure **Cor do Teclado**, escolha a cor e clique em OK.

**Pelo terminal:**

| Comando | O que faz |
|---|---|
| `g15-teclado` | Abre a janela de cores |
| `g15-teclado --cor 0x00AAFF` | Aplica uma cor (formato `0xRRGGBB`) |
| `g15-teclado --auto` | Reaplica a última cor |
| `g15-teclado --desligar` | Apaga a luz |
| `g15-teclado --diagnostico` | Mostra informações para relatar problemas |

Cores prontas: azul, azul claro, ciano, roxo, rosa, vermelho, laranja, amarelo, verde, branco e "desligar luz".

### 🚀 Modo G no Linux (tecla G)

A partir do **kernel 6.13**, o driver `alienware-wmi` já aciona o Modo G do notebook quando o perfil **Alto desempenho** é escolhido. O que faltava era a tecla — e é isso que este projeto configura.

Aperte a tecla **G** para ligar e aperte de novo para voltar ao perfil anterior. É o mesmo perfil do menu do sistema: mudar em um lugar muda no outro.

| Comando | O que faz |
|---|---|
| `g15-modo-g` | Liga ou desliga (o mesmo que a tecla G) |
| `g15-modo-g --ligar` | Liga o Modo G |
| `g15-modo-g --desligar` | Volta ao perfil anterior |
| `g15-modo-g --status` | Mostra o perfil, o suporte do kernel e a rotação das ventoinhas |

- **Kernel anterior ao 6.13:** a tecla liga só o alto desempenho do sistema, sem o Modo G do notebook. Veja a sua versão com `uname -r`.
- **GNOME e Zorin OS:** a tecla é configurada sozinha. **KDE e outros:** associe a tecla G ao comando `~/.local/bin/g15-modo-g` nas configurações de atalhos.
- O Modo G aumenta o barulho das ventoinhas, a temperatura e o consumo. Use de preferência na tomada.

> 🧪 **Recurso novo no Linux, ainda sem teste no notebook.** O G15 5511 está na lista do driver do kernel, mas [conte como foi](https://github.com/gillemosai/dell-g15-keyboard-backlight-solution/issues) no seu, com a saída de `g15-modo-g --status`.

### 🎬 Teclas na tela no Linux

Abra **Teclas na Tela** no menu (ou rode `g15-teclas`) para ligar, e abra de novo para desligar. Funciona como no [Windows](#-teclas-na-tela-para-gravar-tutoriais), inclusive sem mostrar o que você digita.

Ele **pede a senha cada vez que você liga**. É de propósito: no Linux, liberar o teclado sem senha deixaria qualquer programa ler o que você digita. O [leitor](bin/g15-ler-teclas) só roda enquanto o quadro está na tela.

> 🧪 **Recurso novo no Linux, ainda sem teste no notebook.** Se não funcionar, [abra uma issue](https://github.com/gillemosai/dell-g15-keyboard-backlight-solution/issues/new?template=relatar-problema.md).

### Desinstalar

```bash
bash uninstall.sh
```

> **Observação (Windows e Linux):** o controlador deixa a luz com metade do brilho quando o notebook está na bateria e pisca em vermelho com bateria baixa. É o comportamento padrão dele.

## 💻 Compatibilidade

| Modelo / controlador | Situação |
|---|---|
| Dell G15 **5511** — RGB `187c:0550` | ✅ Testado no **Linux** (Zorin OS) e no **Windows 11** |
| Outros G15 com RGB `187c:0550` (ex.: 5525) | 🟡 Deve funcionar — usa o mesmo controlador. Conte como foi! |
| G15 com luz **branca** (`dell::kbd_backlight`, sem RGB) | 🟡 Linux: suportado (liga/desliga no brilho máximo). Windows: não suportado |
| G15 **5530** e mais novos — `187c:0551` | ❌ Ainda não suportado (outro protocolo). Alternativa no Linux: AWCC (`awcc-git` no AUR) |

**Distribuições (Linux):** Ubuntu, Zorin OS, Linux Mint, Pop!_OS, Debian (apt) · Fedora (dnf) · Arch, Manjaro (pacman) · openSUSE (zypper).

**Ambientes gráficos (Linux):** GNOME/Zorin (janela via `zenity`) · KDE Plasma (janela via `kdialog`) · sem interface gráfica (menu no terminal).

> A placa de vídeo (NVIDIA, AMD ou Intel) **não interfere** na luz do teclado. O instalador do Linux mostra qual é a sua só para ajudar no diagnóstico.

**Modo G:** testado no G15 5511 com Windows 11. No Linux, precisa do kernel 6.13 ou mais novo e ainda não foi testado. Outros Dell da linha G podem funcionar.

Não sabe qual controlador você tem? No Linux, rode `lsusb | grep 187c`. No Windows, rode `python g15_teclado_windows.py --diagnostico`: se aparecer `pid=0550`, é este.

## 🩺 Solução de problemas

### Windows

<details>
<summary><b>"Falta a biblioteca" ao abrir o app</b></summary>

Rode `python -m pip install hidapi` (use `python -m pip`, para instalar no mesmo Python que roda o app) e abra o app de novo.
</details>

<details>
<summary><b>"Não consegui abrir o teclado"</b></summary>

Feche o Alienware Command Center. Se continuar, encerre também os serviços Alienware/AWCC em `services.msc` e tente de novo.
</details>

<details>
<summary><b>Não dá erro, mas a luz não acende</b></summary>

Rode `python g15_teclado_windows.py --diagnostico`. O script testa os métodos de comunicação e escolhe sozinho o que o teclado responder (no G15 5511 é o método 2). Se nenhum responder, teste cada um à mão, por exemplo `python g15_teclado_windows.py --metodo 1 --acender`, e [abra uma issue](https://github.com/gillemosai/dell-g15-keyboard-backlight-solution/issues/new?template=relatar-problema.md) com o resultado do diagnóstico.
</details>

<details>
<summary><b>"python" não é reconhecido</b></summary>

O Python não está instalado ou não está no PATH. Reinstale marcando **Add Python to PATH**.
</details>

<details>
<summary><b>A tecla G não faz nada</b></summary>

Confira se o ícone "G" aparece perto do relógio. Se não aparecer, abra **Cor do Teclado** e clique em **Ativar a tecla G**. Se aparecer o aviso de que a tecla está em uso, feche o Alienware Command Center. O registro fica em `C:\Program Files\G15-ModoG\G15-ModoG.log`: inclua ele na [issue](https://github.com/gillemosai/dell-g15-keyboard-backlight-solution/issues/new?template=relatar-problema.md).
</details>

### Linux

<details>
<summary><b>O teclado não acendeu depois da instalação</b></summary>

Reinicie o computador (para a regra de permissão valer) e abra **Cor do Teclado**. Se ainda não funcionar, rode `g15-teclado --diagnostico` e [abra uma issue](https://github.com/gillemosai/dell-g15-keyboard-backlight-solution/issues/new?template=relatar-problema.md) com o resultado.
</details>

<details>
<summary><b>O atalho da Área de Trabalho não abre</b></summary>

Clique com o botão direito no ícone e escolha **Permitir execução** (ou **Confiar e executar**). Isso só é necessário na primeira vez.
</details>

<details>
<summary><b>Pede senha toda vez que troco a cor</b></summary>

A regra de permissão ainda não foi carregada. Reinicie o computador. Se persistir, confira se o arquivo `/etc/udev/rules.d/60-g15-teclado.rules` existe.
</details>

<details>
<summary><b>Aparece "Este projeto é para o Dell G15"</b></summary>

O instalador não reconheceu o modelo. Se o seu notebook tem o controlador `187c:0550` (confira com `lsusb`), rode `bash install.sh --forcar`.
</details>

<details>
<summary><b>A tecla G não faz nada</b></summary>

1. Rode `g15-modo-g` no terminal. Se o perfil mudar, o problema é só a tecla: reinicie o computador e tente **F9** e **Fn+F9**.
2. Rode `g15-modo-g --status` para ver se o kernel tem suporte e se o serviço de perfis está ativo.
3. Se continuar, abra uma issue com o resultado de `g15-teclado --diagnostico`.
</details>

## 🤝 Como contribuir

Toda ajuda é bem-vinda, principalmente **relatos de outros modelos**:

1. Instale e teste no seu G15 (Windows ou Linux)
2. Rode o diagnóstico (`g15-teclado --diagnostico` no Linux, `python g15_teclado_windows.py --diagnostico` no Windows)
3. [Abra uma issue](https://github.com/gillemosai/dell-g15-keyboard-backlight-solution/issues) dizendo se funcionou ou não

Pull requests com suporte a novos modelos, distribuições ou traduções também são bem-vindos.

## 🙏 Créditos

**Linux:** a comunicação com o chip do teclado é feita pelo [**G15kblight-cli**](https://github.com/Vescrity/G15kblight-cli), fork do [**Dell-G-Series-Controller**](https://github.com/cemkaya-mpi/Dell-G-Series-Controller) de cemkaya-mpi, baseado no trabalho da comunidade em [trackmastersteve/alienfx#41](https://github.com/trackmastersteve/alienfx/issues/41). Esse controlador é baixado durante a instalação e mantém a licença GPL-3.0 original.

**Windows:** o app em `windows/` reimplementa o mesmo protocolo do controlador `187c:0550` em Python (via [hidapi](https://pypi.org/project/hidapi/)), a partir do trabalho desses projetos. Por ser baseado em código GPL-3.0, o arquivo `windows/g15_teclado_windows.py` deve ser tratado como GPL-3.0.

**Modo G:** os comandos do notebook seguem a [documentação do driver `alienware-wmi`](https://docs.kernel.org/wmi/devices/alienware-wmi.html) do kernel Linux.

Este projeto adiciona a detecção automática, o instalador multi-distro, o seletor de cores, a persistência após suspensão, o desinstalador e a versão para Windows.

## 🌎 English

**Dell G15 keyboard backlight not working — on Windows or Linux?** This project talks directly to the keyboard's controller chip (`187c:0550`), without depending on Alienware Command Center. The color is stored in the keyboard itself, so it survives reboots.

**Windows 11:** download [G15-Teclado.exe](https://github.com/gillemosai/dell-g15-keyboard-backlight-solution/releases/latest/download/G15-Teclado.exe) (if SmartScreen warns, click *More info > Run anyway* — the exe is unsigned), or download the repo, run `windows/instalar.bat` (needs Python 3), close Alienware Command Center and open the **Cor do Teclado** shortcut. Or from PowerShell: `python windows/g15_teclado_windows.py --cor 0x00AAFF`. Use `--diagnostico` if the light does not turn on. Click **Ativar a tecla G** to make the **G key** toggle **G-Mode** (fans and Windows power mode at maximum) without Alienware Command Center. Tested on the G15 5511.

**Linux:** auto-detects your model, distro and backlight controller, installs everything needed and adds a **"Keyboard Color"** app with a color picker. It re-applies your color on login and after suspend, and works without asking for your password each time.

```bash
git clone https://github.com/gillemosai/dell-g15-keyboard-backlight-solution
cd dell-g15-keyboard-backlight-solution
bash install.sh
```

It also makes the **G key** (F9 / Fn+F9) toggle **G-Mode**, in sync with the system power menu. This needs kernel 6.13+ (`alienware-wmi` driver) and has not been tested on real hardware yet, so reports are welcome.

**Show keys on screen (Windows and Linux):** an optional overlay that shows the shortcuts you press, for recording tutorials with OBS (use a *Display Capture* source). Plain typing is hidden by default, so passwords do not show up. On Windows, click **Mostrar as teclas** in the app; on Linux, open **Show Keys on Screen** (not tested on real hardware yet).

Keyboard backlight tested on the G15 5511 (`187c:0550`) on both Windows 11 and Linux. Other `187c:0550` models should work; `187c:0551` (G15 5530+) is not supported yet. Reports and PRs are welcome — the interface is in Portuguese, translations are a great first contribution.

## ⚠️ Aviso

Projeto independente, sem vínculo com a Dell ou a Alienware. Use por sua conta e risco — ele só altera a luz do teclado e o que o Modo G usa (perfil do notebook, energia e, se você escolher, animações do Windows), e pode ser removido a qualquer momento (`uninstall.sh` no Linux, `desinstalar.bat` no Windows).

---

<div align="center">

### Feito por Gil Lemos

Eu traduzo tecnologia e inteligência artificial em soluções práticas — automações, apps e ferramentas para quem quer usar tecnologia sem complicação.

**Conheça meus outros projetos ou fale comigo sobre o seu:**

[![gillemosai.com](https://img.shields.io/badge/🌐_gillemosai.com-Conheça_meus_projetos-6C3BFF?style=for-the-badge)](https://gillemosai.com)

Se este projeto te ajudou, deixe uma ⭐ — isso ajuda outras pessoas com o mesmo problema a encontrá-lo.

</div>
