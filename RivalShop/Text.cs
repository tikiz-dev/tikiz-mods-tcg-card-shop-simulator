using System.Collections.Generic;

namespace Tikiz.Tcg.RivalShop
{
    // All texts in English and German. Index 0 is English, 1 is German.
    internal static class T
    {
        public static bool German;

        private static readonly Dictionary<string, string[]> all = new Dictionary<string, string[]>
        {
            { "title", new[] { "Rival shop", "Konkurrenz" } },
            { "you", new[] { "You", "Du" } },
            { "share", new[] { "Market share", "Marktanteil" } },
            { "week", new[] { "This week (day {0} of 7)", "Diese Woche (Tag {0} von 7)" } },
            { "nextWeek", new[] { "Next week", "Nächste Woche" } },
            { "unknown", new[] { "Unknown. Send a scout to find out.", "Unbekannt. Schick einen Späher, um es zu erfahren." } },
            { "effect", new[] { "Effect on your shop today", "Wirkung auf deinen Laden heute" } },
            { "customers", new[] { "Customers: {0}", "Kunden: {0}" } },
            { "prices", new[] { "Prices customers accept for {0}: {1}", "Preise, die Kunden für {0} annehmen: {1}" } },
            { "none", new[] { "None.", "Keine." } },
            { "answer", new[] { "Your answer", "Deine Antwort" } },
            { "ads", new[] { "Run ads ({0})", "Werbung schalten ({0})" } },
            { "adsHint", new[] { "15 % more customers for three days. Stops the rival's ad campaign from hurting you. Once a week.", "15 % mehr Kunden für drei Tage. Nimmt der Werbung der Konkurrenz die Wirkung. Einmal pro Woche." } },
            { "adsOn", new[] { "Your ads run until day {0}.", "Deine Werbung läuft bis Tag {0}." } },
            { "adsUsed", new[] { "You already ran ads this week.", "Du hast diese Woche schon Werbung geschaltet." } },
            { "scout", new[] { "Send a scout ({0})", "Späher schicken ({0})" } },
            { "scoutHint", new[] { "Shows today what the rival plans for next week.", "Zeigt schon heute, was die Konkurrenz nächste Woche vorhat." } },
            { "noMoney", new[] { "Not enough money.", "Nicht genug Geld." } },
            { "days", new[] { "Last days", "Letzte Tage" } },
            { "dayHead", new[] { "Day", "Tag" } },
            { "happyHead", new[] { "Your customers served", "Deine Kunden bedient" } },
            { "benchHead", new[] { "Rival", "Konkurrenz" } },
            { "deltaHead", new[] { "Market share", "Marktanteil" } },
            { "noDays", new[] { "No finished day yet.", "Noch kein abgeschlossener Tag." } },
            { "lastWeek", new[] { "Last week", "Letzte Woche" } },
            { "close", new[] { "Close", "Schließen" } },
            { "how", new[] { "You win market share on days when a larger part of your visitors leaves with a purchase or a game than at the rival. More market share brings more customers.", "Du gewinnst Marktanteil an Tagen, an denen ein größerer Teil deiner Besucher mit einem Kauf oder einem Spiel geht als bei der Konkurrenz. Mehr Marktanteil bringt mehr Kunden." } },

            { "g.Packs", new[] { "card packs and boxes", "Kartenpacks und Boxen" } },
            { "g.Accessories", new[] { "accessories", "Zubehör" } },
            { "g.Collectibles", new[] { "collectibles and games", "Sammelartikel und Spiele" } },
            { "g.Cards", new[] { "single cards", "Einzelkarten" } },
            { "g.Tables", new[] { "play tables", "Spieltische" } },
            { "g.None", new[] { "everything", "alles" } },

            { "m.Quiet", new[] { "{0} has a quiet week.", "{0} hat eine ruhige Woche." } },
            { "m.PriceCut", new[] { "{0} sells {1} {2} % cheaper this week. Customers expect lower prices for them.", "{0} verkauft {1} diese Woche {2} % billiger. Kunden erwarten dafür niedrigere Preise." } },
            { "m.Shortage", new[] { "{0} ran out of {1}. More customers come to you and accept prices up to {2} % higher for them.", "{0} hat keine {1} mehr. Mehr Kunden kommen zu dir und nehmen dafür bis zu {2} % höhere Preise an." } },
            { "m.Ads", new[] { "{0} runs a big ad campaign. Fewer customers find their way to you, unless you answer with your own ads.", "{0} macht groß Werbung. Weniger Kunden finden zu dir, außer du antwortest mit eigener Werbung." } },
            { "m.AdsAnswered", new[] { "{0} runs a big ad campaign, but your own ads keep your customers.", "{0} macht groß Werbung, aber deine eigene Werbung hält deine Kunden." } },
            { "m.Closed", new[] { "{0} is closed for renovation from day {1} to day {2}. On those days their customers come to you.", "{0} hat von Tag {1} bis Tag {2} wegen Umbau geschlossen. An diesen Tagen kommen deren Kunden zu dir." } },

            { "t.new", new[] { "A rival card shop opened in town: {0}.", "In der Stadt hat ein zweiter Kartenladen aufgemacht: {0}." } },
            { "t.key", new[] { "Press {0} for details.", "{0} drücken für Einzelheiten." } },
            { "t.share", new[] { "Market share: you {0} %, {1} {2} %.", "Marktanteil: du {0} %, {1} {2} %." } },
            { "t.closedToday", new[] { "{0} is closed today. Expect more customers.", "{0} hat heute geschlossen. Rechne mit mehr Kunden." } },

            { "r.win", new[] { "You won the week against {0} ({1} points). Your suppliers pay a market leader bonus of {2}.", "Du hast die Woche gegen {0} gewonnen ({1} Punkte). Deine Lieferanten zahlen einen Bonus von {2}." } },
            { "r.hold", new[] { "You defended your lead over {0} this week. Your suppliers pay a market leader bonus of {1}.", "Du hast deinen Vorsprung vor {0} diese Woche verteidigt. Deine Lieferanten zahlen einen Bonus von {1}." } },
            { "r.lose", new[] { "{0} won the week ({1} points). No penalty, but fewer customers until you win them back.", "{0} hat die Woche gewonnen ({1} Punkte). Keine Strafe, aber weniger Kunden, bis du sie zurückholst." } },
            { "r.draw", new[] { "The week against {0} ended in a draw.", "Die Woche gegen {0} endete unentschieden." } },
        };

        public static string S(string key, params object[] a)
        {
            string[] p;
            if (!all.TryGetValue(key, out p)) return key;
            string s = p[German ? 1 : 0];
            return a == null || a.Length == 0 ? s : string.Format(s, a);
        }
    }
}
