using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace Tikiz.Tcg.AutoDay
{
    // The daily routine: opens the shop in the morning, switches the lights on in the evening, pays the bills and ends the day once the shop is empty.
    // Everything goes through the game's own buttons and methods. Nothing is added to the save.
    [BepInPlugin("tikiz.tcg.autoday", "Tikiz Auto Day", "1.7.0.1")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private static readonly FieldInfo FinishLoading = AccessTools.Field(typeof(LightManager), "m_FinishLoading");
        private static readonly FieldInfo ReportActive = AccessTools.Field(typeof(EndOfDayReportScreen), "m_IsActive");

        private ConfigEntry<bool> on, open, lights, end, emptyOnly, queueFirst, skipReport;
        private ConfigEntry<int> openDelay, lightHour, endDelay, reportSeconds, keepCash;
        private ConfigEntry<string> bills;
        private ConfigEntry<float> speed;

        private LightManager clock;
        private InteractionPlayerController player;
        private EndOfDayReportScreen report;
        private int day = -1;
        private float next, dayAt, endSince, reportSince, billNext, reportPress;
        private bool opened, lit, said, paced;

        private void Awake()
        {
            on = Config.Bind("1. General", "Enabled", true, "Switches the whole mod on or off.");
            open = Config.Bind("2. Morning", "Open the shop", true, "Turns the sign at the door to OPEN at the start of each day.");
            openDelay = Config.Bind("2. Morning", "Seconds before opening", 5, new ConfigDescription("Time to look around before the first customers come.", new AcceptableValueRange<int>(3, 300)));
            bills = Config.Bind("3. Bills", "Pay bills", "On the last day", new ConfigDescription("Pays rent, electricity and salaries for you. 'On the last day' waits until a bill is due the next day.", new AcceptableValueList<string>("Never", "On the last day", "Every morning")));
            keepCash = Config.Bind("3. Bills", "Cash to keep", 0, new ConfigDescription("A bill is only paid if this much money is left afterwards. A bill that is already overdue is paid whenever the money is there.", new AcceptableValueRange<int>(0, 100000)));
            lights = Config.Bind("4. Evening", "Switch the lights on", true, "Switches the shop lights on in the evening. You can still switch them off again yourself.");
            lightHour = Config.Bind("4. Evening", "Lights on at hour", 17, new ConfigDescription("Hour of the in-game clock, 24 hour format. Customers need light from 18:00.", new AcceptableValueRange<int>(8, 20)));
            end = Config.Bind("5. End of day", "End the day", true, "Opens the end of day report by itself after closing time, as soon as you could do it with the key.");
            emptyOnly = Config.Bind("5. End of day", "Wait until the shop is empty", true, "Waits for the last customer to leave. Off: only waits for the queue at the cash counter.");
            queueFirst = Config.Bind("5. End of day", "Wait for the queue at the cash counter", true, "The game warns that items get lost if the day ends while customers still wait to pay. Off: ends the day anyway.");
            endDelay = Config.Bind("5. End of day", "Seconds before the report", 3, new ConfigDescription("How long the shop has to be empty first.", new AcceptableValueRange<int>(1, 120)));
            skipReport = Config.Bind("5. End of day", "Continue to the next day", false, "Also leaves the report by itself and starts the next day.");
            reportSeconds = Config.Bind("5. End of day", "Seconds to read the report", 8, new ConfigDescription("Only with 'Continue to the next day'.", new AcceptableValueRange<int>(2, 120)));
            speed = Config.Bind("6. Clock", "Speed of the clock", 1f, new ConfigDescription("1 is the normal length of a day. Only the clock changes: customers and workers keep their pace, so a faster clock means a shorter day with fewer customers.", new AcceptableValueRange<float>(0.25f, 10f)));
            Logger.LogInfo("Tikiz Auto Day ready");
        }

        private void Update()
        {
            if (Time.unscaledTime < next) return;
            if (!on.Value) { Pace(1f); return; }
            next = Time.unscaledTime + 0.5f;
            try { Tick(); }
            catch (Exception e) { next = Time.unscaledTime + 10f; Logger.LogWarning("Auto Day: " + e); }
        }

        // The singletons of the game create themselves when asked for, so outside a shop nobody may ask
        private bool InShop()
        {
            if (clock == null || player == null)
            {
                clock = FindAnyObjectByType<LightManager>();
                player = FindAnyObjectByType<InteractionPlayerController>();
                report = FindAnyObjectByType<EndOfDayReportScreen>();
                if (clock == null || player == null) { day = -1; return false; }
            }
            return (bool)FinishLoading.GetValue(clock);
        }

        private void Tick()
        {
            if (!InShop()) { if (!said) { said = true; Logger.LogInfo("Not in a shop yet"); } return; }
            if (said) { said = false; Logger.LogInfo("Shop loaded, day " + (CPlayerData.m_CurrentDay + 1)); }
            float now = Time.unscaledTime;
            if (CPlayerData.m_CurrentDay != day)
            {
                day = CPlayerData.m_CurrentDay;
                dayAt = now; billNext = now + 4f;
                opened = lit = false;
                endSince = reportSince = 0f;
            }
            Pace(speed.Value);
            bool over = LightManager.GetHasDayEnded();
            if (!over)
            {
                Open(now);
                Lights();
            }
            Bills(now);
            End(now, over);
        }

        // The clock is only touched while the setting differs from normal, so other mods that change the time keep working
        private void Pace(float wanted)
        {
            if (clock == null) return;
            if (Mathf.Approximately(wanted, 1f)) { if (paced) { paced = false; clock.m_TimerLerpSpeed = 1f; } return; }
            paced = true;
            if (!Mathf.Approximately(clock.m_TimerLerpSpeed, wanted)) clock.m_TimerLerpSpeed = wanted;
        }

        private void Open(float now)
        {
            if (!open.Value || opened || now - dayAt < openDelay.Value) return;
            opened = true;
            // The tutorial opens the shop itself, and a shop that was open today stays as the player left it
            if (CPlayerData.m_IsShopOpen || CPlayerData.m_IsShopOnceOpen || (CPlayerData.m_TutorialIndex < 5 && CPlayerData.m_ShopLevel < 1)) return;
            InteractableOpenCloseSign sign = FindAnyObjectByType<InteractableOpenCloseSign>();
            if (sign == null) return;
            sign.OnMouseButtonUp();
            Logger.LogInfo("Day " + (day + 1) + ": shop opened");
        }

        private void Lights()
        {
            if (!lights.Value || lit || !CPlayerData.m_IsShopOnceOpen || LightManager.GetTimeHour() < lightHour.Value) return;
            lit = true;
            if (LightManager.IsShopLightOn()) return;
            InteractableLightSwitch button = FindAnyObjectByType<InteractableLightSwitch>();
            if (button != null) button.OnMouseButtonUp(); else clock.ToggleShopLight();
            Logger.LogInfo("Day " + (day + 1) + ": lights on");
        }

        private void Bills(float now)
        {
            if (bills.Value == "Never" || now < billNext) return;
            billNext = now + 30f;
            PhoneManager phone = FindAnyObjectByType<PhoneManager>();
            RentBillScreen screen = phone != null ? phone.m_RentBillScreen : null;
            if (screen == null) return;
            foreach (EBillType type in new[] { EBillType.Rent, EBillType.Electric, EBillType.Employee })
            {
                BillData bill = CPlayerData.GetBill(type);
                if (bill == null || bill.amountToPay <= 0f) continue;
                int left = screen.GetDueDayMax() - bill.billDayPassed;
                if (bills.Value == "On the last day" && left > 1) continue;
                double after = CPlayerData.m_CoinAmountDouble - bill.amountToPay;
                if (after < 0.0 || (left > 0 && after < keepCash.Value)) continue;
                float amount = bill.amountToPay;
                if (type == EBillType.Rent) screen.OnPressPayRentBill();
                else if (type == EBillType.Electric) screen.OnPressPayElectricBill();
                else screen.OnPressPaySalaryBill();
                Logger.LogInfo("Day " + (day + 1) + ": paid " + type + " bill, " + amount.ToString("0.00"));
            }
        }

        // Written to the log once per change, so it is clear what the end of the day waits for
        private string waits = "";
        private void Why(string reason)
        {
            if (reason == waits) return;
            waits = reason;
            if (reason.Length > 0) Logger.LogInfo("Day " + (day + 1) + ": the end of the day waits, " + reason);
        }

        private bool Free()
        {
            EGameState s = player.m_CurrentGameState;
            return !player.IsInUIMode() && (s == EGameState.DefaultState || s == EGameState.HoldingBoxState || s == EGameState.HoldingCardState || s == EGameState.HoldingItemState || s == EGameState.HoldSprayState);
        }

        private void End(float now, bool over)
        {
            bool reading = report != null && (bool)ReportActive.GetValue(report);
            if (reading)
            {
                endSince = 0f;
                if (!skipReport.Value || !over) { reportSince = 0f; return; }
                if (reportSince == 0f) { reportSince = now; return; }
                // The first press ends the counting up of the numbers, the next one starts the new day
                if (now - reportSince < reportSeconds.Value || now < reportPress) return;
                reportPress = now + 1.5f;
                report.OnPressGoNextButton();
                return;
            }
            reportSince = 0f;
            if (!end.Value || !over) { endSince = 0f; return; }
            CustomerManager customers = FindAnyObjectByType<CustomerManager>();
            bool queue = queueFirst.Value && ShelfManager.HasCustomerInCashCounterQueue();
            bool clear = !queue && (!emptyOnly.Value || customers == null || !customers.HasCustomerInShop());
            if (!clear || !Free())
            {
                endSince = 0f;
                Why(!clear ? (queue ? "customers queue at the cash counter" : "customers are still in the shop") : "you are busy (" + player.m_CurrentGameState + (player.IsInUIMode() ? ", a window is open" : "") + ")");
                return;
            }
            Why("");
            if (endSince == 0f) { endSince = now; return; }
            if (now - endSince < endDelay.Value) return;
            endSince = 0f;
            player.ShowGoNextDayScreen();
            Logger.LogInfo("Day " + (day + 1) + ": end of day report opened");
        }
    }
}
