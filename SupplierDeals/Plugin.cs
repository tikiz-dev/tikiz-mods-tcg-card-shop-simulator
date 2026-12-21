using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace Tikiz.Tcg.SupplierDeals
{
    // Every day the supplier puts a few goods on offer. The lower price is what the restock app shows and charges,
    // because it comes out of the game's own cost function. Nothing is stored: the deals follow from the shop name and the day.
    [BepInPlugin("tikiz.tcg.supplierdeals", "Tikiz Supplier Deals", "1.7.0.3")]
    [BepInDependency("com.qolmods.shopos", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly FieldInfo FinishLoading = AccessTools.Field(typeof(LightManager), "m_FinishLoading");

        internal static Plugin Me;
        // Today's deals: goods and percent off
        internal static readonly Dictionary<EItemType, int> Deals = new Dictionary<EItemType, int>();
        // While the game works out its own base prices the deals stay out of it
        internal static bool Quiet;

        private ConfigEntry<bool> on, toast, shelves, tablet;
        private ConfigEntry<int> count, low, high;
        private ConfigEntry<string> language;
        private ConfigEntry<KeyboardShortcut> key;

        private LightManager clock;
        private float next, messageUntil;
        private int day = -1;
        private string shop = "", message = "";
        private bool said;
        private GUIStyle box, text;
        private Texture2D dark, orange;

        private void Awake()
        {
            Me = this;
            on = Config.Bind("1. General", "Enabled", true, "Switches the whole mod on or off.");
            language = Config.Bind("1. General", "Language", "Auto", new ConfigDescription("Auto follows the language of the game.", new AcceptableValueList<string>("Auto", "English", "Deutsch")));
            key = Config.Bind("1. General", "Key for the deals of the day", new KeyboardShortcut(KeyCode.F8), "Shows the message with today's deals again.");
            count = Config.Bind("2. Deals", "Deals per day", 2, new ConfigDescription("How many goods are on offer each day.", new AcceptableValueRange<int>(1, 6)));
            low = Config.Bind("2. Deals", "Smallest discount", 10, new ConfigDescription("In percent of the supplier's price.", new AcceptableValueRange<int>(1, 90)));
            high = Config.Bind("2. Deals", "Largest discount", 30, new ConfigDescription("In percent of the supplier's price.", new AcceptableValueRange<int>(1, 90)));
            shelves = Config.Bind("2. Deals", "First deal for goods you sell", true, "The first deal of the day is for something that stands on your shelves, if there is anything. The others can be any goods you have a license for.");
            toast = Config.Bind("3. Display", "Message at the start of the day", true, "Shows today's deals for a few seconds each morning.");
            tablet = Config.Bind("3. Display", "Tile on the ShopOS tablet", true, "Only if the mod QOL ShopOS is installed: a tile on its tablet shows the deals of the day again. Needs a restart. The key works either way.");
            on.SettingChanged += (s, e) => day = -1;
            count.SettingChanged += (s, e) => day = -1;
            new Harmony("tikiz.tcg.supplierdeals").PatchAll(typeof(Patches));
            Logger.LogInfo("Tikiz Supplier Deals ready");
        }

        private void Start()
        {
            ShopTablet.Add(Logger, tablet.Value, "tikiz.tcg.supplierdeals", "Supplier Deals", TilePixel, () => { if (Deals.Count > 0) messageUntil = Time.unscaledTime + 12f; }, () => on.Value, new Color(0.16f, 0.6f, 0.34f, 1f));
        }

        // A percent sign
        private static bool TilePixel(int x, int y)
        {
            float a = Mathf.Sqrt((x - 84f) * (x - 84f) + (y - 180f) * (y - 180f)), b = Mathf.Sqrt((x - 172f) * (x - 172f) + (y - 76f) * (y - 76f));
            bool rings = (a >= 20f && a < 36f) || (b >= 20f && b < 36f);
            bool bar = y >= 48 && y < 208 && Mathf.Abs((x - 72f) * 144f - (y - 56f) * 112f) / 182.4f <= 10f;
            return rings || bar;
        }

        private void Update()
        {
            if (Deals.Count > 0 && key.Value.IsDown()) messageUntil = Time.unscaledTime + 10f;
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            try { Tick(); }
            catch (Exception e) { next = Time.unscaledTime + 10f; Logger.LogWarning("Supplier Deals: " + e); }
        }

        private void Tick()
        {
            if (clock == null) clock = FindAnyObjectByType<LightManager>();
            bool inShop = clock != null && (bool)FinishLoading.GetValue(clock);
            if (!inShop || !on.Value)
            {
                if (Deals.Count > 0) { Deals.Clear(); Logger.LogInfo(on.Value ? "Left the shop, deals cleared" : "Switched off, the supplier's prices are the game's own again"); }
                day = -1;
                if (!inShop && !said) { said = true; Logger.LogInfo("Not in a shop yet"); }
                return;
            }
            said = false;
            string name = (CPlayerData.PlayerName ?? "").Trim();
            if (CPlayerData.m_CurrentDay == day && name == shop) return;
            day = CPlayerData.m_CurrentDay;
            shop = name;
            Roll();
        }

        private static bool German()
        {
            string lang = Me.language.Value;
            return lang == "Deutsch" || (lang == "Auto" && (I2.Loc.LocalizationManager.CurrentLanguage ?? "").IndexOf("German", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static string Name(EItemType type)
        {
            ItemData d = InventoryBase.GetItemData(type);
            string n = d != null ? d.GetName() : null;
            return string.IsNullOrEmpty(n) ? type.ToString() : n;
        }

        // The same shop on the same day always gets the same deals, so loading a save does not reshuffle them
        private void Roll()
        {
            Deals.Clear();
            List<EItemType> licensed = new List<EItemType>();
            List<RestockData> all = CSingleton<InventoryBase>.Instance.m_StockItemData_SO.m_RestockDataList;
            for (int i = 0; i < all.Count; i++)
            {
                EItemType t = all[i].itemType;
                if (t == EItemType.None || licensed.Contains(t) || !CPlayerData.GetIsItemLicenseUnlocked(i)) continue;
                if (Cost(t) <= 0f) continue;
                licensed.Add(t);
            }
            // Goods added by other mods (new card packs) are often not in the game's restock list or its licenses, and mods that
            // remove the original goods leave little there (seen 17.12.2026: only one good left, so only one deal a day).
            // Whatever stands on the shelves and has a supplier price counts as well.
            int own = licensed.Count;
            foreach (EItemType t in ShelfManager.GetItemTypeListOnShelf())
                if (t != EItemType.None && !licensed.Contains(t) && Cost(t) > 0f) licensed.Add(t);
            if (licensed.Count > own) Logger.LogInfo("Day " + (day + 1) + ": " + (licensed.Count - own) + " goods from the shelves added (not in the game's own list)");
            if (licensed.Count == 0) { Logger.LogInfo("Day " + (day + 1) + ": no licensed goods yet, no deals"); message = ""; return; }
            int seed = 23;
            foreach (char c in shop) seed = seed * 31 + c;
            System.Random rng = new System.Random(seed * 7 + day * 7919);
            int lo = Mathf.Min(low.Value, high.Value), hi = Mathf.Max(low.Value, high.Value);
            List<EItemType> sold = new List<EItemType>();
            if (shelves.Value)
                foreach (EItemType t in ShelfManager.GetItemTypeListOnShelf())
                    if (licensed.Contains(t) && !sold.Contains(t)) sold.Add(t);
            List<string> parts = new List<string>(), log = new List<string>();
            int want = Mathf.Min(count.Value, licensed.Count);
            if (want < count.Value) Logger.LogInfo("Day " + (day + 1) + ": only " + licensed.Count + " goods with a supplier price, so " + want + " deal(s) instead of " + count.Value);
            for (int n = 0; n < want; n++)
            {
                List<EItemType> pool = n == 0 && sold.Count > 0 ? sold : licensed;
                EItemType pick = EItemType.None;
                for (int tries = 0; tries < 40 && pick == EItemType.None; tries++)
                {
                    EItemType t = pool[rng.Next(pool.Count)];
                    if (!Deals.ContainsKey(t)) pick = t;
                }
                if (pick == EItemType.None) continue;
                // Discounts in steps of five look like real offers
                int pct = Mathf.Clamp(Mathf.RoundToInt(rng.Next(lo, hi + 1) / 5f) * 5, lo, hi);
                float before = RestockManager.GetItemCost(pick);
                Deals[pick] = pct;
                float after = RestockManager.GetItemCost(pick);
                parts.Add(Name(pick) + " −" + pct + " %");
                log.Add(Name(pick) + " " + before.ToString("0.00", Inv) + " -> " + after.ToString("0.00", Inv) + " (" + pct + " %)");
            }
            message = (German() ? "Angebote deines Lieferanten heute: " : "Supplier deals today: ") + string.Join(", ", parts.ToArray())
                + (German() ? ". Bestellen wie immer in der Bestell-App." : ". Order as usual in the restock app.");
            messageUntil = toast.Value ? Time.unscaledTime + 12f : 0f;
            Logger.LogInfo("Day " + (day + 1) + " deals: " + string.Join(", ", log.ToArray()));
        }

        // The game reads its price lists by the number of the good: a good of another mod can lie outside them
        private static float Cost(EItemType t)
        {
            try { return RestockManager.GetItemCost(t); }
            catch (Exception) { return 0f; }
        }

        internal static float Price(EItemType type, float price)
        {
            int pct;
            if (Quiet || !Deals.TryGetValue(type, out pct)) return price;
            return Mathf.Round(price * (100 - pct)) / 100f;
        }

        private void OnGUI()
        {
            if (message.Length == 0 || Time.unscaledTime > messageUntil || Deals.Count == 0 || ShopTablet.Up) return;
            if (box == null || dark == null)
            {
                dark = new Texture2D(1, 1); dark.SetPixel(0, 0, new Color(0.04f, 0.05f, 0.075f, 0.96f)); dark.Apply(); dark.hideFlags = HideFlags.HideAndDontSave;
                orange = new Texture2D(1, 1); orange.SetPixel(0, 0, new Color(1f, 0.6f, 0.27f, 1f)); orange.Apply(); orange.hideFlags = HideFlags.HideAndDontSave;
                box = new GUIStyle(GUI.skin.box);
                box.normal.background = dark;
                text = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true };
                text.normal.textColor = new Color(0.91f, 0.93f, 0.95f);
            }
            float k = Screen.height / 1080f;
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(k, k, 1f));
            float width = Screen.width / k;
            GUIContent c = new GUIContent(message);
            float w = Mathf.Min(900f, width - 80f);
            float h = text.CalcHeight(c, w - 52f) + 32f;
            // Below the place where Tikiz Rival Shop shows its morning message, so both can be read
            Rect r = new Rect((width - w) / 2f, 210f, w, h);
            GUI.Box(r, GUIContent.none, box);
            GUI.DrawTexture(new Rect(r.x, r.y, 6f, r.height), orange);
            GUI.Label(new Rect(r.x + 26f, r.y + 16f, w - 52f, h - 32f), c, text);
            GUI.matrix = old;
        }
    }

    [HarmonyPatch]
    internal static class Patches
    {
        [HarmonyPatch(typeof(RestockManager), "GetItemCost")]
        [HarmonyPostfix]
        private static void Cost(EItemType itemType, ref float __result)
        {
            if (Plugin.Deals.Count > 0) __result = Plugin.Price(itemType, __result);
        }

        [HarmonyPatch(typeof(RestockManager), "Init")]
        [HarmonyPrefix]
        private static void InitIn() { Plugin.Quiet = true; }

        [HarmonyPatch(typeof(RestockManager), "Init")]
        [HarmonyFinalizer]
        private static void InitOut() { Plugin.Quiet = false; }
    }
}
