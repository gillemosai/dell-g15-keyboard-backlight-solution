#!/usr/bin/env bash
# Remove o g15-teclado e tudo o que o install.sh criou.
set -u

[ "$EUID" -eq 0 ] && { echo "Não rode com sudo. Rode: bash uninstall.sh"; exit 1; }

echo "==> Removendo g15-teclado"
[ -x "$HOME/.local/bin/g15-teclas" ] && "$HOME/.local/bin/g15-teclas" --parar
rm -f  "$HOME/.local/bin/g15-teclado" "$HOME/.local/bin/g15-modo-g" "$HOME/.local/bin/g15-teclas"
rm -f  "$HOME/.local/share/applications/g15-teclas.desktop"
rm -f  "$HOME/.local/share/applications/g15-modo-g.desktop"
rm -rf "$HOME/.local/share/g15-teclado"
rm -rf "$HOME/.config/g15-teclado"
rm -f  "$HOME/.local/share/applications/g15-teclado.desktop"
rm -f  "$HOME/.config/autostart/g15-teclado.desktop"
AREA="$(xdg-user-dir DESKTOP 2>/dev/null || true)"
[ -n "$AREA" ] && rm -f "$AREA/g15-teclado.desktop"

# Atalho da tecla G no GNOME (os outros atalhos do usuário são mantidos)
ESQUEMA="org.gnome.settings-daemon.plugins.media-keys"
CAMINHO="/org/gnome/settings-daemon/plugins/media-keys/custom-keybindings/g15-modo-g/"
LISTA="$(gsettings get "$ESQUEMA" custom-keybindings 2>/dev/null || true)"
if [[ "$LISTA" == *"$CAMINHO"* ]]; then
  gsettings set "$ESQUEMA" custom-keybindings \
    "$(printf '%s' "$LISTA" | sed "s|, '$CAMINHO'||; s|'$CAMINHO', ||; s|'$CAMINHO'||")"
  gsettings reset-recursively "$ESQUEMA.custom-keybinding:$CAMINHO"
fi

echo "==> Removendo arquivos do sistema (a senha pode ser pedida)"
sudo rm -f /etc/udev/rules.d/60-g15-teclado.rules \
           /etc/udev/hwdb.d/90-g15-modo-g.hwdb \
           /usr/lib/systemd/system-sleep/g15-teclado \
           /lib/systemd/system-sleep/g15-teclado
sudo rm -rf /usr/local/lib/g15-teclado
sudo systemd-hwdb update 2>/dev/null
sudo udevadm control --reload-rules 2>/dev/null

echo "Pronto. As dependências (pyusb, tkinter, git, zenity) foram mantidas."
