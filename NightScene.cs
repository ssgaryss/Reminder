using System;
using System.Windows;
using System.Windows.Media;

namespace RestReminder
{
    // One resolution-independent illustration shared by the clock and the reminder.
    public sealed class NightScene : FrameworkElement
    {
        private static SolidColorBrush Ink(string hex) =>
            new SolidColorBrush((Color)ColorConverter.ConvertFromString("#" + hex));

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            dc.PushTransform(new ScaleTransform(ActualWidth / 440, ActualHeight / 226));
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, 440, 250), 21, 21));

            void Fill(string color, string path) => dc.DrawGeometry(Ink(color), null, Geometry.Parse(path));
            void Glow(double x, double y, double r, string color)
            {
                var light = new RadialGradientBrush(Ink(color).Color, Ink("00" + color.Substring(2)).Color);
                dc.DrawEllipse(light, null, new Point(x, y), r, r);
            }
            var sky = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            foreach (var stop in new[] { ("131934", 0.0), ("273568", .40), ("766BA0", .64),
                                         ("F7AE91", .78), ("242C53", 1.0) })
                sky.GradientStops.Add(new GradientStop(Ink(stop.Item1).Color, stop.Item2));
            dc.DrawRectangle(sky, null, new Rect(0, 0, 440, 226));
            Glow(334, 85, 92, "36FFCC83");
            Glow(334, 85, 48, "42FFE4AB");
            Fill("FFF1C1", "M342 58 A28 28 0 1 0 361 96 A26 26 0 0 1 342 58Z");

            var random = new Random(42);
            for (int i = 0; i < 105; ++i)
            {
                double x = random.Next(4, 438), y = random.Next(2, 144);
                if (x < 205 && y < 127 || x > 298 && x < 368 && y > 51 && y < 120) continue;
                double r = .27 + random.NextDouble() * .75;
                dc.DrawEllipse(Ink(i % 3 == 0 ? "D2FFEDC7" : "89CEE0FF"), null, new Point(x, y), r, r);
            }
            foreach (var star in new[] { (280, 61), (376, 72), (300, 107), (223, 35), (82, 52), (190, 94) })
            {
                dc.PushTransform(new TranslateTransform(star.Item1, star.Item2));
                Fill("D8FFF9E4", "M0 -4 L.8 -.8 3.2 0 .8 .8 0 4 -.8 .8 -3.2 0 -.8 -.8Z");
                dc.Pop();
            }
            var trail = new LinearGradientBrush(Ink("F4FAF3E4").Color, Ink("00FAF3E4").Color, 0);
            dc.DrawGeometry(trail, null, Geometry.Parse("M216 75L265 48 217 76Z"));
            Fill("45FFCECF", "M175 133 Q190 130 211 131 Q225 125 241 130 L279 132Z M320 129 Q352 124 376 126 Q396 119 422 125 L440 124 440 129Z");
            Fill("28FFE8D4", "M52 134 Q82 130 108 132 Q128 127 154 133Z M265 142 Q292 136 328 141Z");

            // Layers of distant ridges and their reflection in the lake.
            Fill("69659B", "M0 132 L49 149 67 145 110 158 148 143 165 147 193 138 244 157 263 154 286 142 294 144 321 133 343 141 367 132 386 138 440 123 V192 H0Z");
            Fill("454E83", "M0 124 L54 139 78 138 120 155 139 152 163 158 192 153 221 162 249 166 275 159 300 156 335 145 347 147 407 125 440 129 V185 H0Z");
            Fill("303962", "M0 132 Q65 147 127 163 L152 162 185 169 221 171 241 175 H0Z M237 175 Q273 166 305 165 L363 147 440 141 V179Z");
            var water = new LinearGradientBrush(Ink("9E86AA").Color, Ink("30395F").Color, 90);
            dc.DrawRectangle(water, null, new Rect(0, 175, 440, 51));
            for (int i = 0; i < 62; ++i)
            {
                int x = random.Next(99, 303), y = random.Next(175, 219);
                dc.DrawRectangle(Ink(x > 205 && x < 255 ? "75FFCEAA" : "44676BA4"), null,
                    new Rect(x, y, random.Next(5, 29), .45 + random.NextDouble()));
            }

            var pine = Geometry.Parse("M0 0L-10 30 -5 28 -16 51 -9 48 -21 72 -14 69 -26 94 -3 88 -3 100 3 100 3 88 25 94 13 69 20 73 8 47 15 51 4 28 9 31Z");
            void Tree(double x, double y, double h, string color)
            {
                dc.PushTransform(new TranslateTransform(x, y - h));
                dc.PushTransform(new ScaleTransform(h / 100, h / 100));
                dc.DrawGeometry(Ink(color), null, pine);
                dc.Pop();
                dc.Pop();
            }
            for (int x = -2; x < 165; x += 4)
                Tree(x, 158 + x / 7.5, random.Next(7, 26), "242D53");
            for (int x = 308; x < 447; x += 4)
                Tree(x, 184 - (x - 308) / 6.0, random.Next(14, 39), "252D4E");
            Fill("242D53", "M0 144 L110 170 176 178 194 182 H0Z");
            Fill("1C2445", "M257 191Q270 185 287 185Q303 174 347 170L440 141V205Z");

            // A lit cabin on the far bank.
            Tree(308, 183, 35, "161F3A");
            Tree(295, 186, 24, "1C2546");
            Fill("191E37", "M349 141H355V156H349Z M313 179 V161 L327 145 365 160 V177Z");
            Fill("503845", "M313 178V161L327 146 339 161V177Z");
            Fill("141A32", "M306 165L326 141H355L371 162 339 163 326 148 312 165Z");
            Fill("CAA196", "M306 165L326 140H355L371 162 354 143H327Z");
            Fill("FFCF79", "M320 165H324V170H320Z M325 165H329V170H325Z M320 171H324V175H320Z M325 171H329V175H325Z M346 165H352V171H346Z M355 165H361V171H355Z");
            Glow(324, 170, 23, "62FF9C37");
            Glow(354, 168, 20, "49FF9C37");
            Fill("4BD7D2DF", "M351 140 C350 133 337 138 337 125 C339 133 351 130 353 140Z");

            Fill("171E38", "M0 163Q50 167 79 184 Q153 186 179 197Q136 201 121 226H0Z");
            Fill("13172A", "M0 182 Q44 179 77 197 T200 213 Q246 210 274 200 T356 179 Q397 180 440 154 V226H0Z");
            foreach (var tree in new[] { (5, 190, 86), (22, 198, 62), (41, 197, 47), (57, 196, 35),
                (79, 206, 43), (93, 205, 28), (111, 210, 21), (273, 205, 16), (366, 190, 30),
                (383, 188, 52), (402, 185, 67), (423, 179, 88), (439, 182, 62) })
                Tree(tree.Item1, tree.Item2, tree.Item3, "13172A");
            dc.Pop();
            dc.Pop();
        }
    }
}
