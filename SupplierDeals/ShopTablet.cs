using System;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using UnityEngine;

namespace Tikiz.Tcg.SupplierDeals
{
    // Optional: a tile on the tablet of QOL ShopOS, if that mod is installed. It goes through the app interface ShopOS offers to other mods.
    // Nothing of ShopOS is needed, changed or shipped. Without ShopOS this does nothing.
    internal static class ShopTablet
    {
        private static bool up;
        // The tablet is open. With the mouse caught by the game no screen can be open, so a missed closing never hides a message for good.
        internal static bool Up { get { return up && Cursor.lockState != CursorLockMode.Locked; } }

        internal static void Add(ManualLogSource log, bool wanted, string guid, string name, Func<int, int, bool> pixel, Action tap, Func<bool> shown, Color tint)
        {
            try
            {
                BepInEx.PluginInfo info;
                if (!wanted || !Chainloader.PluginInfos.TryGetValue("com.qolmods.shopos", out info) || info.Instance == null) return;
                Type api = info.Instance.GetType().Assembly.GetType("ShopOS.ShopOSApi");
                if (api == null) { log.LogInfo("ShopOS is installed, but without the app interface. The key still works."); return; }
                Sprite icon = Draw(pixel);
                MethodInfo full = api.GetMethod("RegisterAppChecked", new[] { typeof(string), typeof(string), typeof(string), typeof(Sprite), typeof(Action), typeof(Func<bool>), typeof(Color) });
                MethodInfo plain = api.GetMethod("RegisterApp", new[] { typeof(string), typeof(string), typeof(string), typeof(Sprite), typeof(Action) });
                object ok = null;
                if (full != null) ok = full.Invoke(null, new object[] { guid, "main", name, icon, tap, shown, tint });
                else if (plain != null) ok = plain.Invoke(null, new object[] { guid, "main", name, icon, tap });
                log.LogInfo(ok == null ? "ShopOS is installed, but its app interface has changed. The key still works." : "Tile on the ShopOS tablet: " + ok);
                // While the tablet is up, the messages of this mod stay out of its way
                EventInfo opened = api.GetEvent("TabletOpened"), closed = api.GetEvent("TabletClosed");
                if (opened != null && closed != null) { opened.AddEventHandler(null, new Action(() => up = true)); closed.AddEventHandler(null, new Action(() => up = false)); }
            }
            catch (Exception e) { log.LogWarning("No tile on the ShopOS tablet: " + e.Message); }
        }

        // White on transparent, 256 x 256, the tablet puts it on its own coloured plate. y runs upwards.
        private static Sprite Draw(Func<int, int, bool> pixel)
        {
            const int n = 256;
            Color32[] px = new Color32[n * n];
            Color32 w = new Color32(255, 255, 255, 255);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    if (pixel(x, y)) px[y * n + x] = w;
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
