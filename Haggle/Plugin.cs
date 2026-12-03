using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace Tikiz.Tcg.Haggle
{
    // Customers who find a single card too expensive make an offer instead of walking on.
    // If the offer is within the player's rules, the customer takes the card at that price through the game's own code:
    // bag, cash counter, report and experience all work as for any other sale.
    [BepInPlugin("tikiz.tcg.haggle", "Tikiz Haggle", "1.7.0.1")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly MethodInfo Take = AccessTools.Method(typeof(Customer), "TakeCardFromShelf");

        internal static Plugin Me;
        // While a haggled sale runs, the game is told this price for this one card
        internal static CardData DealCard;
        internal static float DealPrice;
        internal static bool Busy;

        private ConfigEntry<bool> on, show;
        private ConfigEntry<int> hagglers, offerLow, offerHigh, accept, discount, seconds;
        private ConfigEntry<float> worth;
        private ConfigEntry<string> language;

        private readonly List<string> lines = new List<string>();
        private readonly List<float> until = new List<float>();
        private int day = -1, deals, refused;
        private float taken, given;
        private GUIStyle box, text;
        private Texture2D dark, blue;

        private void Awake()
        {
            Me = this;
            on = Config.Bind("1. General", "Enabled", true, "Switches the whole mod on or off.");
            language = Config.Bind("1. General", "Language", "Auto", new ConfigDescription("Auto follows the language of the game.", new AcceptableValueList<string>("Auto", "English", "Deutsch")));
            hagglers = Config.Bind("2. Customers", "Customers who haggle", 50, new ConfigDescription("Of the customers who find a card too expensive, this many percent make an offer instead of walking on.", new AcceptableValueRange<int>(0, 100)));
            offerLow = Config.Bind("2. Customers", "Lowest offer", 85, new ConfigDescription("Offers start at this many percent of the market price.", new AcceptableValueRange<int>(30, 150)));
            offerHigh = Config.Bind("2. Customers", "Highest offer", 115, new ConfigDescription("Offers go up to this many percent of the market price. An offer is always below your price.", new AcceptableValueRange<int>(50, 200)));
            accept = Config.Bind("3. Your rules", "Lowest price you accept", 100, new ConfigDescription("In percent of the market price. Offers below it are refused.", new AcceptableValueRange<int>(50, 300)));
            discount = Config.Bind("3. Your rules", "Largest discount you give", 50, new ConfigDescription("In percent of your own price. Offers that would take off more are refused.", new AcceptableValueRange<int>(1, 95)));
            worth = Config.Bind("3. Your rules", "Only cards worth at least", 1f, new ConfigDescription("Market price from which customers haggle at all.", new AcceptableValueRange<float>(0f, 100000f)));
            show = Config.Bind("4. Display", "Show haggled sales", true, "Shows a short line at the lower left for every haggled sale.");
            seconds = Config.Bind("4. Display", "Seconds a line stays", 7, new ConfigDescription("", new AcceptableValueRange<int>(2, 30)));
            new Harmony("tikiz.tcg.haggle").PatchAll(typeof(Patches));
            Logger.LogInfo("Tikiz Haggle ready");
        }

        private static bool German()
        {
            string lang = Me.language.Value;
            return lang == "Deutsch" || (lang == "Auto" && (I2.Loc.LocalizationManager.CurrentLanguage ?? "").IndexOf("German", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static string Name(CardData card)
        {
            try
            {
                MonsterData m = InventoryBase.GetMonsterData(card.monsterType);
                string n = m != null ? m.GetName() : null;
                return string.IsNullOrEmpty(n) ? card.monsterType.ToString() : n;
            }
            catch (Exception) { return card.monsterType.ToString(); }
        }

        // Called after a customer looked at a card and did not take it. Returns the price to try again with, or 0.
        internal float Offer(CardData card, float asked, float market)
        {
            if (!on.Value || card == null || asked <= 0f || market <= 0f) return 0f;
            NewDay();
            // A card at or below the market price was not left for its price
            if (asked <= market || market < worth.Value) return 0f;
            if (UnityEngine.Random.Range(0, 100) >= hagglers.Value) return 0f;
            int low = Mathf.Min(offerLow.Value, offerHigh.Value), high = Mathf.Max(offerLow.Value, offerHigh.Value);
            float offer = Mathf.Min(market * UnityEngine.Random.Range((float)low, (float)high) / 100f, asked * 0.97f);
            offer = Mathf.Floor(offer * 100f) / 100f;
            float floor = Mathf.Max(market * accept.Value / 100f, asked * (100 - discount.Value) / 100f);
            if (offer <= 0f || offer < floor)
            {
                refused++;
                Logger.LogInfo("Offer refused: " + Name(card) + ", offered " + offer.ToString("0.00", Inv) + ", your price " + asked.ToString("0.00", Inv) + ", market " + market.ToString("0.00", Inv) + ", your limit " + floor.ToString("0.00", Inv));
                return 0f;
            }
            return offer;
        }

        internal void Sold(CardData card, float price, float asked, float market)
        {
            deals++;
            taken += price;
            given += asked - price;
            string name = Name(card);
            Logger.LogInfo("Haggled: " + name + " goes for " + price.ToString("0.00", Inv) + " instead of " + asked.ToString("0.00", Inv) + ", market " + market.ToString("0.00", Inv));
            if (!show.Value) return;
            string line = German()
                ? "Gehandelt: " + name + " für " + GameInstance.GetPriceString(price) + " statt " + GameInstance.GetPriceString(asked) + " (Markt " + GameInstance.GetPriceString(market) + ")"
                : "Haggled: " + name + " for " + GameInstance.GetPriceString(price) + " instead of " + GameInstance.GetPriceString(asked) + " (market " + GameInstance.GetPriceString(market) + ")";
            lines.Add(line);
            until.Add(Time.unscaledTime + seconds.Value);
            while (lines.Count > 4) { lines.RemoveAt(0); until.RemoveAt(0); }
        }

        internal void NoDeal(CardData card, float price)
        {
            Logger.LogInfo("No deal: " + Name(card) + " at " + price.ToString("0.00", Inv) + ", the customer did not take it after all");
        }

        // The customer looks at the same card once more, this time at the agreed price
        internal static void TakeAgain(Customer customer) { Take.Invoke(customer, null); }

        private float warned;
        internal void Warn(Exception e)
        {
            if (Time.unscaledTime < warned) return;
            warned = Time.unscaledTime + 30f;
            Logger.LogWarning("Haggle: " + e);
        }

        // One line in the log per day with what the haggling brought
        private void NewDay()
        {
            int now = CPlayerData.m_CurrentDay;
            if (now == day) return;
            if (day >= 0 && (deals > 0 || refused > 0))
                Logger.LogInfo("Day " + (day + 1) + ": " + deals + " haggled sales for " + taken.ToString("0.00", Inv) + ", " + given.ToString("0.00", Inv) + " given off your prices, " + refused + " offers refused");
            day = now;
            deals = refused = 0;
            taken = given = 0f;
        }

        private void OnGUI()
        {
            if (lines.Count == 0) return;
            for (int i = lines.Count - 1; i >= 0; i--)
                if (Time.unscaledTime > until[i]) { lines.RemoveAt(i); until.RemoveAt(i); }
            if (lines.Count == 0 || !on.Value) return;
            if (box == null || dark == null)
            {
                dark = new Texture2D(1, 1); dark.SetPixel(0, 0, new Color(0.04f, 0.05f, 0.075f, 0.9f)); dark.Apply(); dark.hideFlags = HideFlags.HideAndDontSave;
                blue = new Texture2D(1, 1); blue.SetPixel(0, 0, new Color(0.28f, 0.77f, 1f, 1f)); blue.Apply(); blue.hideFlags = HideFlags.HideAndDontSave;
                box = new GUIStyle(GUI.skin.box);
                box.normal.background = dark;
                text = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = false };
                text.normal.textColor = new Color(0.91f, 0.93f, 0.95f);
            }
            float k = Screen.height / 1080f;
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(k, k, 1f));
            float width = 0f;
            foreach (string l in lines) width = Mathf.Max(width, text.CalcSize(new GUIContent(l)).x);
            float h = 16f + lines.Count * 28f;
            Rect r = new Rect(40f, 1080f - 190f - h, width + 44f, h);
            GUI.Box(r, GUIContent.none, box);
            GUI.DrawTexture(new Rect(r.x, r.y, 5f, r.height), blue);
            for (int i = 0; i < lines.Count; i++) GUI.Label(new Rect(r.x + 22f, r.y + 8f + i * 28f, width + 10f, 28f), lines[i], text);
            GUI.matrix = old;
        }
    }

    [HarmonyPatch]
    internal static class Patches
    {
        [HarmonyPatch(typeof(CPlayerData), "GetCardPrice")]
        [HarmonyPostfix]
        private static void Price(CardData cardData, ref float __result)
        {
            if (Plugin.DealCard != null && ReferenceEquals(cardData, Plugin.DealCard)) __result = Plugin.DealPrice;
        }

        [HarmonyPatch(typeof(Customer), "TakeCardFromShelf")]
        [HarmonyPrefix]
        private static void Before(List<InteractableCard3d> ___m_CardInBagList, out int __state)
        {
            __state = ___m_CardInBagList != null ? ___m_CardInBagList.Count : -1;
        }

        [HarmonyPatch(typeof(Customer), "TakeCardFromShelf")]
        [HarmonyPostfix]
        private static void After(Customer __instance, InteractableCardCompartment ___m_CurrentCardCompartment, List<InteractableCard3d> ___m_CardInBagList, ref int ___m_FailFindItemAttemptCount, int __state)
        {
            if (Plugin.Busy || Plugin.Me == null || __state < 0 || ___m_CardInBagList == null) return;
            // The customer took the card at your price, nothing to haggle about
            if (___m_CardInBagList.Count != __state) return;
            try
            {
                InteractableCardCompartment place = ___m_CurrentCardCompartment;
                if (place == null || place.m_StoredCardList == null || place.m_StoredCardList.Count == 0 || place.IsSettingPrice()) return;
                InteractableCard3d shown = place.m_StoredCardList[0];
                if (shown == null || !shown.IsDisplayedOnShelf()) return;
                CardData card = shown.m_Card3dUI.m_CardUI.GetCardData();
                if (card == null) return;
                float asked = CPlayerData.GetCardPrice(card), market = CPlayerData.GetCardMarketPrice(card);
                float offer = Plugin.Me.Offer(card, asked, market);
                if (offer <= 0f) return;
                Plugin.Busy = true;
                Plugin.DealCard = card;
                Plugin.DealPrice = offer;
                try { Plugin.TakeAgain(__instance); }
                finally { Plugin.DealCard = null; Plugin.Busy = false; }
                if (___m_CardInBagList.Count > __state)
                {
                    // The first look counted as a failed attempt, the sale takes that back
                    if (___m_FailFindItemAttemptCount > 0) ___m_FailFindItemAttemptCount--;
                    Plugin.Me.Sold(card, offer, asked, market);
                }
                else Plugin.Me.NoDeal(card, offer);
            }
            catch (Exception e)
            {
                Plugin.DealCard = null;
                Plugin.Busy = false;
                Plugin.Me.Warn(e);
            }
        }
    }
}
