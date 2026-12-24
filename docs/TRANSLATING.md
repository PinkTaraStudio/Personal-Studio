# How to translate Personal Studio

Each language is a text file in `src/Idiomas` (in the built app, `Programa\Idiomas`).

1. Copy `en.json` and name it with your language code: `pl.json`, `ca.json`, `ja.json`…
2. Open it with Notepad. The left side is the Spanish text: **don't change it**, it's the key. Translate only the right side.
3. Change the first two lines: `@nombre` is the name shown in the list, and `@cultura` is used for dates (`pl-PL`, `ca-ES`, `ja-JP`…).
4. Save and open the app. Your language is now in **Settings → Language**.

Keep in mind:

- Leave `{0}`, `{1}` and the other placeholders as they are: the app writes numbers or names there. You can move them around.
- Keep every `\n` (line breaks), leading spaces, and whatever comes after `|` in file filters (`*.png`, `*.zip`…).
- Missing phrases appear in English. Nothing breaks.

To send it, open a pull request with the file, or an issue with the file attached.
