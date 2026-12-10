# Browser host smoke test

How the browser page was checked on 2026-12-10 without a person at the keyboard: publish the web
app, serve it, and drive headless Chrome over the DevTools protocol, picking a release's zip in
the page as a player would. Needs Node 22 or later (for its built-in WebSocket) and Chrome.

```
dotnet publish src/Distaff.Web -c Release -o out -p:WasmAot=true
node tools\BrowserSmoke\server.mjs out\wwwroot 8124
node tools\BrowserSmoke\cdp.mjs "http://127.0.0.1:8124/" ^
    "wait:8000;files:#distaff-zip|C:\path\to\Loom (EGA).zip;wait:3000;eval:document.querySelector('.status')?.textContent;eval:document.querySelector('section.controls button').click();wait:1000;click:160,100;wait:20000;eval:JSON.stringify(distaffAudio);shot:ega.png"
```

(Python's http.server drops the runtime's files when the page fetches several at once, which is
why there is a server here.) The steps: `wait:<ms>`, `shot:<png>` of the page, `key:<Key>`
(`Enter`, `Escape`, `F5`, `ArrowRight`, a letter), `text:<chars>` typed one by one,
`click:<x>,<y>` in framebuffer pixels, `nav:` to reload the page, `eval:<js>` to print a value
(`eval:document.querySelector('.status')?.textContent`, `eval:Object.keys(localStorage)`), and
`title`, `files:<css selector>|<path>` to set a file input (a zip for `#distaff-zip`, a folder for
`#distaff-folder`, the ROM files or their zip for `#distaff-mt32roms` once the EGA sound is the
MT-32), and `downloads:<folder>` for where the page's downloads go. Confirmation dialogs are
accepted and echoed as `[dialog]`. The browser console, where the engine logs and where the host
prints its ticks per second and milliseconds per tick every 600 ticks, is echoed to the terminal.

Chrome runs muted: the sound still plays and is counted in the page's `distaffAudio` object
(chunks scheduled, the audible ones, the peak level and the underruns, when the output ran dry),
but not through the speakers. `CHROME_AUDIBLE=1` lets it be heard. Headless Chrome only writes
local storage to the profile when it exits cleanly, which the driver waits for; a killed browser
loses the saves of that session.

`?game=<manifest url>` makes the page load a game's files from the server and start it by itself,
which is also how a site can host games of its own. The manifest names the game and its files,
which sit next to it:

```json
{ "name": "loom-ega", "files": ["00.LFL", "01.LFL", "02.LFL"] }
```

What the first run checked, each release from the zip made for it:

| Release | Sound out in the time played | Underruns | Per tick, interpreted / ahead of time |
|---|---|---|---|
| EGA on the AdLib | 30 s in 30 s | 3 | |
| EGA on the MT-32 (CM-32L ROMs) | 48 s in 60 s interpreted; 60 s in 60 s ahead of time | 493; 2 | |
| VGA CD | 44 s in 45 s; 30 s in 30 s | 2; 1 | |
| FM Towns, Ogg Vorbis tracks | 40 s in 40 s; 30 s in 30 s | 4; 2 | 19.6 ms; 1.5 ms |
| FM Towns, FLAC tracks (233 MB) | 45 s in 45 s ahead of time | 2 | 1.3 ms |

The FM Towns ran 22 ticks a second, the rate the game asks for, and the peak levels were the
desktop player's for the same opening (8551 with the Ogg Vorbis tracks, 8355 with the FLAC ones).
Only the MT-32 needs the ahead-of-time build: interpreted, its music breaks up.
