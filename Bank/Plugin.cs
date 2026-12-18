using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace Tikiz.Tcg.Bank
{
    internal sealed class Deposit
    {
        public double Amount;
        public int Start, End;
        public float Rate;
    }

    internal sealed class Loan
    {
        public double Principal, Remaining, Payment;
        public int Days, DaysLeft;
        public float Rate;
    }

    // A small bank for the shop: a savings account with daily interest, fixed deposits that pay more for locked money, and one loan at a time.
    // Money moves through the game's own money events. Nothing is added to the save, the bank keeps its own file per shop name.
    [BepInPlugin("tikiz.tcg.bank", "Tikiz Bank", "1.7.0.3")]
    [BepInDependency("com.qolmods.shopos", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed partial class Plugin : BaseUnityPlugin
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly FieldInfo FinishLoading = AccessTools.Field(typeof(LightManager), "m_FinishLoading");
        private static readonly FieldInfo ReportActive = AccessTools.Field(typeof(EndOfDayReportScreen), "m_IsActive");
        internal static readonly int[] Terms = { 7, 14, 28 };
        internal static readonly int[] LoanTerms = { 5, 10, 20 };

        private ConfigEntry<bool> on, toast, tablet;
        private ConfigEntry<float> interest, fix7, fix14, fix28, loanRate, fee;
        private ConfigEntry<int> loanPerLevel, maxDeposits;
        private ConfigEntry<string> language;
        private ConfigEntry<KeyboardShortcut> key;

        private LightManager clock;
        private InteractionPlayerController player;
        private EndOfDayReportScreen report;
        private float next;
        private bool loaded, said;
        private string shop = "", file = "";
        private string pending;
        private float pendingSince;

        // The bank's books
        internal double Savings, EarnedTotal, PaidTotal;
        internal readonly List<Deposit> Deposits = new List<Deposit>();
        internal Loan Debt;
        private int day = -1;

        private void Awake()
        {
            on = Config.Bind("1. General", "Enabled", true, "Switches the whole mod on or off. Off: the bank is closed, your money in it stays where it is.");
            key = Config.Bind("1. General", "Key for the bank window", new KeyboardShortcut(KeyCode.F7), "Opens and closes the bank.");
            language = Config.Bind("1. General", "Language", "Auto", new ConfigDescription("Auto follows the language of the game.", new AcceptableValueList<string>("Auto", "English", "Deutsch")));
            interest = Config.Bind("2. Savings", "Interest per day", 0.5f, new ConfigDescription("Percent the savings account earns every day. Interest earns interest.", new AcceptableValueRange<float>(0f, 10f)));
            fix7 = Config.Bind("3. Fixed deposits", "Interest per day for 7 days", 1f, new ConfigDescription("Percent per day, paid in one sum at the end.", new AcceptableValueRange<float>(0f, 10f)));
            fix14 = Config.Bind("3. Fixed deposits", "Interest per day for 14 days", 1.25f, new ConfigDescription("Percent per day, paid in one sum at the end.", new AcceptableValueRange<float>(0f, 10f)));
            fix28 = Config.Bind("3. Fixed deposits", "Interest per day for 28 days", 1.5f, new ConfigDescription("Percent per day, paid in one sum at the end.", new AcceptableValueRange<float>(0f, 10f)));
            maxDeposits = Config.Bind("3. Fixed deposits", "Fixed deposits at the same time", 3, new ConfigDescription("", new AcceptableValueRange<int>(1, 8)));
            loanPerLevel = Config.Bind("4. Loan", "Credit per shop level", 500, new ConfigDescription("The largest loan is this amount times your shop level.", new AcceptableValueRange<int>(50, 100000)));
            loanRate = Config.Bind("4. Loan", "Interest per day", 2f, new ConfigDescription("Percent of the borrowed amount per day of the term. Keep it above the fixed deposit interest, or borrowing to invest pays off.", new AcceptableValueRange<float>(0f, 10f)));
            fee = Config.Bind("5. Fees", "Fee for ending early", 2f, new ConfigDescription("Percent charged when you pay a loan off early or break a fixed deposit. A broken deposit earns no interest.", new AcceptableValueRange<float>(0f, 20f)));
            toast = Config.Bind("6. Display", "Message at the start of the day", true, "Shows interest, matured deposits and the loan payment for a few seconds each morning, if there were any.");
            tablet = Config.Bind("6. Display", "Tile on the ShopOS tablet", true, "Only if the mod QOL ShopOS is installed: puts the bank on its tablet as an app. Needs a restart. The key works either way.");
            Logger.LogInfo("Tikiz Bank ready");
        }

        private void Update()
        {
            if (loaded && key.Value.IsDown()) Toggle();
            OpenFromTablet();
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            try { Tick(); }
            catch (Exception e) { next = Time.unscaledTime + 10f; Logger.LogWarning("Bank: " + e); }
        }

        private bool InShop()
        {
            if (clock == null || player == null)
            {
                clock = FindAnyObjectByType<LightManager>();
                player = FindAnyObjectByType<InteractionPlayerController>();
                report = FindAnyObjectByType<EndOfDayReportScreen>();
                if (clock == null || player == null) return false;
            }
            return (bool)FinishLoading.GetValue(clock);
        }

        private void Tick()
        {
            if (!on.Value || !InShop())
            {
                if (loaded) { Store(); loaded = false; open = false; }
                if (on.Value && !said) { said = true; Logger.LogInfo("Not in a shop yet"); }
                return;
            }
            said = false;
            string lang = language.Value;
            German = lang == "Deutsch" || (lang == "Auto" && (I2.Loc.LocalizationManager.CurrentLanguage ?? "").IndexOf("German", StringComparison.OrdinalIgnoreCase) >= 0);
            string now = ShopKey();
            if (!loaded) { shop = now; Load(); pending = null; CleanTypingLeftovers(); }
            else if (now != shop)
            {
                // The shop name is typed letter by letter (18.12.2026, reported by lyonhart31: one bank file per letter,
                // tikiz.tcg.bank.adv.txt, ...advan.txt, ...). The account moves only once the name has stayed the same for
                // 5 seconds, and the old file goes with it instead of staying behind.
                if (now != pending) { pending = now; pendingSince = Time.unscaledTime; }
                else if (Time.unscaledTime - pendingSince >= 5f) { MoveAccount(now); pending = null; }
            }
            else pending = null;
            int today = CPlayerData.m_CurrentDay;
            if (today != day)
            {
                // Only a day that really just started is booked. Loading an older or a much newer save only moves the calendar.
                if (day >= 0 && today == day + 1) NewDay(today);
                day = today;
                Store();
            }
            if (open && (player.m_CurrentGameState != EGameState.DefaultState || Reading())) Close();
        }

        private bool Reading() { return report != null && (bool)ReportActive.GetValue(report); }

        internal static bool German;
        internal static string L(string english, string german) { return German ? german : english; }
        internal static string Money(double amount) { return GameInstance.GetPriceString(amount); }
        internal static double Cash { get { return CPlayerData.m_CoinAmountDouble; } }

        private static string ShopKey()
        {
            string name = (CPlayerData.PlayerName ?? "").Trim().ToLowerInvariant();
            StringBuilder b = new StringBuilder();
            foreach (char c in name)
            {
                if (b.Length >= 40) break;
                b.Append(char.IsLetterOrDigit(c) ? c : '_');
            }
            return b.Length == 0 ? "shop" : b.ToString();
        }

        private static string PathFor(string shopKey) { return Path.Combine(Paths.ConfigPath, "tikiz.tcg.bank." + shopKey + ".txt"); }

        // The shop was renamed and the new name stands: the account is written under the new name, the old file is removed.
        private void MoveAccount(string now)
        {
            string old = file;
            shop = now;
            file = PathFor(shop);
            Store();
            try { if (!string.IsNullOrEmpty(old) && old != file && File.Exists(old) && File.Exists(file)) File.Delete(old); }
            catch (Exception e) { Logger.LogWarning("Bank could not remove " + old + ": " + e.Message); }
            Logger.LogInfo("Shop renamed, the bank account moves to " + shop);
            CleanTypingLeftovers();
        }

        // Files that versions up to 1.7.0.2 left while the name was typed: their name is the start of the current shop's
        // name and they hold an empty account (nothing saved, nothing earned, no deposit, no loan). Only those are removed.
        private void CleanTypingLeftovers()
        {
            try
            {
                string prefix = "tikiz.tcg.bank.";
                foreach (string path in Directory.GetFiles(Paths.ConfigPath, prefix + "*.txt"))
                {
                    string name = Path.GetFileNameWithoutExtension(path);
                    if (name.Length <= prefix.Length) continue;
                    string key = name.Substring(prefix.Length);
                    if (key == shop || !shop.StartsWith(key, StringComparison.Ordinal)) continue;
                    if (!IsEmptyAccount(path)) continue;
                    File.Delete(path);
                    Logger.LogInfo("Removed an empty bank file left while the shop name was typed: " + Path.GetFileName(path));
                }
            }
            catch (Exception e) { Logger.LogWarning("Bank could not clean up old files: " + e.Message); }
        }

        private static bool IsEmptyAccount(string path)
        {
            foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                int at = raw.IndexOf('=');
                if (at < 1) continue;
                string k = raw.Substring(0, at), v = raw.Substring(at + 1);
                if (k == "deposit" || k == "loan") return false;
                if ((k == "savings" || k == "earned" || k == "paid") && Math.Abs(P(v)) > 0.0001) return false;
            }
            return true;
        }

        internal float FixedRate(int days) { return days <= 7 ? fix7.Value : days <= 14 ? fix14.Value : fix28.Value; }
        internal float LoanRate { get { return loanRate.Value; } }
        internal float Fee { get { return fee.Value; } }
        internal int MaxDeposits { get { return maxDeposits.Value; } }
        internal double CreditLimit { get { return (double)loanPerLevel.Value * (CPlayerData.m_ShopLevel + 1); } }
        internal double Locked { get { double s = 0; foreach (Deposit d in Deposits) s += d.Amount; return s; } }

        private static double Round(double v) { return Math.Round(v, 2, MidpointRounding.AwayFromZero); }

        // Every booking goes through these two, so cash only ever changes through the game's own events
        private static void Pay(double amount) { if (amount > 0) CEventManager.QueueEvent(new CEventPlayer_ReduceCoin((float)amount)); }
        private static void Give(double amount) { if (amount > 0) CEventManager.QueueEvent(new CEventPlayer_AddCoin((float)amount)); }

        internal string Deposit(double amount)
        {
            amount = Round(Math.Min(amount, Cash));
            if (amount <= 0) return L("No cash for that.", "Dafür ist kein Bargeld da.");
            Pay(amount);
            Savings = Round(Savings + amount);
            Store();
            Logger.LogInfo("Deposit " + amount.ToString("0.00", Inv) + ", savings " + Savings.ToString("0.00", Inv));
            return "";
        }

        internal string Withdraw(double amount)
        {
            amount = Round(Math.Min(amount, Savings));
            if (amount <= 0) return L("Nothing in the savings account.", "Auf dem Sparkonto ist nichts.");
            Savings = Round(Savings - amount);
            Give(amount);
            Store();
            Logger.LogInfo("Withdrawal " + amount.ToString("0.00", Inv) + ", savings " + Savings.ToString("0.00", Inv));
            return "";
        }

        internal string Lock(double amount, int days)
        {
            if (Deposits.Count >= MaxDeposits) return L("No more fixed deposits at the same time.", "Mehr Festgelder gleichzeitig gehen nicht.");
            amount = Round(Math.Min(amount, Cash));
            if (amount < 10) return L("A fixed deposit needs at least 10 in cash.", "Ein Festgeld braucht mindestens 10 in bar.");
            Pay(amount);
            Deposits.Add(new Deposit { Amount = amount, Start = day, End = day + days, Rate = FixedRate(days) });
            Store();
            Logger.LogInfo("Fixed deposit " + amount.ToString("0.00", Inv) + " for " + days + " days at " + FixedRate(days).ToString("0.##", Inv) + " % a day");
            return "";
        }

        internal string Break(Deposit d)
        {
            if (!Deposits.Remove(d)) return "";
            double back = Round(d.Amount * (1.0 - Fee / 100.0));
            Give(back);
            Store();
            Logger.LogInfo("Fixed deposit of " + d.Amount.ToString("0.00", Inv) + " broken, " + back.ToString("0.00", Inv) + " paid out");
            return "";
        }

        internal string Borrow(double amount, int days)
        {
            if (Debt != null) return L("One loan at a time.", "Immer nur ein Kredit gleichzeitig.");
            amount = Round(Math.Min(amount, CreditLimit));
            if (amount < 100) return L("A loan starts at 100.", "Ein Kredit beginnt bei 100.");
            double total = Round(amount * (1.0 + LoanRate / 100.0 * days));
            Debt = new Loan { Principal = amount, Remaining = total, Payment = Round(total / days), Days = days, DaysLeft = days, Rate = LoanRate };
            Give(amount);
            Store();
            Logger.LogInfo("Loan " + amount.ToString("0.00", Inv) + " for " + days + " days, " + Debt.Payment.ToString("0.00", Inv) + " a day, " + total.ToString("0.00", Inv) + " in total");
            return "";
        }

        // What it costs today to be rid of the loan: the part of the borrowed money not yet paid back, plus the fee. The interest of the remaining days is dropped.
        internal double PayoffCost()
        {
            if (Debt == null) return 0;
            double open = Debt.Principal * Debt.DaysLeft / Math.Max(1, Debt.Days);
            return Round(Math.Min(Debt.Remaining, open * (1.0 + Fee / 100.0)));
        }

        internal string PayOff()
        {
            if (Debt == null) return "";
            double cost = PayoffCost();
            if (Cash < cost) return L("Not enough cash.", "Nicht genug Bargeld.");
            Pay(cost);
            PaidTotal = Round(PaidTotal + Math.Max(0, cost - Debt.Principal * Debt.DaysLeft / Math.Max(1, Debt.Days)));
            Logger.LogInfo("Loan paid off early for " + cost.ToString("0.00", Inv));
            Debt = null;
            Store();
            return "";
        }

        private void NewDay(int today)
        {
            List<string> lines = new List<string>();
            if (Savings > 0 && interest.Value > 0f)
            {
                double gain = Round(Savings * interest.Value / 100.0);
                if (gain > 0)
                {
                    Savings = Round(Savings + gain);
                    EarnedTotal = Round(EarnedTotal + gain);
                    lines.Add(L("Interest on your savings: +", "Zinsen auf dein Sparkonto: +") + Money(gain));
                    Logger.LogInfo("Day " + (today + 1) + ": interest " + gain.ToString("0.00", Inv) + ", savings " + Savings.ToString("0.00", Inv));
                }
            }
            for (int i = Deposits.Count - 1; i >= 0; i--)
            {
                Deposit d = Deposits[i];
                if (today < d.End) continue;
                double gain = Round(d.Amount * d.Rate / 100.0 * (d.End - d.Start));
                Deposits.RemoveAt(i);
                Savings = Round(Savings + d.Amount + gain);
                EarnedTotal = Round(EarnedTotal + gain);
                lines.Add(L("Fixed deposit paid out: ", "Festgeld ausgezahlt: ") + Money(d.Amount) + " + " + Money(gain) + L(" interest, now in your savings", " Zinsen, jetzt auf dem Sparkonto"));
                Logger.LogInfo("Day " + (today + 1) + ": fixed deposit " + d.Amount.ToString("0.00", Inv) + " matured with " + gain.ToString("0.00", Inv) + " interest");
            }
            if (Debt != null)
            {
                double due = Math.Min(Debt.Payment, Debt.Remaining);
                double fromCash = Round(Math.Min(due, Math.Max(0, Cash)));
                double fromSavings = Round(Math.Min(due - fromCash, Savings));
                double paid = Round(fromCash + fromSavings);
                Pay(fromCash);
                Savings = Round(Savings - fromSavings);
                Debt.Remaining = Round(Debt.Remaining - paid);
                PaidTotal = Round(PaidTotal + paid * (1.0 - 1.0 / (1.0 + Debt.Rate / 100.0 * Debt.Days)));
                double missing = Round(due - paid);
                if (missing > 0.005)
                {
                    // What could not be paid stays owed with a surcharge, and the term runs one day longer
                    double extra = Round(missing * 0.05);
                    Debt.Remaining = Round(Debt.Remaining + extra);
                    lines.Add(L("Loan payment short by ", "Kreditrate nicht voll bezahlt, es fehlten ") + Money(missing) + L(". Surcharge: ", ". Aufschlag: ") + Money(extra));
                    Logger.LogInfo("Day " + (today + 1) + ": loan payment short by " + missing.ToString("0.00", Inv) + ", surcharge " + extra.ToString("0.00", Inv));
                }
                else
                {
                    Debt.DaysLeft = Math.Max(0, Debt.DaysLeft - 1);
                    lines.Add(L("Loan payment: -", "Kreditrate: -") + Money(paid) + (fromSavings > 0 ? L(" (partly from your savings)", " (zum Teil vom Sparkonto)") : ""));
                    Logger.LogInfo("Day " + (today + 1) + ": loan payment " + paid.ToString("0.00", Inv) + " (" + fromSavings.ToString("0.00", Inv) + " from savings), " + Debt.Remaining.ToString("0.00", Inv) + " left");
                }
                if (Debt.Remaining <= 0.005)
                {
                    lines.Add(L("Your loan is paid back.", "Dein Kredit ist abbezahlt."));
                    Logger.LogInfo("Day " + (today + 1) + ": loan paid back");
                    Debt = null;
                }
                else if (Debt.DaysLeft == 0) Debt.DaysLeft = 1;
            }
            if (lines.Count > 0 && toast.Value) Say("Bank (" + key.Value + "): " + string.Join("\n", lines.ToArray()), 12f);
        }

        private static string F(double v) { return v.ToString("0.##", Inv); }
        private static double P(string s) { double v; return double.TryParse(s, NumberStyles.Float, Inv, out v) ? v : 0; }

        private void Store()
        {
            if (!loaded) return;
            try
            {
                StringBuilder b = new StringBuilder();
                b.AppendLine("day=" + day);
                b.AppendLine("savings=" + F(Savings));
                b.AppendLine("earned=" + F(EarnedTotal));
                b.AppendLine("paid=" + F(PaidTotal));
                foreach (Deposit d in Deposits) b.AppendLine("deposit=" + F(d.Amount) + ";" + d.Start + ";" + d.End + ";" + F(d.Rate));
                if (Debt != null) b.AppendLine("loan=" + F(Debt.Principal) + ";" + F(Debt.Remaining) + ";" + F(Debt.Payment) + ";" + Debt.Days + ";" + Debt.DaysLeft + ";" + F(Debt.Rate));
                File.WriteAllText(file, b.ToString(), new UTF8Encoding(false));
            }
            catch (Exception e) { Logger.LogWarning("Bank could not save " + file + ": " + e.Message); }
        }

        private void Load()
        {
            file = PathFor(shop);
            Savings = EarnedTotal = PaidTotal = 0;
            Deposits.Clear();
            Debt = null;
            day = -1;
            if (File.Exists(file))
            {
                foreach (string raw in File.ReadAllLines(file, Encoding.UTF8))
                {
                    int at = raw.IndexOf('=');
                    if (at < 1) continue;
                    string k = raw.Substring(0, at), v = raw.Substring(at + 1);
                    string[] p = v.Split(';');
                    if (k == "day") day = (int)P(v);
                    else if (k == "savings") Savings = P(v);
                    else if (k == "earned") EarnedTotal = P(v);
                    else if (k == "paid") PaidTotal = P(v);
                    else if (k == "deposit" && p.Length == 4) Deposits.Add(new Deposit { Amount = P(p[0]), Start = (int)P(p[1]), End = (int)P(p[2]), Rate = (float)P(p[3]) });
                    else if (k == "loan" && p.Length == 6) Debt = new Loan { Principal = P(p[0]), Remaining = P(p[1]), Payment = P(p[2]), Days = (int)P(p[3]), DaysLeft = (int)P(p[4]), Rate = (float)P(p[5]) };
                }
                // Day 1 with books from a later day means a new game was started under the same shop name
                if (CPlayerData.m_CurrentDay == 0 && day > 0)
                {
                    Logger.LogInfo("New game for " + shop + ", the bank starts with empty books");
                    Savings = EarnedTotal = PaidTotal = 0; Deposits.Clear(); Debt = null; day = -1;
                }
            }
            loaded = true;
            Logger.LogInfo("Shop loaded, " + shop + ", day " + (CPlayerData.m_CurrentDay + 1) + ", savings " + Savings.ToString("0.00", Inv) + ", fixed deposits " + Deposits.Count + ", loan " + (Debt != null ? Debt.Remaining.ToString("0.00", Inv) : "none"));
        }
    }
}
