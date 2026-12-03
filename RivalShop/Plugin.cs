using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace Tikiz.Tcg.RivalShop
{
    // A second card shop in town. Every week it makes a move that changes how many customers come and what prices they accept.
    // The daily numbers of the game decide who wins market share. Nothing is added to the save, the mod keeps its own file per save slot.
    [BepInPlugin("tikiz.tcg.rivalshop", "Tikiz Rival Shop", "1.7.0.2")]
    [BepInDependency("com.qolmods.shopos", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed partial class Plugin : BaseUnityPlugin
    {
        private static readonly FieldInfo FinishLoading = AccessTools.Field(typeof(LightManager), "m_FinishLoading");
        private static readonly FieldInfo ReportActive = AccessTools.Field(typeof(EndOfDayReportScreen), "m_IsActive");
        private static readonly string[] Names = { "Card Cove", "Deck and Dice", "The Foil Den", "Mint Condition", "Topdeck Corner", "Sleeve City", "Critical Pull", "Booster Barn" };

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        internal static Plugin Me;
        // What a customer is looking at while the game asks for the chance to buy
        internal static Group Looking = Group.None;
        // The numbers the game itself worked out, before the rival changes them
        internal static int BaseMax;
        internal static float BaseTime;
        internal static bool HaveBase;
        // How often a customer's price check was shifted today, for the log
        internal static int Shifted;

        private ConfigEntry<bool> on, toast, tablet;
        private float openUntil;
        private ConfigEntry<string> rivalName, language, skill;
        private ConfigEntry<int> strength;
        private ConfigEntry<KeyboardShortcut> key;

        private LightManager clock;
        private InteractionPlayerController player;
        private EndOfDayReportScreen report;
        private CustomerManager customers;
        private State state;
        private string file = "";
        private string shop = "";
        private int seed;
        private float next, applied = -1f;
        private bool said;
        // The last numbers seen of the running day, taken before the game clears them
        private int seenVisited, seenUnhappy;
        private float seenEarn;

        private void Awake()
        {
            Me = this;
            on = Config.Bind("1. General", "Enabled", true, "Switches the whole mod on or off. Off: customers and prices are exactly as in the game.");
            key = Config.Bind("1. General", "Key for the rival window", new KeyboardShortcut(KeyCode.F9), "Opens and closes the window with the rival's move, the market share and your answers.");
            rivalName = Config.Bind("1. General", "Name of the rival", "", "Leave empty for a name picked per save slot.");
            language = Config.Bind("1. General", "Language", "Auto", new ConfigDescription("Auto follows the language of the game.", new AcceptableValueList<string>("Auto", "English", "Deutsch")));
            skill = Config.Bind("2. Difficulty", "Rival", "Normal", new ConfigDescription("How well the rival serves its customers. You win market share on days when you serve yours better.", new AcceptableValueList<string>("Easy", "Normal", "Hard")));
            strength = Config.Bind("2. Difficulty", "Strength of the effects", 100, new ConfigDescription("How strongly the rival's moves and the market share change your customers and the prices they accept, in percent. 0 keeps the game as it is and only shows the story.", new AcceptableValueRange<int>(0, 200)));
            toast = Config.Bind("3. Display", "Message at the start of the day", true, "Shows the rival's move and the market share for a few seconds each morning.");
            tablet = Config.Bind("3. Display", "Tile on the ShopOS tablet", true, "Only if the mod QOL ShopOS is installed: puts the rival window on its tablet as an app. Needs a restart. The key works either way.");
            on.SettingChanged += (s, e) => applied = -1f;
            strength.SettingChanged += (s, e) => applied = -1f;
            new Harmony("tikiz.tcg.rivalshop").PatchAll(typeof(Patches));
            Logger.LogInfo("Tikiz Rival Shop ready");
        }

        private void Start()
        {
            ShopTablet.Add(Logger, tablet.Value, "tikiz.tcg.rivalshop", "Rival Shop", TilePixel, () => { if (on.Value) openUntil = Time.unscaledTime + 3f; }, () => on.Value, new Color(0.84f, 0.36f, 0.16f, 1f));
        }

        // Two shop fronts side by side: yours filled, the rival's as an outline
        private static bool TilePixel(int x, int y)
        {
            bool mine = (x >= 36 && x < 116 && y >= 48 && y < 128 && !(x >= 64 && x < 88 && y < 96)) || (y >= 128 && y < 180 && Mathf.Abs(x - 76) <= 180 - y);
            bool wall = x >= 140 && x < 220 && y >= 48 && y < 128 && !(x >= 152 && x < 208 && y >= 60 && y < 128);
            bool roof = y >= 128 && y < 180 && Mathf.Abs(x - 180) <= 180 - y && !(y >= 140 && Mathf.Abs(x - 180) <= 162 - y);
            return mine || wall || roof;
        }

        private void Update()
        {
            if (state != null && key.Value.IsDown()) Toggle();
            // The tablet closes first and the game needs a moment to be back in the shop
            if (openUntil > 0f) { if (open || Time.unscaledTime > openUntil) openUntil = 0f; else if (state != null) Toggle(); }
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            try { Tick(); }
            catch (Exception e) { next = Time.unscaledTime + 10f; Logger.LogWarning("Rival Shop: " + e); }
        }

        // The singletons of the game create themselves when asked for, so outside a shop nobody may ask
        private bool InShop()
        {
            if (clock == null || player == null || customers == null)
            {
                clock = FindAnyObjectByType<LightManager>();
                player = FindAnyObjectByType<InteractionPlayerController>();
                customers = FindAnyObjectByType<CustomerManager>();
                report = FindAnyObjectByType<EndOfDayReportScreen>();
                if (clock == null || player == null || customers == null) return false;
            }
            return (bool)FinishLoading.GetValue(clock);
        }

        private void Tick()
        {
            // Switched off: the game's own numbers come back and nothing is counted or written
            if (!on.Value)
            {
                if (state == null) return;
                if (open) Close();
                if (customers != null && HaveBase && applied >= 0f) { customers.m_CustomerCountMax = BaseMax; customers.m_TimePerCustomer = BaseTime; }
                Store(); state = null; applied = -1f;
                Logger.LogInfo("Switched off, customers and prices are the game's own again");
                return;
            }
            if (!InShop())
            {
                if (state != null) { Store(); state = null; open = false; applied = -1f; HaveBase = false; }
                if (!said) { said = true; Logger.LogInfo("Not in a shop yet"); }
                return;
            }
            said = false;
            string lang = language.Value;
            T.German = lang == "Deutsch" || (lang == "Auto" && (I2.Loc.LocalizationManager.CurrentLanguage ?? "").IndexOf("German", StringComparison.OrdinalIgnoreCase) >= 0);
            if (state == null) Begin();
            else if (ShopKey() != shop)
            {
                shop = ShopKey();
                file = Path.Combine(Paths.ConfigPath, "tikiz.tcg.rivalshop." + shop + ".txt");
                Store();
                Logger.LogInfo("Shop renamed, the rival moves to " + shop);
            }
            int day = CPlayerData.m_CurrentDay;
            if (state.Day != day) NewDay(day);
            Sample();
            if (open && (!Calm() || Reading())) Close();
            Apply();
        }

        private void Begin()
        {
            shop = ShopKey();
            seed = 17;
            foreach (char c in shop) seed = seed * 31 + c;
            file = Path.Combine(Paths.ConfigPath, "tikiz.tcg.rivalshop." + shop + ".txt");
            state = State.Load(file);
            // Day 1 with a file from a later day means a new game was started under the same shop name
            if (state != null && CPlayerData.m_CurrentDay == 0 && state.Day > 0) { Logger.LogInfo("New game for " + shop + ", the rival starts over"); state = null; }
            bool fresh = state == null;
            if (fresh) state = new State();
            if (state.Name.Length == 0) state.Name = Names[new System.Random(seed).Next(Names.Length)];
            seenVisited = seenUnhappy = 0; seenEarn = 0f;
            applied = -1f;
            Logger.LogInfo("Shop loaded, " + shop + ", day " + (CPlayerData.m_CurrentDay + 1) + ", rival " + Rival + (fresh ? " (new)" : ", market share " + state.Share.ToString("0.0", Inv)));
            // A shop loaded in the middle of a day it already knows gets the morning message again
            if (!fresh && state.Day == CPlayerData.m_CurrentDay) Morning(state.Day);
        }

        // The file follows the name of the shop. The game copies every loaded slot into its automatic slot,
        // so a slot number would split one shop over two files.
        private static string ShopKey()
        {
            string name = (CPlayerData.PlayerName ?? "").Trim().ToLowerInvariant();
            System.Text.StringBuilder b = new System.Text.StringBuilder();
            foreach (char c in name)
            {
                if (b.Length >= 40) break;
                b.Append(char.IsLetterOrDigit(c) ? c : '_');
            }
            return b.Length == 0 ? "shop" : b.ToString();
        }

        internal string Rival { get { return rivalName.Value.Trim().Length > 0 ? rivalName.Value.Trim() : state.Name; } }
        private float Power { get { return on.Value ? strength.Value / 100f : 0f; } }

        private void Store()
        {
            try { state.Save(file); }
            catch (Exception e) { Logger.LogWarning("Rival Shop could not save " + file + ": " + e.Message); }
        }

        // Keeps the numbers of the running day. The game clears them when the next day starts, so the last ones seen count.
        private void Sample()
        {
            GameReportDataCollect r = CPlayerData.m_GameReportDataCollect;
            if (r.customerVisited < seenVisited) return;
            seenVisited = r.customerVisited;
            seenUnhappy = r.customerDisatisfied;
            seenEarn = r.totalItemEarning + r.totalCardEarning + r.totalPlayTableEarning;
        }

        private void NewDay(int day)
        {
            bool first = state.Day < 0;
            // Only a day that really just ended is scored. Loading an older or a much newer save only moves the calendar.
            if (!first && day == state.Day + 1) Score(state.Day);
            state.Day = day;
            seenVisited = seenUnhappy = 0; seenEarn = 0f;
            int week = day / 7;
            if (week != state.Week)
            {
                string result = !first && week == state.Week + 1 ? WeekResult() : "";
                StartWeek(week);
                if (first) Say(T.S("t.new", Rival) + "\n" + Describe(state.Now, day) + "\n" + T.S("t.key", key.Value), 16f);
                else if (result.Length > 0) Say(result + "\n" + Describe(state.Now, day), 16f);
                else Morning(day);
            }
            else Morning(day);
            applied = -1f;
            Store();
        }

        private void Morning(int day)
        {
            int mine = Mathf.RoundToInt(state.Share);
            string head = ClosedOn(day) ? T.S("t.closedToday", Rival) : Describe(state.Now, day);
            Say(head + "\n" + T.S("t.share", mine, Rival, 100 - mine) + " " + T.S("t.key", key.Value), 10f);
        }

        private float Bench(int day)
        {
            float b = skill.Value == "Easy" ? 0.70f : skill.Value == "Hard" ? 0.88f : 0.80f;
            b += (float)(new System.Random(seed * 31 + day * 7919).NextDouble() * 0.10 - 0.05);
            if (state.Now.Kind == Kind.PriceCut) b += 0.03f;
            if (state.Now.Kind == Kind.Shortage) b -= 0.05f;
            // The further ahead the player is, the harder the rival tries, and the other way round
            b += (state.Share - 50f) / 50f * 0.12f;
            return Mathf.Clamp(b, 0.4f, 0.95f);
        }

        private void Score(int day)
        {
            if (seenVisited < 10) { Logger.LogInfo("Day " + (day + 1) + ": too few visitors (" + seenVisited + "), market share stays at " + state.Share.ToString("0.0", Inv)); return; }
            float happy = 1f - (float)seenUnhappy / seenVisited;
            float bench = Bench(day);
            float delta = Mathf.Clamp((happy - bench) * 20f, -2.5f, 2.5f);
            if (ClosedOn(day)) { bench = 0f; delta = Mathf.Max(delta, 1.5f); }
            if (day <= state.AdUntil) delta += 0.5f;
            state.Share = Mathf.Clamp(state.Share + delta, 5f, 95f);
            state.WeekEarn += seenEarn;
            state.WeekDays++;
            state.History.Add(new DayLine { Day = day, Happy = Mathf.RoundToInt(happy * 100f), Bench = Mathf.RoundToInt(bench * 100f), Delta = delta });
            while (state.History.Count > 7) state.History.RemoveAt(0);
            Logger.LogInfo("Day " + (day + 1) + ": " + seenVisited + " visitors, " + Mathf.RoundToInt(happy * 100f) + " % served, rival " + Mathf.RoundToInt(bench * 100f) + " %, market share " + delta.ToString("+0.0;-0.0", Inv) + " to " + state.Share.ToString("0.0", Inv) + ", price checks shifted " + Shifted);
            Shifted = 0;
        }

        private string WeekResult()
        {
            if (state.WeekDays < 3) return "";
            float diff = state.Share - state.WeekStart;
            // A clear lead cannot grow much any more, so holding it counts as a won week too
            bool held = state.Share >= 75f && diff > -1f;
            state.ResDiff = diff;
            state.ResBonus = 0f;
            if (diff >= 1f || held)
            {
                float bonus = Mathf.Max(10f, Mathf.Round(state.WeekEarn * 0.04f));
                CEventManager.QueueEvent(new CEventPlayer_AddCoin(bonus));
                state.ResKind = diff >= 1f ? "win" : "hold";
                state.ResBonus = bonus;
                Logger.LogInfo("Week " + (state.Week + 1) + (diff >= 1f ? " won, " : " held, ") + diff.ToString("+0.0;-0.0", Inv) + " points, bonus " + bonus.ToString("0.00", Inv));
            }
            else if (diff <= -1f)
            {
                state.ResKind = "lose";
                Logger.LogInfo("Week " + (state.Week + 1) + " lost, " + diff.ToString("0.0", Inv) + " points");
            }
            else
            {
                state.ResKind = "draw";
                Logger.LogInfo("Week " + (state.Week + 1) + " drawn");
            }
            return ResultText();
        }

        internal string ResultText()
        {
            string points = state.ResDiff.ToString("+0.0;-0.0");
            switch (state.ResKind)
            {
                case "win": return T.S("r.win", Rival, points, GameInstance.GetPriceString((double)state.ResBonus));
                case "hold": return T.S("r.hold", Rival, GameInstance.GetPriceString((double)state.ResBonus));
                case "lose": return T.S("r.lose", Rival, points);
                case "draw": return T.S("r.draw", Rival);
                default: return "";
            }
        }

        private void StartWeek(int week)
        {
            state.Week = week;
            state.WeekStart = state.Share;
            state.WeekEarn = 0f;
            state.WeekDays = 0;
            state.Now = state.HasNext ? Fit(state.Next) : Roll(state.Now.Kind);
            state.Next = Roll(state.Now.Kind);
            state.HasNext = true;
            state.Scouted = false;
            Logger.LogInfo("Week " + (week + 1) + ": rival move " + state.Now + ", next " + state.Next);
        }

        // The groups the shop really sells, so a move never talks about something the player does not have
        private List<Group> Sold()
        {
            List<Group> list = new List<Group>();
            try
            {
                foreach (EItemType type in ShelfManager.GetItemTypeListOnShelf())
                {
                    Group g = GroupOf(type);
                    if (g != Group.None && !list.Contains(g)) list.Add(g);
                }
                ShelfManager shelves = FindAnyObjectByType<ShelfManager>();
                if (shelves != null)
                {
                    if (shelves.m_CardShelfList.Count > 0) list.Add(Group.Cards);
                    if (shelves.m_PlayTableList.Count > 0) list.Add(Group.Tables);
                }
            }
            catch (Exception e) { Logger.LogWarning("Rival Shop could not read the shelves: " + e.Message); }
            if (list.Count == 0) list.Add(Group.Packs);
            return list;
        }

        internal static Group GroupOf(EItemType type)
        {
            if (type == EItemType.None) return Group.None;
            ItemData data = InventoryBase.GetItemData(type);
            if (data == null) return Group.None;
            switch (data.category)
            {
                case EItemCategory.TCG: return Group.Packs;
                case EItemCategory.Deckbox:
                case EItemCategory.Dice:
                case EItemCategory.Sleeve:
                case EItemCategory.Playmat: return Group.Accessories;
                case EItemCategory.Manga:
                case EItemCategory.Figurine:
                case EItemCategory.Boardgame: return Group.Collectibles;
                default: return Group.None;
            }
        }

        private Move Roll(Kind last)
        {
            List<Group> sold = Sold();
            for (int tries = 0; tries < 20; tries++)
            {
                int n = UnityEngine.Random.Range(0, 100);
                Kind k = n < 15 ? Kind.Quiet : n < 43 ? Kind.PriceCut : n < 70 ? Kind.Shortage : n < 88 ? Kind.Ads : Kind.Closed;
                if (k == last) continue;
                Group g = k == Kind.PriceCut || k == Kind.Shortage ? sold[UnityEngine.Random.Range(0, sold.Count)] : Group.None;
                return new Move(k, g);
            }
            return new Move(Kind.Quiet, Group.None);
        }

        // A move planned last week may be about goods the player stopped selling since
        private Move Fit(Move m)
        {
            if (m.Kind != Kind.PriceCut && m.Kind != Kind.Shortage) return m;
            List<Group> sold = Sold();
            if (!sold.Contains(m.Group)) m.Group = sold[UnityEngine.Random.Range(0, sold.Count)];
            return m;
        }

        private bool ClosedOn(int day)
        {
            int d = day % 7;
            return state.Now.Kind == Kind.Closed && day / 7 == state.Week && d >= 2 && d <= 4;
        }

        private bool AdsAnswered { get { return state.AdWeek == state.Week; } }

        internal string Describe(Move m, int day)
        {
            int pct = Mathf.RoundToInt(10f * Mathf.Max(Power, 0.0001f));
            int week = day / 7;
            switch (m.Kind)
            {
                case Kind.PriceCut: return T.S("m.PriceCut", Rival, T.S("g." + m.Group), pct);
                case Kind.Shortage: return T.S("m.Shortage", Rival, T.S("g." + m.Group), pct);
                case Kind.Ads: return T.S(week == state.Week && AdsAnswered ? "m.AdsAnswered" : "m.Ads", Rival);
                case Kind.Closed: return T.S("m.Closed", Rival, week * 7 + 3, week * 7 + 5);
                default: return T.S("m.Quiet", Rival);
            }
        }

        // How many customers come compared to the game's own number, 1 is unchanged
        internal float Crowd()
        {
            if (state == null) return 1f;
            float p = Power;
            if (p <= 0f) return 1f;
            int day = CPlayerData.m_CurrentDay;
            float f = 1f + (state.Share - 50f) / 50f * 0.20f * p;
            if (state.Now.Kind == Kind.Shortage) f *= 1f + 0.10f * p;
            if (state.Now.Kind == Kind.Ads && !AdsAnswered) f *= 1f - 0.15f * p;
            if (ClosedOn(day)) f *= 1f + 0.25f * p;
            if (day <= state.AdUntil) f *= 1.15f;
            return Mathf.Clamp(f, 0.5f, 1.8f);
        }

        // What customers take as the fair price compared to the market price, 1 is unchanged
        internal float Expect(Group g)
        {
            if (state == null || g == Group.None || g != state.Now.Group) return 1f;
            float p = Power;
            if (state.Now.Kind == Kind.PriceCut) return 1f - 0.10f * p;
            if (state.Now.Kind == Kind.Shortage) return 1f + 0.10f * p;
            return 1f;
        }

        // Writes the customer numbers only when something changed, so other mods that set them are not overwritten every frame
        private void Apply()
        {
            float f = Crowd();
            if (Mathf.Approximately(f, applied)) return;
            if (!HaveBase) { BaseMax = customers.m_CustomerCountMax; BaseTime = customers.m_TimePerCustomer; HaveBase = true; }
            int max = Mathf.Max(Mathf.Min(BaseMax, 3), Mathf.RoundToInt(BaseMax * f));
            // On a tournament day the game raises the limit itself for the players, never go below that
            if (CPlayerData.m_TournamentData != null && CPlayerData.m_TournamentData.m_IsTournamentDay) max = Mathf.Max(max, customers.m_CustomerCountMax);
            float time = Mathf.Max(0.1f, BaseTime / f);
            applied = f;
            if (customers.m_CustomerCountMax == max && Mathf.Approximately(customers.m_TimePerCustomer, time)) return;
            customers.m_CustomerCountMax = max;
            customers.m_TimePerCustomer = time;
            Logger.LogInfo("Customers " + ((f - 1f) * 100f).ToString("+0;-0", Inv) + " %: up to " + max + " at once (game " + BaseMax + "), one every " + customers.m_TimePerCustomer.ToString("0.0", Inv) + " s (game " + BaseTime.ToString("0.0", Inv) + ")");
            applied = f;
        }

        internal void BaseChanged() { applied = -1f; }

        private bool Reading() { return report != null && (bool)ReportActive.GetValue(report); }

        private bool Calm()
        {
            return player.m_CurrentGameState == EGameState.DefaultState;
        }

        internal int AdCost { get { return 30 + 20 * (CPlayerData.m_ShopLevel + 1); } }
        internal int ScoutCost { get { return 10 + 5 * (CPlayerData.m_ShopLevel + 1); } }

        private bool Pay(int cost)
        {
            if (CPlayerData.m_CoinAmountDouble < cost) { note = T.S("noMoney"); noteUntil = Time.unscaledTime + 4f; return false; }
            CEventManager.QueueEvent(new CEventPlayer_ReduceCoin(cost));
            return true;
        }

        private void BuyAds()
        {
            if (AdsAnswered || !Pay(AdCost)) return;
            int day = CPlayerData.m_CurrentDay;
            state.AdWeek = state.Week;
            state.AdUntil = day + 2;
            applied = -1f;
            Store();
            Logger.LogInfo("Day " + (day + 1) + ": ads bought for " + AdCost + ", running until day " + (state.AdUntil + 1));
        }

        private void BuyScout()
        {
            if (state.Scouted || !Pay(ScoutCost)) return;
            state.Scouted = true;
            Store();
            Logger.LogInfo("Day " + (CPlayerData.m_CurrentDay + 1) + ": scout sent for " + ScoutCost + ", next week " + state.Next);
        }
    }

    [HarmonyPatch]
    internal static class Patches
    {
        [HarmonyPatch(typeof(CustomerManager), "EvaluateMaxCustomerCount")]
        [HarmonyPostfix]
        private static void Counted(CustomerManager __instance)
        {
            Plugin.BaseMax = __instance.m_CustomerCountMax;
            Plugin.BaseTime = __instance.m_TimePerCustomer;
            Plugin.HaveBase = true;
            if (Plugin.Me != null) Plugin.Me.BaseChanged();
        }

        [HarmonyPatch(typeof(CustomerManager), "GetCustomerBuyItemChance")]
        [HarmonyPrefix]
        private static void Chance(ref float marketPrice)
        {
            if (Plugin.Me == null || Plugin.Looking == Group.None) return;
            float f = Plugin.Me.Expect(Plugin.Looking);
            if (f == 1f) return;
            marketPrice *= f;
            Plugin.Shifted++;
        }

        [HarmonyPatch(typeof(Customer), "TakeItemFromShelf")]
        [HarmonyPrefix]
        private static void ItemIn(ShelfCompartment ___m_CurrentItemCompartment, out Group __state)
        {
            __state = Plugin.Looking;
            Group g = Group.None;
            try
            {
                if (___m_CurrentItemCompartment != null && ___m_CurrentItemCompartment.GetItemCount() > 0)
                {
                    Item item = ___m_CurrentItemCompartment.GetLastItem();
                    if (item != null) g = Plugin.GroupOf(item.GetItemType());
                }
            }
            catch (Exception) { g = Group.None; }
            Plugin.Looking = g;
        }

        [HarmonyPatch(typeof(Customer), "TakeItemFromShelf")]
        [HarmonyFinalizer]
        private static void ItemOut(Group __state) { Plugin.Looking = __state; }

        [HarmonyPatch(typeof(Customer), "TakeCardFromShelf")]
        [HarmonyPrefix]
        private static void CardIn(out Group __state) { __state = Plugin.Looking; Plugin.Looking = Group.Cards; }

        [HarmonyPatch(typeof(Customer), "TakeCardFromShelf")]
        [HarmonyFinalizer]
        private static void CardOut(Group __state) { Plugin.Looking = __state; }

        [HarmonyPatch(typeof(Customer), "OnReachedPathEnd")]
        [HarmonyPrefix]
        private static void PathIn(out Group __state) { __state = Plugin.Looking; Plugin.Looking = Group.Tables; }

        [HarmonyPatch(typeof(Customer), "OnReachedPathEnd")]
        [HarmonyFinalizer]
        private static void PathOut(Group __state) { Plugin.Looking = __state; }
    }
}
