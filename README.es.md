# Personal Studio

**Tu Windows 11, a tu gusto.** Iconos, cursores, fondos, botón de Inicio, colores y widgets de escritorio, todo en una sola app. Y siempre puedes volver atrás.

🇬🇧 [Read in English](README.md)

![Personal Studio](docs/capturas/home.png)

## Qué hace

- **Temas completos.** 34 colecciones y varios perfiles que cambian iconos, cursores, fondo, botón de Inicio, colores y widgets con un clic. Primero lo ves en una vista previa: Windows no cambia hasta que pulsas *Poner*. También puedes mezclar piezas de unos y otros y guardar tu propio tema.
- **Iconos.** 32 packs para carpetas, discos, Papelera, tipos de archivo y accesos directos de programas. Puedes importar los tuyos desde un ZIP, una carpeta o archivos ICO y PNG sueltos. Incluye un conversor de PNG a ICO.
- **Cursores.** 32 packs, con cursores animados, en cinco tamaños.
- **Fondos de pantalla.** 62 diseños, cada uno en ocho medidas. La app elige la que mejor le va a cada pantalla.
- **Botón de Inicio.** 35 diseños para [StartAllBack](https://www.startallback.com/), o carga tu propio PNG.
- **Widgets.** Relojes, calendario, notas, tareas, recordatorios, el tiempo, Pomodoro, agua, hábitos, fases de la luna, hora mundial, batería, calculadora y otros decorativos, como un gatito dormilón o una lámpara de lava. Van en el escritorio, detrás de tus ventanas.
- **Colores.** Paletas que cambian el color de énfasis, el modo claro u oscuro y la transparencia.

| | |
|---|---|
| ![Temas completos](docs/capturas/themes.png) | ![Fondos](docs/capturas/wallpapers.png) |
| ![Botones de Inicio](docs/capturas/orbs.png) | ![Widgets](docs/capturas/widgets.png) |

## Cómo se instala

1. Descarga el ZIP desde **Releases**.
2. Extrae la carpeta entera donde quieras. No abras la app desde dentro del ZIP.
3. Abre `Programa\PersonalStudio.exe`.

Es portable: no hay instalador. Necesitas:

- Windows 11 de 64 bits.
- [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/es-es/download/dotnet/10.0). Si te falta, Windows te avisa y te da el enlace.

La app no lleva firma digital, así que SmartScreen de Windows puede mostrar un aviso la primera vez.

## Medidas de los fondos

| Medida | Para |
|---|---|
| 1920 × 1080 | Pantallas Full HD y más pequeñas |
| 2560 × 1440 | Pantallas 2K |
| 3840 × 2160 | Pantallas 4K |
| 2560 × 1600 | Portátiles 16:10 |
| 3440 × 1440 | Ultrawide |
| 3840 × 1600 | Ultrawide grande |
| 5120 × 1440 | Super ultrawide |
| 1440 × 2560 | Pantallas en vertical |

Con cualquier otra medida se usa la forma más parecida, y Windows rellena la pantalla con ella.

## Idiomas

Español, inglés, alemán, francés, italiano y portugués de Brasil. Se cambia en **Ajustes → Idioma** y se ve al momento, también en los widgets.

¿Quieres añadir o corregir uno? Mira [cómo traducir](docs/TRADUCIR.md). No hace falta saber programar.

## Cómo volver atrás

Antes de cada tipo de cambio, la app guarda cómo estaba Windows. En **Copias y restauración** puedes:

- devolver cada cosa, o todo, a como estaba antes de usar la app;
- o dejar el fondo, los cursores, los iconos y los colores como vienen en Windows.

**Antes de borrar la app, devuelve todo desde ahí.** Los iconos y los cursores se leen de la carpeta de datos de la app, y ahí está también tu copia.

## Qué toca y qué no

- No modifica DLL ni archivos de Windows, y no instala servicios.
- Escribe los valores del registro que Windows usa para iconos, cursores, fondo y colores, y el archivo `desktop.ini` de tus carpetas personales.
- Windows pide permiso de administrador solo para algunos iconos, como las carpetas y la flecha de los accesos directos.
- Si usas StartAllBack, tu barra de tareas se queda como está. Lo único que puede cambiar es el dibujo del botón de Inicio, y solo si tú lo pides.
- Al cerrar la ventana, la app se cierra del todo. Los widgets van aparte, vienen apagados y tú decides si se abren con Windows.

Si usas la protección contra ransomware (acceso controlado a carpetas), Windows puede bloquear algún cambio. La app te avisa cuando pasa.

## Privacidad

Sin cuentas, sin anuncios y sin seguimiento. Solo se conecta a internet si usas los widgets del tiempo o del amanecer: envía el nombre de la ciudad a [Open-Meteo](https://open-meteo.com/) para saber la previsión. Tus notas, tareas y ajustes se quedan en tu PC.

## Compilarla tú

Necesitas el [SDK de .NET 10](https://dotnet.microsoft.com/es-es/download/dotnet/10.0). Abre `src\Compilar.cmd`, o escribe:

```
dotnet publish src/PersonalStudio.csproj -c Release -r win-x64 --self-contained false -o Programa
```

En este repositorio están el código y los idiomas. Los diseños (`Packs`, `Cursores`, `Fondos` y `Decorado`) ocupan mucho, así que van en el ZIP de Releases: copia esas cuatro carpetas dentro de `Programa`, y `Botones de inicio` al lado de `Programa`.

## Lo que no se puede

- Windows no deja cambiar los iconos de las apps de la Tienda ni los que dibuja junto al reloj.
- Algunos iconos necesitan reiniciar el Explorador. La app se ofrece a hacerlo.
- Para cambiar el botón de Inicio hace falta StartAllBack.

## Créditos

Hecho por **PinkTara Studio**. El código se ha escrito con Claude (Anthropic).

Los iconos, los cursores, los botones de Inicio y casi todos los fondos son escenas en 3D y dibujos hechos para esta app con Claude. Los fondos *Gatito robot* y *Corazón neón*, y los widgets animados (mariposa, gatito, luna, lámpara de lava, corazón y flor), parten de imágenes generadas con ChatGPT (OpenAI) y adaptadas para la app.

Datos del tiempo de [Open-Meteo](https://open-meteo.com/) ([CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)).
Windows, StartAllBack y Windhawk son de sus dueños. Este proyecto no tiene relación con ellos.

## Licencia

El código y los diseños propios están bajo la [licencia MIT](LICENSE).

Los programas y servicios de terceros tienen sus propias condiciones: mira [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). En concreto, el servicio gratuito de Open-Meteo es para uso no comercial. Si vendes la app o la usas de forma comercial, necesitas tu propio plan de Open-Meteo o quitar los widgets del tiempo y del amanecer.
