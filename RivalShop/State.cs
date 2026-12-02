using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Tikiz.Tcg.RivalShop
{
    internal enum Kind { Quiet, PriceCut, Shortage, Ads, Closed }

    // What the rival's move is about. Packs covers everything from the card game category, Cards are the single cards on card tables.
    internal enum Group { None, Packs, Accessories, Collectibles, Cards, Tables }

    internal struct Move
    {
        public Kind Kind;
        public Group Group;
        public Move(Kind kind, Group group) { Kind = kind; Group = group; }
        public override string ToString() { return Kind + ":" + Group; }
        public static Move Parse(string s)
        {
            string[] p = (s ?? "").Split(':');
            Move m = new Move(Kind.Quiet, Group.None);
            if (p.Length == 2)
            {
                try { m.Kind = (Kind)Enum.Parse(typeof(Kind), p[0]); m.Group = (Group)Enum.Parse(typeof(Group), p[1]); }
                catch (ArgumentException) { m = new Move(Kind.Quiet, Group.None); }
            }
            return m;
        }
    }

    internal struct DayLine
    {
        public int Day;
        public int Happy, Bench;
        public float Delta;
    }

    // Everything the mod remembers for one save slot. Lives in its own file, nothing is added to the save.
    internal sealed class State
    {
        public string Name = "";
        public float Share = 50f, WeekStart = 50f;
        public int Day = -1, Week = -1;
        public Move Now = new Move(Kind.Quiet, Group.None), Next = new Move(Kind.Quiet, Group.None);
        public bool HasNext, Scouted;
        public int AdUntil = -1, AdWeek = -1;
        public float WeekEarn;
        public int WeekDays;
        // Last week's result as numbers, so the text follows the language of the moment
        public string ResKind = "";
        public float ResDiff, ResBonus;
        public readonly List<DayLine> History = new List<DayLine>();

        private static string F(float v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }
        private static float P(string s, float fallback)
        {
            float v;
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : fallback;
        }
        private static int I(string s, int fallback)
        {
            int v;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : fallback;
        }

        public void Save(string path)
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("name=" + Name);
            b.AppendLine("share=" + F(Share));
            b.AppendLine("weekStart=" + F(WeekStart));
            b.AppendLine("day=" + Day);
            b.AppendLine("week=" + Week);
            b.AppendLine("now=" + Now);
            b.AppendLine("next=" + Next);
            b.AppendLine("hasNext=" + (HasNext ? 1 : 0));
            b.AppendLine("scouted=" + (Scouted ? 1 : 0));
            b.AppendLine("adUntil=" + AdUntil);
            b.AppendLine("adWeek=" + AdWeek);
            b.AppendLine("weekEarn=" + F(WeekEarn));
            b.AppendLine("weekDays=" + WeekDays);
            b.AppendLine("resKind=" + ResKind);
            b.AppendLine("resDiff=" + F(ResDiff));
            b.AppendLine("resBonus=" + F(ResBonus));
            foreach (DayLine d in History) b.AppendLine("h=" + d.Day + ";" + d.Happy + ";" + d.Bench + ";" + F(d.Delta));
            File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
        }

        public static State Load(string path)
        {
            if (!File.Exists(path)) return null;
            State s = new State();
            foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                int at = raw.IndexOf('=');
                if (at < 1) continue;
                string key = raw.Substring(0, at), v = raw.Substring(at + 1);
                switch (key)
                {
                    case "name": s.Name = v; break;
                    case "share": s.Share = P(v, 50f); break;
                    case "weekStart": s.WeekStart = P(v, 50f); break;
                    case "day": s.Day = I(v, -1); break;
                    case "week": s.Week = I(v, -1); break;
                    case "now": s.Now = Move.Parse(v); break;
                    case "next": s.Next = Move.Parse(v); break;
                    case "hasNext": s.HasNext = v == "1"; break;
                    case "scouted": s.Scouted = v == "1"; break;
                    case "adUntil": s.AdUntil = I(v, -1); break;
                    case "adWeek": s.AdWeek = I(v, -1); break;
                    case "weekEarn": s.WeekEarn = P(v, 0f); break;
                    case "weekDays": s.WeekDays = I(v, 0); break;
                    case "resKind": s.ResKind = v; break;
                    case "resDiff": s.ResDiff = P(v, 0f); break;
                    case "resBonus": s.ResBonus = P(v, 0f); break;
                    case "h":
                        string[] p = v.Split(';');
                        if (p.Length == 4) s.History.Add(new DayLine { Day = I(p[0], 0), Happy = I(p[1], 0), Bench = I(p[2], 0), Delta = P(p[3], 0f) });
                        break;
                }
            }
            s.Share = Math.Max(5f, Math.Min(95f, s.Share));
            return s;
        }
    }
}
