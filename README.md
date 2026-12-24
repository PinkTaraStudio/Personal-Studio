# Personal Studio

**Your Windows 11, your way.** Icons, cursors, wallpapers, Start button, colors and desktop widgets, all in one app. And you can always go back.

[![Download Personal Studio](https://img.shields.io/badge/DOWNLOAD-PERSONAL%20STUDIO-FF69B4?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/PinkTaraStudio/Personal-Studio/releases/latest)


🇪🇸 [Leer en español](README.es.md)

![Personal Studio](docs/screenshots/home.png)

## What it does

- **Full themes.** 34 ready-made looks plus several profiles that change icons, cursors, wallpaper, Start button, colors and widgets in one click. You see a live preview first: Windows doesn't change until you click *Apply*. You can also mix pieces from different themes and save your own.
- **Icons.** 32 packs for folders, drives, Recycle Bin, file types and app shortcuts. Import your own from a ZIP, a folder, or loose ICO and PNG files. It includes a PNG to ICO converter.
- **Cursors.** 32 packs, with animated ones, in five sizes.
- **Wallpapers.** 62 designs, each one in eight sizes. The app picks the one that suits each of your screens.
- **Start button.** 35 designs for [StartAllBack](https://www.startallback.com/), or load your own PNG.
- **Widgets.** Clocks, calendar, notes, tasks, reminders, weather, Pomodoro, water, habits, moon phase, world clock, battery, calculator, and decorative ones such as a sleepy kitten or a lava lamp. They sit on your desktop, behind your windows.
- **Colors.** Palettes that change the accent color, light or dark mode and transparency.

| | |
|---|---|
| ![Full themes](docs/screenshots/themes.png) | ![Wallpapers](docs/screenshots/wallpapers.png) |
| ![Icons](docs/screenshots/icons.png) | ![Widgets](docs/screenshots/widgets.png) |

## Install

1. Download the ZIP from **Releases**.
2. Extract the whole folder wherever you like. Don't open the app from inside the ZIP.
3. Open `Programa\PersonalStudio.exe`.

It's portable: there is no installer. You need:

- Windows 11, 64-bit.
- The [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0). If it's missing, Windows tells you and gives you the link.

The app isn't digitally signed, so Windows SmartScreen may show a warning the first time.

## Wallpaper sizes

| Size | For |
|---|---|
| 1920 × 1080 | Full HD screens, and smaller ones |
| 2560 × 1440 | 2K screens |
| 3840 × 2160 | 4K screens |
| 2560 × 1600 | 16:10 laptops |
| 3440 × 1440 | Ultrawide |
| 3840 × 1600 | Large ultrawide |
| 5120 × 1440 | Super ultrawide |
| 1440 × 2560 | Vertical screens |

On any other size the closest shape is used, and Windows fills the screen with it.

## Languages

Spanish, English, German, French, Italian and Portuguese (Brazil). Change it in **Settings → Language**: it switches instantly, widgets included.

Would you like to add or fix one? See [how to translate](docs/TRANSLATING.md). No programming needed.

## How to go back

Before each kind of change, the app saves how Windows was. In **Backups and restore** you can:

- put each thing, or everything, back to how it was before using the app;
- or leave the wallpaper, cursors, icons and colors as Windows ships them.

**Before deleting the app, restore everything from there.** Icons and cursors are read from the app's data folder, and that's where your backup is too.

## What it touches and what it doesn't

- It doesn't modify DLLs or Windows files, and it doesn't install services.
- It writes the registry values Windows uses for icons, cursors, wallpaper and colors, and the `desktop.ini` file of your personal folders.
- Windows asks for administrator permission only for some icons, such as folders and the shortcut arrow.
- If you use StartAllBack, your taskbar is left alone. The only thing it can change is the picture of the Start button, and only if you ask.
- When you close the window, the app closes completely. Widgets are a separate process, off by default, and you decide whether they open with Windows.

If you use ransomware protection (controlled folder access), Windows may block some changes. The app tells you when that happens.

## Privacy

No accounts, ads or tracking. It only connects to the internet if you use the weather or sunrise widgets: the city name is sent to [Open-Meteo](https://open-meteo.com/) to get the forecast. Your notes, tasks and settings stay on your PC.

## Build it yourself

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Open `src\Compilar.cmd`, or run:

```
dotnet publish src/PersonalStudio.csproj -c Release -r win-x64 --self-contained false -o Programa
```

This repository holds the code and the languages. The designs (`Packs`, `Cursores`, `Fondos` and `Decorado`) take up a lot of space, so they come in the Releases ZIP: copy those four folders into `Programa`, and `Botones de inicio` next to `Programa`.

The code comments are in Spanish.

## Known limits

- Windows doesn't allow changing the icons of Store apps, or the ones drawn next to the clock.
- Some icons need File Explorer to restart. The app offers to do it for you.
- Changing the Start button requires StartAllBack.

## Credits

Made by **PinkTara Studio**. The code was written with Claude (Anthropic).

The icons, cursors, Start buttons and most wallpapers are 3D scenes and drawings made for this app with Claude. The wallpapers *Robot kitten* and *Neon heart*, and the animated widgets (butterfly, kitten, moon, lava lamp, heart and flower), come from images generated with ChatGPT (OpenAI) and adapted for the app.

Weather data by [Open-Meteo](https://open-meteo.com/) ([CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)).
Windows, StartAllBack and Windhawk belong to their owners. This project isn't affiliated with them.

## License

The code and our own designs are under the [MIT license](LICENSE).

Third-party software and services keep their own terms: see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). In particular, the free Open-Meteo service is for non-commercial use. If you sell the app or use it commercially, you need your own Open-Meteo plan or must remove the weather and sunrise widgets.
