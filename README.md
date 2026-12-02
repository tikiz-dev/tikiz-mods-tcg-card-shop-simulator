# Tikiz Mods for TCG Card Shop Simulator

Small, separate BepInEx mods for [TCG Card Shop Simulator](https://store.steampowered.com/app/3070070/TCG_Card_Shop_Simulator/). Install only the ones you want.

*[Deutsche Kurzfassung weiter unten](#deutsch)*

| Mod | What it does | |
|---|---|---|
| **Tikiz Auto Day** | Opens the shop in the morning, pays the bills, switches the lights on in the evening and ends the day once the shop is empty | [Nexus](https://www.nexusmods.com/tcgcardshopsimulator/mods/2197) |

Version numbers start with the game version they were made for: `1.7.0.1` was made for game version 1.07.

## Tikiz Auto Day
The daily routine, done for you. Every part can be switched off on its own.

- **Morning:** turns the sign at the door to OPEN, a few seconds after the day starts (5 by default).
- **Bills:** pays rent, electricity and salaries. Never, on the last day before a bill is due (default), or every morning. You can set an amount of cash that always stays.
- **Evening:** switches the shop lights on at an hour you choose (17:00 by default). You can still switch them off yourself.
- **End of day:** opens the end of day report by itself once the shop is empty. By default it waits for the queue at the cash counter, because the game warns that items get lost otherwise.
- **Optional:** leave the report by itself after a few seconds and start the next day.
- **Optional:** speed of the clock from 0.25 to 10. Only the clock changes, so a faster clock means a shorter day with fewer customers.

Everything goes through the game's own buttons: the sign, the light switch, the bill screen, the report. Nothing is added to your save. The log (`BepInEx/LogOutput.log`) says what was done and, after closing time, what the end of the day is waiting for.

## Settings
`BepInEx/config/tikiz.tcg.autoday.cfg`, or in the game with any BepInEx configuration manager (usually F1).

## Install
1. Install [BepInEx 5 (x64, Mono)](https://github.com/BepInEx/BepInEx/releases) into the game folder and start the game once. Made and tested with 5.4.23.6. The BepInEx packs on Nexus work too.
2. Unzip the mod into the game folder. The DLL ends up in `BepInEx/plugins`.

To remove a mod, delete its DLL.

## Good to know
- Made for game version 1.07. A game update can break a mod. Make a backup of your save first: `%USERPROFILE%\AppData\LocalLow\OPNeonGames\Card Shop Simulator`.
- The code and the texts were written with the help of an AI (Claude).
- Unofficial, not affiliated with the developers of the game. No game files are included.

## Build
```powershell
.\build.ps1 -Game "C:\Program Files (x86)\Steam\steamapps\common\TCG Card Shop Simulator"
```
Needs the .NET SDK and BepInEx (in the game folder, or pass `-BepInEx <path to BepInEx\core>`).

---

# Deutsch

**Tikiz Auto Day** nimmt dir den Tagesablauf ab: dreht morgens das Schild auf Geöffnet, zahlt Miete, Strom und Löhne, schaltet abends das Licht an und öffnet den Tagesbericht, sobald der Laden leer ist. Auf Wunsch geht es danach von selbst in den nächsten Tag, und die Uhr lässt sich schneller oder langsamer stellen. Jeder Teil ist einzeln abschaltbar.

**Installation:** [BepInEx 5 (x64, Mono)](https://github.com/BepInEx/BepInEx/releases) in den Spielordner, Spiel einmal starten, dann die Mod in den Spielordner entpacken. Zum Entfernen die DLL löschen.

**Wichtig:** gemacht für Spielversion 1.07. Spielupdates können die Mod stören, sichere vorher deinen Spielstand. Code und Texte sind mit Hilfe einer KI (Claude) entstanden. Inoffiziell, ohne Verbindung zu den Entwicklern, ohne Spieldateien.
