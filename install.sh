#!/usr/bin/env bash
set -euo pipefail

APP_DIR="${SD_CLI_APP_DIR:-$HOME/AI/SD-CLI-Avalonia-AMD}"
MODELS_DIR="${SD_CLI_MODELS_DIR:-$HOME/AI/models}"
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

export PATH="$HOME/.dotnet:$PATH"

if ! command -v dotnet >/dev/null 2>&1; then
  echo "Не найден dotnet. Установите .NET SDK 10 или добавьте его в PATH." >&2
  exit 1
fi

echo "Сборка SD-CLI Avalonia AMD..."
dotnet publish "$SCRIPT_DIR/SD-CLI-Avalonia-AMD.csproj" \
  -c Release \
  -r linux-x64 \
  --self-contained true \
  -p:DebugType=None \
  -o "$APP_DIR"

mkdir -p "$APP_DIR"
cp "$SCRIPT_DIR/Assets/icon.png" "$APP_DIR/SD-CLI-Avalonia-AMD.png"
cp "$SCRIPT_DIR/Assets/icon.svg" "$APP_DIR/SD-CLI-Avalonia-AMD.svg"
chmod +x "$APP_DIR/SD-CLI-Avalonia-AMD"

mkdir -p "$HOME/.local/share/applications"
rm -f "$HOME/.local/share/applications/sd-cli.desktop" \
      "$HOME/.local/share/applications/sd-cli-gui.desktop"
cat > "$HOME/.local/share/applications/sd-cli-avalonia-amd.desktop" <<EOF
[Desktop Entry]
Type=Application
Name=SD-CLI Avalonia AMD · Local Generator
Comment=Генерация изображений и видео через stable-diffusion.cpp
Exec=$APP_DIR/SD-CLI-Avalonia-AMD
Icon=$APP_DIR/SD-CLI-Avalonia-AMD.png
Terminal=false
Categories=Graphics;2DGraphics;
StartupWMClass=SD-CLI-Avalonia-AMD
EOF
chmod +x "$HOME/.local/share/applications/sd-cli-avalonia-amd.desktop"

mkdir -p "$HOME/Pictures/SD-CLI" "$HOME/Videos/SD-CLI"

echo
echo "Готово."
echo "Приложение: $APP_DIR/SD-CLI-Avalonia-AMD"
echo "Модели:     $MODELS_DIR"
echo "Ярлык:      $HOME/.local/share/applications/sd-cli-avalonia-amd.desktop"
