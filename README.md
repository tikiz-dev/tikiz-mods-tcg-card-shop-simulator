# Tikiz Mods for TCG Card Shop Simulator

Small, separate BepInEx mods for [TCG Card Shop Simulator](https://store.steampowered.com/app/3070070/TCG_Card_Shop_Simulator/). Install only the ones you want.

*[Deutsche Kurzfassung weiter unten](#deutsch)*

| Mod | What it does | |
|---|---|---|
| **Tikiz Auto Day** | Opens the shop in the morning, pays the bills, switches the lights on in the evening and ends the day once the shop is empty | [Nexus](https://www.nexusmods.com/tcgcardshopsimulator/mods/2197) |
| **Tikiz Rival Shop** | A second card shop opens in town. It makes a move every week, you answer, and the better shop wins market share and customers | [Nexus](https://www.nexusmods.com/tcgcardshopsimulator/mods/2198) |
| **Tikiz Haggle** | Customers who find a single card too expensive make an offer. You set the lowest price you accept | [Nexus](https://www.nexusmods.com/tcgcardshopsimulator/mods/2200) |
| **Tikiz Supplier Deals** | Every day your supplier puts a few goods on offer, 10 to 30 % cheaper in the restock app | [Nexus](https://www.nexusmods.com/tcgcardshopsimulator/mods/2201) |
| **Tikiz Bank** | A bank for your shop: savings account with daily interest, fixed deposits and a loan. Own window, or an app on the QOL ShopOS tablet | [Nexus](https://www.nexusmods.com/tcgcardshopsimulator/mods/2203) |

Version numbers start with the game version they were made for: `1.7.0.2` was made for game version 1.07.

## Tikiz Auto Day
The daily routine, done for you. Every part can be switched off on its own.

- **Morning:** turns the sign at the door to OPEN, a few seconds after the day starts (5 by default).
- **Bills:** pays rent, electricity and salaries. Never, on the last day before a bill is due (default), or every morning. You can set an amount of cash that always stays.
- **Evening:** switches the shop lights on at an hour you choose (17:00 by default). You can still switch them off yourself.
- **End of day:** opens the end of day report by itself once the shop is empty. By default it waits for the queue at the cash counter, because the game warns that items get lost otherwise.
- **Optional:** leave the report by itself after a few seconds and start the next day.
- **Optional:** speed of the clock from 0.25 to 10. Only the clock changes, so a faster clock means a shorter day with fewer customers.

Everything goes through the game's own buttons: the sign, the light switch, the bill screen, the report. Nothing is added to your save. The log (`BepInEx/LogOutput.log`) says what was done and, after closing time, what the end of the day is waiting for.

## Tikiz Rival Shop
A second card shop opens in town, and from now on you share the customers. Press **F9** for the rival window.

- **A move every week.** The rival cuts prices on one group of goods, runs out of stock, runs an ad campaign, closes for renovation or has a quiet week. Each move changes how many customers come to you or what prices they accept, and a message tells you every morning.
- **Market share.** Every evening the game's own numbers decide the day: the part of your visitors who left with a purchase or a game, against the rival's. Serve yours better and you win market share. More market share means more customers, less means fewer.
- **Your answers.** Run your own ads (15 % more customers for three days, and the rival's campaign stops hurting you) or send a scout to learn next week's move today. Prices are your third answer: match a price cut and it does nothing to you.
- **A result every week.** Win market share over the week, or defend a clear lead, and your suppliers pay a bonus, 4 % of the week's takings. Losing a week costs nothing but the customers you lost.
- **Fair by design.** With 50 % market share and a quiet week the game is exactly as before. The rival tries harder the further ahead you are and eases off when you fall behind. Three levels of difficulty, and the strength of all effects goes from 0 to 200 %.
- **Optional tablet app.** With [QOL ShopOS](https://www.nexusmods.com/tcgcardshopsimulator/mods/1754) installed, a Rival Shop tile appears on the tablet and opens the rival window. Without ShopOS nothing changes.

The mod reads the game's daily report and changes two things only: how many customers the game lets in, and the market price a customer compares your price with. It keeps its own small file per shop name in `BepInEx/config`. Nothing is added to your save, and with the mod switched off or removed the game is as it was.

Good to know: the rival belongs to the name of the shop, so two saves with the same shop name share one rival. Mods that set the number of customers themselves may overrule the effect on customers. English and German, following the language of the game.

## Tikiz Haggle
In the game a customer who finds a single card too expensive just walks on. With this mod some of them make an offer instead.

- **Offers.** Half of the customers who leave a card for its price offer between 85 and 115 % of the market price, always below your price.
- **Your rules.** You set the lowest price you accept (100 % of the market price by default) and the largest discount you give on your own price (50 %). An offer within your rules is a deal, everything else is refused without bothering you.
- **A normal sale.** After a deal the customer takes the card and pays the agreed price at the cash counter. Report, experience and achievements count it like any other sale.
- **Room to bargain.** Price your cards above the market: some customers pay your full price, others haggle and still pay the market price or more.
- A short line at the lower left shows every haggled sale, and the log sums up each day.

Only single cards on card tables are haggled over, and only cards priced above the market price. All numbers can be changed. Nothing is added to your save.

## Tikiz Supplier Deals
Every day your supplier puts a few goods on offer.

- **Two deals a day** by default, 10 to 30 % off the supplier's price. The first one is for something that stands on your shelves, the others can be any goods you have a license for.
- **In the restock app as usual.** The lower price is what the app shows and what you pay, for one box or a hundred.
- **A message every morning** names the deals, and a key (F8) shows it again.
- The deals follow from the shop name and the day, so loading a save does not reshuffle them. Nothing is added to your save.
- **Optional tablet app.** With [QOL ShopOS](https://www.nexusmods.com/tcgcardshopsimulator/mods/1754) installed, a Supplier Deals tile on the tablet shows the deals of the day again.

Number of deals and the size of the discounts can be changed.

## Tikiz Bank
A bank for your card shop. F7 opens it in a window of its own.

- **Savings account:** put cash in, take it out any time. 0.5 % a day, and interest earns interest.
- **Fixed deposits:** lock money for 7, 14 or 28 days for +7 %, +17.5 % or +42 %. Paid into your savings account at the end. Breaking one early costs 2 % and the interest.
- **Loan:** up to 500 per shop level for 5, 10 or 20 days at 2 % of the amount per day. A payment is taken every morning, from cash first, then from savings. A missed part stays owed with a 5 % surcharge. Paying off early costs the open part plus 2 %.
- **Overview and morning message:** cash, savings, deposits, loan and net worth in one place, and a message each morning with what the bank booked.
- **Optional tablet app:** with [QOL ShopOS](https://www.nexusmods.com/tcgcardshopsimulator/mods/1754) installed, a Tikiz Bank tile appears on the tablet (through the app interface ShopOS offers to other mods). Without ShopOS nothing changes.

The account is kept in a small text file per shop name (`BepInEx/config/tikiz.tcg.bank.<shop name>.txt`). Nothing is added to your save, so loading an older save does not turn the bank back. Take your money out before you remove the mod. All rates can be changed.

## Settings
`BepInEx/config/tikiz.tcg.autoday.cfg`, `tikiz.tcg.rivalshop.cfg`, `tikiz.tcg.haggle.cfg`, `tikiz.tcg.supplierdeals.cfg` and `tikiz.tcg.bank.cfg`, or in the game with any BepInEx configuration manager (usually F1).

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

**Tikiz Rival Shop** bringt einen zweiten Kartenladen in die Stadt. Er macht jede Woche einen Zug (Preisaktion, Lieferengpass, Werbung, Umbau oder eine ruhige Woche), du antwortest mit eigener Werbung, einem Späher oder deinen Preisen. Wer seine Besucher besser bedient, gewinnt Marktanteil und damit Kunden, eine gewonnene Woche bringt einen Bonus. Fenster mit F9, Stärke und Schwierigkeit einstellbar, nichts wird im Spielstand gespeichert.

**Tikiz Haggle** lässt Kunden handeln: Wem eine Einzelkarte zu teuer ist, der macht ein Angebot, statt weiterzugehen. Du legst fest, was du mindestens annimmst (Standard: Marktpreis) und wie viel Nachlass du höchstens gibst. Bei einer Einigung nimmt der Kunde die Karte und zahlt den ausgehandelten Preis ganz normal an der Kasse.

**Tikiz Supplier Deals** bringt jeden Tag ein paar Angebote deines Lieferanten: standardmäßig zwei Waren, 10 bis 30 % billiger. Der gesenkte Preis steht in der Bestell-App und wird auch so berechnet. Morgens kommt eine Meldung, F8 zeigt sie noch einmal.

**Installation:** [BepInEx 5 (x64, Mono)](https://github.com/BepInEx/BepInEx/releases) in den Spielordner, Spiel einmal starten, dann die Mod in den Spielordner entpacken. Zum Entfernen die DLL löschen.

**Wichtig:** gemacht für Spielversion 1.07. Spielupdates können die Mod stören, sichere vorher deinen Spielstand. Code und Texte sind mit Hilfe einer KI (Claude) entstanden. Inoffiziell, ohne Verbindung zu den Entwicklern, ohne Spieldateien.
