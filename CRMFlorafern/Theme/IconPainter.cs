using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace CRMFlorafern.Theme
{
    public enum IconKind
    {
        Home, Users, UserPlus, Receipt, Calendar, Star, Megaphone, Card, Bell, Chart, Trend, Clipboard, File, Gear, SignOut, Store, Plus, Search, CheckCircle, Cake, Heart, Lock
    }

    /// <summary>
    /// Draws the Florafern line icons (all the same style) with GDI+.
    /// Each icon is a tiny drawing script on a 24 x 24 grid:
    ///   L x y x y ...     line through the points
    ///   E x y w h         ellipse outline
    ///   A x y w h a s     arc of an ellipse (start angle, sweep)
    /// Use:  IconPainter.Draw(g, IconKind.Home, new RectangleF(10, 10, 18, 18), Color.Gray);
    /// Place in: CRMFlorafern.winforms/Theme/IconPainter.cs  (replaces the previous version: adds Cake and Heart)
    /// </summary>
    public static class IconPainter
    {
        private static readonly Dictionary<IconKind, string> Defs = new()
        {
            [IconKind.Home] = "L 4 20 4 10 12 3.5 20 10 20 20 4 20; L 9.5 20 9.5 14 14.5 14 14.5 20",
            [IconKind.Users] = "E 4 4 8 8; A 1 15 14 12 180 180; A 12.6 4.2 7 7 -90 180; A 13.5 15 10 12 -90 90",
            [IconKind.UserPlus] = "E 4 4 8 8; A 1 15 14 12 180 180; L 19 8 19 14; L 16 11 22 11",
            [IconKind.Receipt] = "L 6 3 18 3 18 21 15 19 12 21 9 19 6 21 6 3; L 9 8 15 8; L 9 12 15 12",
            [IconKind.Calendar] = "L 4 6 20 6 20 20 4 20 4 6; L 4 10 20 10; L 8 3 8 7; L 16 3 16 7",
            [IconKind.Star] = "L 12 3 14.6 9 21 9.6 16.2 13.8 17.6 20.2 12 16.9 6.4 20.2 7.8 13.8 3 9.6 9.4 9 12 3",
            [IconKind.Megaphone] = "L 3 10 3 14 7 14 16 19 16 5 7 10 3 10; L 7 14 8 19 10 19 9.2 14.6",
            [IconKind.Card] = "L 3 6 21 6 21 18 3 18 3 6; L 3 10 21 10; L 6 15 10 15",
            [IconKind.Bell] = "A 6 4 12 12 180 180; L 6 10 6 15 4 18 20 18 18 15 18 10; A 10 18.5 4 3.5 0 180",
            [IconKind.Chart] = "L 4 20 20 20; L 7 17 7 12; L 12 17 12 6; L 17 17 17 10",
            [IconKind.Trend] = "L 3 17 9 11 13 15 21 7; L 15 7 21 7 21 13",
            [IconKind.Clipboard] = "L 9 4 6 4 6 21 18 21 18 4 15 4; L 9 2.5 15 2.5 15 6 9 6 9 2.5; L 9 11 15 11; L 9 15 15 15",
            [IconKind.File] = "L 6 3 14 3 19 8 19 21 6 21 6 3; L 14 3 14 8 19 8; L 9 13 16 13; L 9 17 16 17",
            [IconKind.Gear] = "E 8.5 8.5 7 7; E 6.2 6.2 11.6 11.6; L 17.5 14.3 20.2 15.4; L 14.3 17.5 15.4 20.2; L 9.7 17.5 8.6 20.2; L 6.5 14.3 3.8 15.4; L 6.5 9.7 3.8 8.6; L 9.7 6.5 8.6 3.8; L 14.3 6.5 15.4 3.8; L 17.5 9.7 20.2 8.6",
            [IconKind.SignOut] = "L 9 4 5 4 5 20 9 20; L 10 12 20 12; L 16 8 20 12 16 16",
            [IconKind.Store] = "L 4 9 6 4 18 4 20 9 4 9; L 5 9 5 20 19 20 19 9; L 10 20 10 14 14 14 14 20",
            [IconKind.Plus] = "L 12 5 12 19; L 5 12 19 12",
            [IconKind.Search] = "E 4 4 12 12; L 14 14 19.5 19.5",
            [IconKind.CheckCircle] = "E 3 3 18 18; L 8 12 11 15 16 9",
            [IconKind.Cake] = "L 4 21 20 21; L 5 21 5 14 19 14 19 21; L 5 17.5 8.5 15.5 12 17.5 15.5 15.5 19 17.5; L 12 14 12 9.5; E 10.9 4.6 2.2 3.4",
            [IconKind.Heart] = "L 12.0 7.9 12.1 7.3 12.7 5.9 14.1 4.3 16.3 3.4 18.9 3.6 21.1 5.0 22.4 7.3 22.4 9.9 21.1 12.5 18.9 14.8 16.3 17.0 14.1 19.0 12.7 20.8 12.1 22.0 12.0 22.4 11.9 22.0 11.3 20.8 9.9 19.0 7.7 17.0 5.1 14.8 2.9 12.5 1.6 9.9 1.6 7.3 2.9 5.0 5.1 3.6 7.7 3.4 9.9 4.3 11.3 5.9 11.9 7.3 12.0 7.9",
            [IconKind.Lock] = "L 5 11 19 11 19 21 5 21 5 11; A 8 4 8 10 180 180; L 8 9 8 11; L 16 9 16 11; L 12 15 12 17",
        };

        private readonly record struct Prim(char Kind, float[] V);

        private static readonly Dictionary<IconKind, List<Prim>> Cache = new();

        public static void Draw(
            Graphics g,
            IconKind kind,
            RectangleF bounds,
            Color color,
            float stroke = 1.9f)
        {
            var prims = Get(kind);
            var state = g.Save();

            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;

                float scale = Math.Min(bounds.Width, bounds.Height) / 24f;
                g.TranslateTransform(bounds.X, bounds.Y);
                g.ScaleTransform(scale, scale);

                using var pen = new Pen(color, stroke)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round
                };

                foreach (var p in prims)
                {
                    switch (p.Kind)
                    {
                        case 'L':
                            {
                                var pts = new PointF[p.V.Length / 2];
                                for (int i = 0; i < pts.Length; i++)
                                    pts[i] = new PointF(p.V[i * 2], p.V[i * 2 + 1]);
                                if (pts.Length >= 2)
                                    g.DrawLines(pen, pts);
                                break;
                            }

                        case 'E':
                            g.DrawEllipse(pen, p.V[0], p.V[1], p.V[2], p.V[3]);
                            break;

                        case 'A':
                            g.DrawArc(pen, p.V[0], p.V[1], p.V[2], p.V[3], p.V[4], p.V[5]);
                            break;
                    }
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

        private static List<Prim> Get(IconKind kind)
        {
            if (Cache.TryGetValue(kind, out var cached))
                return cached;

            var list = new List<Prim>();

            foreach (string command in Defs[kind].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var parts = command.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2)
                    continue;

                var values = new float[parts.Length - 1];
                for (int i = 1; i < parts.Length; i++)
                    values[i - 1] = float.Parse(parts[i], CultureInfo.InvariantCulture);

                list.Add(new Prim(parts[0][0], values));
            }

            Cache[kind] = list;
            return list;
        }
    }
}
