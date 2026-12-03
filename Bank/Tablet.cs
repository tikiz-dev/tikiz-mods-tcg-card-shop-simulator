using System;
using System.Reflection;
using BepInEx.Bootstrap;
using UnityEngine;

namespace Tikiz.Tcg.Bank
{
    // Optional: a tile on the tablet of QOL ShopOS, if that mod is installed. It goes through the app interface ShopOS offers to other mods.
    // Nothing of ShopOS is needed, changed or shipped. Without ShopOS this part does nothing.
    public sealed partial class Plugin
    {
        private const string TabletGuid = "com.qolmods.shopos";
        private float openUntil;
        private Sprite tileIcon;
        private bool tabletUp;
        // With the mouse caught by the game no screen can be open, so a missed closing never hides a message for good
        private bool TabletUp { get { return tabletUp && Cursor.lockState != CursorLockMode.Locked; } }

        private void Start()
        {
            try
            {
                BepInEx.PluginInfo info;
                if (!tablet.Value || !Chainloader.PluginInfos.TryGetValue(TabletGuid, out info) || info.Instance == null) return;
                Type api = info.Instance.GetType().Assembly.GetType("ShopOS.ShopOSApi");
                if (api == null) { Logger.LogInfo("ShopOS is installed, but without the app interface. The bank stays on its key."); return; }
                tileIcon = Icon();
                Action tap = FromTablet;
                Func<bool> shown = Shown;
                MethodInfo full = api.GetMethod("RegisterAppChecked", new[] { typeof(string), typeof(string), typeof(string), typeof(Sprite), typeof(Action), typeof(Func<bool>), typeof(Color) });
                MethodInfo plain = api.GetMethod("RegisterApp", new[] { typeof(string), typeof(string), typeof(string), typeof(Sprite), typeof(Action) });
                object ok = null;
                if (full != null) ok = full.Invoke(null, new object[] { "tikiz.tcg.bank", "main", "Tikiz Bank", tileIcon, tap, shown, new Color(0.16f, 0.55f, 0.86f, 1f) });
                else if (plain != null) ok = plain.Invoke(null, new object[] { "tikiz.tcg.bank", "main", "Tikiz Bank", tileIcon, tap });
                Logger.LogInfo(ok == null ? "ShopOS is installed, but its app interface has changed. The bank stays on its key." : "Tile on the ShopOS tablet: " + ok);
                // While the tablet is up, the morning message stays out of its way
                EventInfo opened = api.GetEvent("TabletOpened"), closed = api.GetEvent("TabletClosed");
                if (opened != null && closed != null) { opened.AddEventHandler(null, new Action(() => tabletUp = true)); closed.AddEventHandler(null, new Action(() => tabletUp = false)); }
            }
            catch (Exception e) { Logger.LogWarning("No tile on the ShopOS tablet: " + e.Message); }
        }

        private bool Shown() { return on.Value; }

        // The tablet closes first and the game needs a moment to be back in the shop, so the window opens as soon as it can
        private void FromTablet() { if (on.Value) openUntil = Time.unscaledTime + 3f; }

        private void OpenFromTablet()
        {
            if (openUntil <= 0f) return;
            if (open || Time.unscaledTime > openUntil) { openUntil = 0f; return; }
            if (loaded) Toggle();
        }

        // A safe, drawn here: white on transparent, the tablet puts it on its own coloured plate
        private static Sprite Icon()
        {
            const int n = 256;
            Color32[] px = new Color32[n * n];
            Color32 w = new Color32(255, 255, 255, 255);
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    bool body = x >= 44 && x < 212 && y >= 60 && y < 220;
                    bool inside = x >= 62 && x < 194 && y >= 78 && y < 202;
                    bool feet = y >= 40 && y < 60 && ((x >= 60 && x < 92) || (x >= 164 && x < 196));
                    float dx = x - 128f, dy = y - 140f, d = Mathf.Sqrt(dx * dx + dy * dy);
                    bool ring = d >= 30f && d < 42f;
                    bool hub = d < 11f;
                    bool spoke = d < 36f && (Mathf.Abs(dx) < 4f || Mathf.Abs(dy) < 4f);
                    if ((body && !inside) || feet || ring || hub || spoke) px[y * n + x] = w;
                }
            }
            Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            t.SetPixels32(px);
            t.Apply();
            t.hideFlags = HideFlags.HideAndDontSave;
            Sprite s = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            s.hideFlags = HideFlags.HideAndDontSave;
            return s;
        }
    }
}
