# SD-CLI-Avalonia-AMD

Кроссплатформенная (Linux) оболочка на Avalonia / .NET для
[`stable-diffusion.cpp`](https://github.com/leejet/stable-diffusion.cpp) (`sd-cli`).
Linux-версия проекта `SD-CLI-WPF-AMD`: то же приложение и логика, но интерфейс
переписан на Avalonia.

Это не форк движка и не замена `sd-cli` — приложение лишь готовит аргументы
командной строки, запускает `engine/sd-cli` и показывает результат.

Интерфейс на русском: генерация фото и видео, LoRA, VAE, img2img, история,
лог выполнения и отмена. Тёмная тема и кастомная шапка окна сохранены от
оригинальной WPF-версии.

## Возможности

- генерация изображений и видео через AMD Vulkan;
- выбор модели, LoRA, VAE, папки результатов;
- img2img с настройкой силы влияния исходника;
- история последних генераций с превью;
- лог выполнения и кнопка остановки;
- настройки и история хранятся в `~/.config/sd-cli/`.

## Требования

- Linux x86_64 с рабочим Vulkan (проверено на AMD RX 5700 XT, RADV);
- движок `sd-cli` из `stable-diffusion.cpp` и его `.so`-библиотеки;
- модели в формате GGUF или safetensors;
- .NET 10 SDK — только для сборки из исходников.

## Установка

1. Соберите или скачайте `stable-diffusion.cpp` (`sd-cli`) для Linux.
2. Положите движок вместе с библиотеками в `engine/` рядом с приложением:

   ```text
   ~/AI/SD-CLI-Avalonia-AMD/
     SD-CLI-Avalonia-AMD
     engine/
       sd-cli
       libggml-vulkan.so
       ...
   ```

3. Положите модель и VAE, например:

   ```text
   ~/AI/models/checkpoints/illustrious-xl-v2.0-Q4_K_S.gguf
   ~/AI/models/vae/sdxl-vae-fp16-fix.safetensors
   ```

4. Запустите установку:

   ```bash
   ./install.sh
   ```

Скрипт соберёт приложение, скопирует иконку и создаст ярлык
**SD-CLI Avalonia AMD · Local Generator** в меню приложений.

Либо запуск без установки:

```bash
export PATH="$HOME/.dotnet:$PATH"
dotnet run --project SD-CLI-Avalonia-AMD.csproj
```

## Важно про VAE

Квантованная SDXL-модель (`Q4_K_S`) не содержит пригодный встроенный VAE.
Для неё нужно отдельно указать `sdxl-vae-fp16-fix.safetensors` — путь по
умолчанию уже прописан в настройках.

На AMD RX 5700 XT (RDNA1) Vulkan-декодер VAE в текущей сборке `sd-cli`
падает с `free(): invalid pointer`, поэтому приложение автоматически
декодирует VAE на CPU (`--backend vae=CPU`). Это медленнее, но стабильно:
1024×1024 занимает около 2–3 минут.

## Сборка

Обычная self-contained сборка:

```bash
export PATH="$HOME/.dotnet:$PATH"
dotnet publish SD-CLI-Avalonia-AMD.csproj -c Release -r linux-x64 \
  --self-contained true -p:DebugType=None \
  -o ~/AI/SD-CLI-Avalonia-AMD
```

Одним файлом:

```bash
dotnet publish SD-CLI-Avalonia-AMD.csproj -c Release -r linux-x64 \
  --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true \
  -p:DebugType=None -o out
```

В single-file попадает приложение и .NET-рантайм. Движок `sd-cli` и модели
остаются внешними — их нужно положить в `engine/` и указать в настройках.

## Структура проекта

- `ViewModels/MainViewModel.cs` — логика генерации, история, настройки.
- `Services/EngineRunner.cs` — запуск `engine/sd-cli` и аргументы CLI.
- `Services/SettingsService.cs` — `~/.config/sd-cli/settings.ini` и история.
- `MainWindow.axaml` — интерфейс (фото/видео, история, лог).
- `Themes/DarkTheme.axaml` — тёмная тема.
- `Controls/NumericStepper.cs` — числовые поля со стрелками.

## Видео

Для видео нужны отдельные файлы: diffusion-модель, text encoder, VAE и при
необходимости Clip Vision. В комплект они не входят — выберите их в режиме
**ВИДЕО**. На 8 ГБ VRAM видео лучше пробовать с небольшим разрешением и
небольшим числом кадров.

## Модели

Модели и VAE в репозиторий не входят. Подойдут GGUF-конвертации SDXL для
`stable-diffusion.cpp`; для квантованных вариантов используйте отдельный VAE.
