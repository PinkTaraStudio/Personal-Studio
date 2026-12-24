# Cómo traducir Personal Studio

Cada idioma es un archivo de texto en `src/Idiomas` (en el programa ya hecho, `Programa\Idiomas`).

1. Copia `en.json` y ponle el código de tu idioma: `pl.json`, `ca.json`, `ja.json`…
2. Ábrelo con el Bloc de notas. A la izquierda está el texto en español: **no lo cambies**, es la clave. Traduce solo lo de la derecha.
3. Cambia las dos primeras líneas: `@nombre` es el nombre que sale en la lista y `@cultura` sirve para las fechas (`pl-PL`, `ca-ES`, `ja-JP`…).
4. Guarda y abre la app. Tu idioma ya sale en **Ajustes → Idioma**.

Ten en cuenta:

- Deja igual `{0}`, `{1}` y los demás huecos: ahí la app escribe números o nombres. Puedes cambiarlos de sitio.
- Respeta los `\n` (saltos de línea), los espacios del principio y lo que va detrás de `|` en los filtros de archivos (`*.png`, `*.zip`…).
- Si te falta alguna frase, sale en inglés. No se rompe nada.

Para enviarla, abre un *pull request* con el archivo, o un *issue* y lo adjuntas.
