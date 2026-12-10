# Сборка установщиков УтильКот (Windows и macOS)

## Шаг 1. Сборка игры в Unity
1. В верхнем меню Unity нажмите:
   - Для Windows: **`Tools -> RhythmSort -> Build -> Build Windows (Win64)`** -> создаст `Builds/Windows/UtilCat.exe` (вместе с папкой `Api/`, если API уже скомпилирован).
   - Для macOS: **`Tools -> RhythmSort -> Build -> Build macOS (Universal)`** -> создаст `Builds/macOS/UtilCat.app`.
   > Примечание: сейчас в Unity Hub для `6000.6.2f1` установлен только модуль `windowsstandalonesupport`. Чтобы собирать под macOS на Windows, откройте **Unity Hub -> Installs -> 6000.6.2f1 -> Add Modules -> Mac Build Support (Mono)**.

## Шаг 2. Создание установщиков
Запустите из корня проекта в PowerShell:
```powershell
.\Installers\package_installers.ps1
```

### Что получится в `Installers/Output/`:
- **Windows**:
  - Если установлен **Inno Setup 6** (`C:\Program Files (x86)\Inno Setup 6\ISCC.exe`) — соберётся полноценный установщик **`UtilCat_Setup_Win64.exe`** (по скрипту `Installers/Windows/UtilCat_Installer.iss`, с ярлыками на рабочий стол и в Пуск).
  - Если Inno Setup не установлен — соберётся готовый переносимый архив **`UtilCat_Windows_Portable.zip`**.
- **macOS**:
  - На Windows соберётся **`UtilCat_macOS.zip`** с бандлом `UtilCat.app`.
  - Если нужен именно **`.dmg`**-образ, на Mac выполните `./Installers/macOS/create_dmg.sh` — создаст **`UtilCat_macOS.dmg`** с ярлыком в `Applications`.
