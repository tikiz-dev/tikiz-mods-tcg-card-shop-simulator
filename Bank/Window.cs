using System;
using UnityEngine;

namespace Tikiz.Tcg.Bank
{
    // The morning message and the bank window
    public sealed partial class Plugin
    {
        private bool open, placed;
        private string message = "", note = "";
        private float messageUntil, noteUntil;
        private double amount;
        private Rect rect = new Rect(0f, 0f, 780f, 100f);
        private GUIStyle box, head, text, small, button, line;
        private Texture2D dark, blue;

        private void Say(string what, float seconds)
        {
            message = what;
            messageUntil = Time.unscaledTime + seconds;
        }

        private void Toggle()
        {
            if (open) { Close(); return; }
            if (!on.Value || player == null || player.m_CurrentGameState != EGameState.DefaultState || player.IsInUIMode() || Reading()) return;
            open = true;
            placed = false;
            note = "";
            player.EnterUIMode();
        }

        private void Close()
        {
            if (!open) return;
            open = false;
            if (player != null) player.ExitUIMode();
        }

        private static Texture2D Fill(Color c)
        {
            Texture2D t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.SetPixel(0, 0, c);
            t.Apply();
            t.hideFlags = HideFlags.HideAndDontSave;
            return t;
        }

        private void Styles()
        {
            if (box != null && dark != null) return;
            dark = Fill(new Color(0.04f, 0.05f, 0.075f, 0.96f));
            blue = Fill(new Color(0.28f, 0.77f, 1f, 1f));
            box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(26, 26, 20, 20) };
            box.normal.background = dark;
            head = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold };
            head.normal.textColor = new Color(0.96f, 0.96f, 0.97f);
            line = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, margin = new RectOffset(0, 0, 14, 2) };
            line.normal.textColor = new Color(0.28f, 0.77f, 1f);
            text = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true };
            text.normal.textColor = new Color(0.91f, 0.93f, 0.95f);
            small = new GUIStyle(text) { fontSize = 15 };
            small.normal.textColor = new Color(0.66f, 0.72f, 0.78f);
            button = new GUIStyle(GUI.skin.button) { fontSize = 17, fixedHeight = 38f, padding = new RectOffset(12, 12, 6, 6) };
        }

        private void OnGUI()
        {
            if (!loaded || !on.Value) return;
            bool showMessage = !open && Time.unscaledTime < messageUntil && message.Length > 0 && !Reading() && !TabletUp;
            if (!open && !showMessage) return;
            Styles();
            float k = Screen.height / 1080f;
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(k, k, 1f));
            float width = Screen.width / k;
            if (showMessage)
            {
                GUIContent c = new GUIContent(message);
                float w = Mathf.Min(900f, width - 80f);
                float h = text.CalcHeight(c, w - 52f) + 32f;
                // Below the morning messages of Tikiz Rival Shop and Tikiz Supplier Deals
                Rect r = new Rect((width - w) / 2f, 310f, w, h);
                GUI.Box(r, GUIContent.none, box);
                GUI.DrawTexture(new Rect(r.x, r.y, 6f, r.height), blue);
                GUI.Label(new Rect(r.x + 26f, r.y + 16f, w - 52f, h - 32f), c, text);
            }
            if (open)
            {
                if (!placed) { placed = true; rect.x = (width - rect.width) / 2f; rect.y = 60f; rect.height = 100f; }
                rect = GUILayout.Window(0x71c2, rect, Draw, GUIContent.none, box, GUILayout.Width(780f));
            }
            GUI.matrix = old;
        }

        private void Tell(string what)
        {
            note = what;
            noteUntil = Time.unscaledTime + 5f;
        }

        private void Pair(string label, string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, text, GUILayout.Width(300f));
            GUILayout.Label(value, text);
            GUILayout.EndHorizontal();
        }

        private void Draw(int id)
        {
            double cash = Cash, locked = Locked, owed = Debt != null ? Debt.Remaining : 0;
            GUILayout.Label("Tikiz Bank", head);

            GUILayout.Label(L("Overview", "Übersicht"), line);
            Pair(L("Cash", "Bargeld"), Money(cash));
            Pair(L("Savings account", "Sparkonto"), Money(Savings) + "   (" + interest.Value.ToString("0.##") + L(" % a day, tomorrow +", " % am Tag, morgen +") + Money(Math.Round(Savings * interest.Value / 100.0, 2)) + ")");
            Pair(L("Fixed deposits", "Festgeld"), Money(locked));
            Pair(L("Loan", "Kredit"), owed > 0 ? "-" + Money(owed) : L("none", "keiner"));
            Pair(L("Net worth", "Vermögen"), Money(cash + Savings + locked - owed));
            GUILayout.Label(L("Interest earned so far: ", "Bisher verdiente Zinsen: ") + Money(EarnedTotal) + L(", interest paid: ", ", gezahlte Zinsen: ") + Money(PaidTotal), small);

            GUILayout.Label(L("Amount", "Betrag") + ": " + Money(amount), line);
            GUILayout.BeginHorizontal();
            foreach (int step in new[] { 100, 1000, 10000, 100000 })
                if (GUILayout.Button("+" + (step >= 1000 ? step / 1000 + "K" : step.ToString()), button)) amount += step;
            if (GUILayout.Button(L("All cash", "Alles Bare"), button)) amount = Math.Floor(cash * 100.0) / 100.0;
            if (GUILayout.Button(L("All savings", "Alles Gesparte"), button)) amount = Savings;
            if (GUILayout.Button(L("Clear", "Löschen"), button)) amount = 0;
            GUILayout.EndHorizontal();

            GUILayout.Label(L("Savings account", "Sparkonto"), line);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(L("Deposit", "Einzahlen"), button)) { Tell(Deposit(amount)); amount = 0; }
            if (GUILayout.Button(L("Withdraw", "Abheben"), button)) { Tell(Withdraw(amount)); amount = 0; }
            GUILayout.EndHorizontal();

            GUILayout.Label(L("Fixed deposit: locked money earns more", "Festgeld: gebundenes Geld bringt mehr"), line);
            GUILayout.BeginHorizontal();
            foreach (int days in Terms)
            {
                float total = FixedRate(days) * days;
                if (GUILayout.Button(days + L(" days  +", " Tage  +") + total.ToString("0.#") + " %", button)) { Tell(Lock(amount, days)); amount = 0; }
            }
            GUILayout.EndHorizontal();
            Deposit broken = null;
            foreach (Deposit d in Deposits)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(Money(d.Amount) + L(" until day ", " bis Tag ") + (d.End + 1) + L(", pays out ", ", zahlt aus ") + Money(Math.Round(d.Amount * (1.0 + d.Rate / 100.0 * (d.End - d.Start)), 2)), text);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(L("Break (-", "Auflösen (-") + Fee.ToString("0.#") + " %)", button, GUILayout.Width(190f))) broken = d;
                GUILayout.EndHorizontal();
            }
            if (broken != null) Tell(Break(broken));
            if (Deposits.Count == 0) GUILayout.Label(L("The amount above goes from your cash into a fixed deposit. Interest is paid at the end, into your savings account.", "Der Betrag oben geht aus deinem Bargeld ins Festgeld. Die Zinsen gibt es am Ende, aufs Sparkonto."), small);

            GUILayout.Label(L("Loan", "Kredit"), line);
            if (Debt == null)
            {
                double want = Math.Min(amount, CreditLimit);
                GUILayout.Label(L("You can borrow up to ", "Du bekommst bis zu ") + Money(CreditLimit) + L(" at ", " zu ") + LoanRate.ToString("0.##") + L(" % a day. Set the amount above, the payment is taken every morning.", " % am Tag. Betrag oben wählen, die Rate wird jeden Morgen abgebucht."), small);
                GUILayout.BeginHorizontal();
                foreach (int days in LoanTerms)
                {
                    double total = Math.Round(want * (1.0 + LoanRate / 100.0 * days), 2);
                    if (GUILayout.Button(days + (want > 0 ? L(" days, ", " Tage, ") + Money(Math.Round(total / days, 2)) + L(" a day", " am Tag") : L(" days", " Tage")), button)) { Tell(Borrow(amount, days)); amount = 0; }
                }
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.Label(L("Still to pay: ", "Noch zu zahlen: ") + Money(Debt.Remaining) + L(", every morning ", ", jeden Morgen ") + Money(Debt.Payment) + L(", days left: ", ", restliche Tage: ") + Debt.DaysLeft, text);
                if (GUILayout.Button(L("Pay off now for ", "Jetzt ablösen für ") + Money(PayoffCost()), button)) Tell(PayOff());
            }

            if (Time.unscaledTime < noteUntil && note.Length > 0) GUILayout.Label(note, text);
            GUILayout.Space(10f);
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(L("Close", "Schließen") + " (" + key.Value + ")", button, GUILayout.Width(240f))) Close();
            GUILayout.EndHorizontal();
            GUI.DragWindow(new Rect(0f, 0f, rect.width, 60f));
        }
    }
}
