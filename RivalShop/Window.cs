using UnityEngine;

namespace Tikiz.Tcg.RivalShop
{
    // The morning message and the window with the rival's move, the market share and the player's answers
    public sealed partial class Plugin
    {
        private bool open;
        private string message = "", note = "";
        private float messageUntil, noteUntil;
        private Rect rect = new Rect(0f, 0f, 760f, 100f);
        private bool placed;
        private GUIStyle box, head, text, small, button, line;
        private Texture2D dark, blue, orange, grey, panel;

        private void Say(string what, float seconds)
        {
            message = what;
            messageUntil = Time.unscaledTime + seconds;
        }

        private void Toggle()
        {
            if (open) { Close(); return; }
            if (!on.Value || player == null || !Calm() || player.IsInUIMode() || Reading()) return;
            open = true;
            placed = false;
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
            panel = Fill(new Color(0.09f, 0.11f, 0.15f, 1f));
            blue = Fill(new Color(0.28f, 0.77f, 1f, 1f));
            orange = Fill(new Color(1f, 0.6f, 0.27f, 1f));
            grey = Fill(new Color(0.2f, 0.24f, 0.3f, 1f));
            box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(26, 26, 20, 20) };
            box.normal.background = dark;
            head = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, wordWrap = true };
            head.normal.textColor = new Color(0.96f, 0.96f, 0.97f);
            line = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, wordWrap = true, margin = new RectOffset(0, 0, 14, 2) };
            line.normal.textColor = new Color(0.28f, 0.77f, 1f);
            text = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true, richText = true };
            text.normal.textColor = new Color(0.91f, 0.93f, 0.95f);
            small = new GUIStyle(text) { fontSize = 15 };
            small.normal.textColor = new Color(0.66f, 0.72f, 0.78f);
            button = new GUIStyle(GUI.skin.button) { fontSize = 18, fixedHeight = 40f, padding = new RectOffset(16, 16, 6, 6) };
        }

        private static string Signed(float percent)
        {
            int p = Mathf.RoundToInt(percent);
            return p == 0 ? "±0 %" : (p > 0 ? "+" : "−") + Mathf.Abs(p) + " %";
        }

        private void OnGUI()
        {
            if (state == null || !on.Value) return;
            // Not over the end of day report, the message would cover its title
            bool showMessage = toast.Value && !open && Time.unscaledTime < messageUntil && message.Length > 0 && !Reading() && !ShopTablet.Up;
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
                float h = text.CalcHeight(c, w - 52f) + 40f;
                Rect r = new Rect((width - w) / 2f, 70f, w, h);
                GUI.Box(r, GUIContent.none, box);
                GUI.DrawTexture(new Rect(r.x, r.y, 6f, r.height), orange);
                GUI.Label(new Rect(r.x + 26f, r.y + 20f, w - 52f, h - 40f), c, text);
            }
            if (open)
            {
                if (!placed) { placed = true; rect.x = (width - rect.width) / 2f; rect.y = 70f; rect.height = 100f; }
                // The height follows the content, so nothing is cut off whatever the texts need
                rect = GUILayout.Window(0x71c1, rect, Draw, GUIContent.none, box, GUILayout.Width(760f));
            }
            GUI.matrix = old;
        }

        private void Draw(int id)
        {
            int day = CPlayerData.m_CurrentDay;
            int mine = Mathf.RoundToInt(state.Share);
            GUILayout.Label(T.S("title") + ": " + Rival, head);

            GUILayout.Label(T.S("share"), line);
            Rect bar = GUILayoutUtility.GetRect(100f, 30f, GUILayout.ExpandWidth(true));
            float cut = bar.width * state.Share / 100f;
            GUI.DrawTexture(new Rect(bar.x, bar.y, cut, bar.height), blue);
            GUI.DrawTexture(new Rect(bar.x + cut, bar.y, bar.width - cut, bar.height), orange);
            GUILayout.BeginHorizontal();
            GUILayout.Label(T.S("you") + " " + mine + " %", text);
            GUILayout.FlexibleSpace();
            GUILayout.Label(Rival + " " + (100 - mine) + " %", text);
            GUILayout.EndHorizontal();

            GUILayout.Label(T.S("week", day % 7 + 1), line);
            GUILayout.Label(Describe(state.Now, day), text);

            GUILayout.Label(T.S("effect"), line);
            GUILayout.Label(T.S("customers", Signed((Crowd() - 1f) * 100f)), text);
            float expect = Expect(state.Now.Group);
            if (!Mathf.Approximately(expect, 1f)) GUILayout.Label(T.S("prices", T.S("g." + state.Now.Group), Signed((expect - 1f) * 100f)), text);

            GUILayout.Label(T.S("nextWeek"), line);
            GUILayout.Label(state.Scouted ? Describe(state.Next, (state.Week + 1) * 7) : T.S("unknown"), text);

            GUILayout.Label(T.S("answer"), line);
            GUILayout.BeginHorizontal();
            GUI.enabled = !AdsAnswered;
            if (GUILayout.Button(T.S("ads", GameInstance.GetPriceString((double)AdCost)), button)) BuyAds();
            GUI.enabled = !state.Scouted;
            if (GUILayout.Button(T.S("scout", GameInstance.GetPriceString((double)ScoutCost)), button)) BuyScout();
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            if (Time.unscaledTime < noteUntil) GUILayout.Label(note, text);
            else if (day <= state.AdUntil) GUILayout.Label(T.S("adsOn", state.AdUntil + 1), small);
            else if (AdsAnswered) GUILayout.Label(T.S("adsUsed"), small);
            else GUILayout.Label(T.S("adsHint") + " " + T.S("scoutHint"), small);

            GUILayout.Label(T.S("days"), line);
            if (state.History.Count == 0) GUILayout.Label(T.S("noDays"), small);
            else
            {
                Row(T.S("dayHead"), T.S("happyHead"), T.S("benchHead"), T.S("deltaHead"), small);
                for (int i = state.History.Count - 1; i >= 0 && i >= state.History.Count - 4; i--)
                {
                    DayLine d = state.History[i];
                    Row((d.Day + 1).ToString(), d.Happy + " %", d.Bench > 0 ? d.Bench + " %" : "–", (d.Delta >= 0f ? "+" : "−") + Mathf.Abs(d.Delta).ToString("0.0"), text);
                }
            }
            string result = ResultText();
            if (result.Length > 0)
            {
                GUILayout.Label(T.S("lastWeek"), line);
                GUILayout.Label(result, text);
            }
            GUILayout.Space(14f);
            GUILayout.Label(T.S("how"), small);
            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(T.S("close") + " (" + key.Value + ")", button, GUILayout.Width(240f))) Close();
            GUILayout.EndHorizontal();
            GUI.DragWindow(new Rect(0f, 0f, rect.width, 60f));
        }

        private static void Row(string a, string b, string c, string d, GUIStyle style)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(a, style, GUILayout.Width(80f));
            GUILayout.Label(b, style, GUILayout.Width(280f));
            GUILayout.Label(c, style, GUILayout.Width(160f));
            GUILayout.Label(d, style);
            GUILayout.EndHorizontal();
        }
    }
}
