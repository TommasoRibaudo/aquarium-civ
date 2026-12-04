using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ExpeditionLab
{
    /// <summary>The dataviz skill's default palette (light surface), in fixed categorical order.</summary>
    public static class Pal
    {
        public static readonly string[] S = { "#257de0", "#f47230", "#00b894", "#f2a600", "#ee7fac", "#008a17", "#6a4ce2", "#ec4647" };
        public const string Text = "#191919", Text2 = "#666666", Grid = "#ececec", Axis = "#bdbdbd", Surface = "#ffffff", Ref = "#9c9c9c";
    }

    public sealed class Series
    {
        public string name, color;
        public List<(double x, double y)> pts = new List<(double, double)>();
        public List<(double x, double lo, double hi)> band;
        public bool dashed, markers;
    }

    static class F
    {
        public static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        public static string Esc(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

        public static double NiceStep(double span, int target = 6)
        {
            double raw = span / target, mag = Math.Pow(10, Math.Floor(Math.Log10(raw))), r = raw / mag;
            double nice = r < 1.5 ? 1 : r < 3 ? 2 : r < 7 ? 5 : 10;
            return nice * mag;
        }

        public static void Head(StringBuilder sb, int w, int h, string title, string subtitle)
        {
            sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{w}\" height=\"{h}\" viewBox=\"0 0 {w} {h}\" font-family=\"system-ui,-apple-system,Segoe UI,Helvetica,Arial,sans-serif\">\n");
            sb.Append($"<rect width=\"{w}\" height=\"{h}\" fill=\"{Pal.Surface}\"/>\n");
            sb.Append($"<text x=\"20\" y=\"26\" font-size=\"16\" font-weight=\"600\" fill=\"{Pal.Text}\">{Esc(title)}</text>\n");
            if (!string.IsNullOrEmpty(subtitle)) sb.Append($"<text x=\"20\" y=\"45\" font-size=\"12\" fill=\"{Pal.Text2}\">{Esc(subtitle)}</text>\n");
        }

        public static void Legend(StringBuilder sb, IEnumerable<(string name, string color, bool dashed)> items, double x, double y, double maxX)
        {
            double cx = x;
            foreach (var (name, color, dashed) in items)
            {
                double wText = name.Length * 6.6 + 30;
                if (cx + wText > maxX) { cx = x; y += 18; }
                sb.Append($"<line x1=\"{N(cx)}\" y1=\"{N(y - 4)}\" x2=\"{N(cx + 18)}\" y2=\"{N(y - 4)}\" stroke=\"{color}\" stroke-width=\"3\" stroke-linecap=\"round\"{(dashed ? " stroke-dasharray=\"5 4\"" : "")}/>");
                sb.Append($"<text x=\"{N(cx + 24)}\" y=\"{N(y)}\" font-size=\"12\" fill=\"{Pal.Text}\">{Esc(name)}</text>\n");
                cx += wText;
            }
        }
    }

    /// <summary>Line chart: one y-axis, recessive grid, a legend plus direct end labels, optional p10-p90 bands and reference lines.</summary>
    public sealed class LineChart
    {
        public string title, subtitle, xLabel, yLabel;
        public double x0, x1, y0, y1;
        public double xStep, yStep;
        public string yFormat = "0.##";
        public List<Series> series = new List<Series>();
        public List<(double y, string label)> hRefs = new List<(double, string)>();
        public List<(double x, string label)> vRefs = new List<(double, string)>();
        public int W = 780, H = 440;
        public double top = 84;   // room above the plot for the title and the legend (raise it for a long legend)
        public bool endLabels = true;

        public string Render()
        {
            var sb = new StringBuilder();
            F.Head(sb, W, H, title, subtitle);
            double L = 64, R = endLabels ? 150 : 24, T = top, B = 52;
            double pw = W - L - R, ph = H - T - B;
            double X(double x) => L + (x - x0) / (x1 - x0) * pw;
            double Y(double y) => T + ph - (y - y0) / (y1 - y0) * ph;
            F.Legend(sb, series.Select(s => (s.name, s.color, s.dashed)), L, 66, W - 20);
            double ys = yStep > 0 ? yStep : F.NiceStep(y1 - y0), xs = xStep > 0 ? xStep : F.NiceStep(x1 - x0, 8);
            for (double v = Math.Ceiling(y0 / ys) * ys; v <= y1 + 1e-9; v += ys)
            {
                sb.Append($"<line x1=\"{F.N(L)}\" y1=\"{F.N(Y(v))}\" x2=\"{F.N(L + pw)}\" y2=\"{F.N(Y(v))}\" stroke=\"{Pal.Grid}\" stroke-width=\"1\"/>");
                sb.Append($"<text x=\"{F.N(L - 8)}\" y=\"{F.N(Y(v) + 4)}\" font-size=\"11\" text-anchor=\"end\" fill=\"{Pal.Text2}\">{v.ToString(yFormat, CultureInfo.InvariantCulture)}</text>\n");
            }
            for (double v = Math.Ceiling(x0 / xs) * xs; v <= x1 + 1e-9; v += xs)
                sb.Append($"<text x=\"{F.N(X(v))}\" y=\"{F.N(T + ph + 18)}\" font-size=\"11\" text-anchor=\"middle\" fill=\"{Pal.Text2}\">{F.N(v)}</text>\n");
            sb.Append($"<line x1=\"{F.N(L)}\" y1=\"{F.N(T + ph)}\" x2=\"{F.N(L + pw)}\" y2=\"{F.N(T + ph)}\" stroke=\"{Pal.Axis}\"/>\n");
            sb.Append($"<text x=\"{F.N(L + pw / 2)}\" y=\"{F.N(H - 12)}\" font-size=\"12\" text-anchor=\"middle\" fill=\"{Pal.Text2}\">{F.Esc(xLabel)}</text>\n");
            sb.Append($"<text transform=\"translate(16 {F.N(T + ph / 2)}) rotate(-90)\" font-size=\"12\" text-anchor=\"middle\" fill=\"{Pal.Text2}\">{F.Esc(yLabel)}</text>\n");
            foreach (var (y, label) in hRefs)
            {
                if (y < y0 || y > y1) continue;
                sb.Append($"<line x1=\"{F.N(L)}\" y1=\"{F.N(Y(y))}\" x2=\"{F.N(L + pw)}\" y2=\"{F.N(Y(y))}\" stroke=\"{Pal.Ref}\" stroke-width=\"1.5\" stroke-dasharray=\"2 4\"/>");
                sb.Append($"<text x=\"{F.N(L + 6)}\" y=\"{F.N(Y(y) - 5)}\" font-size=\"11\" fill=\"{Pal.Text2}\">{F.Esc(label)}</text>\n");
            }
            foreach (var (x, label) in vRefs)
            {
                if (x < x0 || x > x1) continue;
                sb.Append($"<line x1=\"{F.N(X(x))}\" y1=\"{F.N(T)}\" x2=\"{F.N(X(x))}\" y2=\"{F.N(T + ph)}\" stroke=\"{Pal.Ref}\" stroke-width=\"1.5\" stroke-dasharray=\"2 4\"/>");
                sb.Append($"<text x=\"{F.N(X(x) + 4)}\" y=\"{F.N(T + 12)}\" font-size=\"11\" fill=\"{Pal.Text2}\">{F.Esc(label)}</text>\n");
            }
            foreach (var s in series.Where(s => s.band != null && s.band.Count > 1))
            {
                var up = string.Join(" ", s.band.Select(b => $"{F.N(X(b.x))},{F.N(Y(Math.Min(y1, b.hi)))}"));
                var dn = string.Join(" ", s.band.AsEnumerable().Reverse().Select(b => $"{F.N(X(b.x))},{F.N(Y(Math.Max(y0, b.lo)))}"));
                sb.Append($"<polygon points=\"{up} {dn}\" fill=\"{s.color}\" fill-opacity=\"0.13\" stroke=\"none\"/>\n");
            }
            var labels = new List<(double y, string text, string color)>();
            foreach (var s in series)
            {
                var pts = s.pts.Where(p => !double.IsNaN(p.y)).ToList();
                if (pts.Count == 0) continue;
                var d = string.Join(" ", pts.Select((p, i) => (i == 0 ? "M" : "L") + F.N(X(p.x)) + "," + F.N(Y(Math.Clamp(p.y, y0, y1)))));
                sb.Append($"<path d=\"{d}\" fill=\"none\" stroke=\"{s.color}\" stroke-width=\"2\" stroke-linejoin=\"round\" stroke-linecap=\"round\"{(s.dashed ? " stroke-dasharray=\"6 4\"" : "")}/>\n");
                if (s.markers)
                    foreach (var p in pts)
                        sb.Append($"<circle cx=\"{F.N(X(p.x))}\" cy=\"{F.N(Y(Math.Clamp(p.y, y0, y1)))}\" r=\"4\" fill=\"{s.color}\" stroke=\"{Pal.Surface}\" stroke-width=\"2\"><title>{F.Esc(s.name)}: x {F.N(p.x)}, y {p.y.ToString(yFormat, CultureInfo.InvariantCulture)}</title></circle>");
                var last = pts[^1];
                labels.Add((Y(Math.Clamp(last.y, y0, y1)), s.name, s.color));
            }
            if (endLabels)
            {
                labels.Sort((a, b) => a.y.CompareTo(b.y));
                for (int i = 1; i < labels.Count; i++)
                    if (labels[i].y - labels[i - 1].y < 14) labels[i] = (labels[i - 1].y + 14, labels[i].text, labels[i].color);
                foreach (var (y, text, color) in labels)
                {
                    sb.Append($"<rect x=\"{F.N(L + pw + 6)}\" y=\"{F.N(y - 4)}\" width=\"8\" height=\"3\" rx=\"1\" fill=\"{color}\"/>");
                    sb.Append($"<text x=\"{F.N(L + pw + 18)}\" y=\"{F.N(y + 4)}\" font-size=\"11\" fill=\"{Pal.Text}\">{F.Esc(text)}</text>\n");
                }
            }
            sb.Append("</svg>\n");
            return sb.ToString();
        }
    }

    /// <summary>Rows of categories, a dot (median) and whisker (p10-p90) per group: "when does X happen" charts.</summary>
    public sealed class RangeChart
    {
        public string title, subtitle, xLabel;
        public double x0, x1, xStep;
        public List<string> rows = new List<string>();
        public List<(string name, string color)> groups = new List<(string, string)>();
        public double[,,] v;   // [row, group, 0..2] = p10, p50, p90 (NaN = never); [.,.,3] = share that never got there
        public List<(double x, string label)> vRefs = new List<(double, string)>();
        public int W = 780;

        public string Render()
        {
            double rowH = 14 * groups.Count + 12;
            double L = 190, R = 70, T = 84, B = 52;
            int H = (int)(T + B + rowH * rows.Count);
            var sb = new StringBuilder();
            F.Head(sb, W, H, title, subtitle);
            double pw = W - L - R;
            double X(double x) => L + (x - x0) / (x1 - x0) * pw;
            F.Legend(sb, groups.Select(g => (g.name, g.color, false)), L, 66, W - 20);
            double xs = xStep > 0 ? xStep : F.NiceStep(x1 - x0, 8);
            double ph = rowH * rows.Count;
            for (double x = Math.Ceiling(x0 / xs) * xs; x <= x1 + 1e-9; x += xs)
            {
                sb.Append($"<line x1=\"{F.N(X(x))}\" y1=\"{F.N(T)}\" x2=\"{F.N(X(x))}\" y2=\"{F.N(T + ph)}\" stroke=\"{Pal.Grid}\"/>");
                sb.Append($"<text x=\"{F.N(X(x))}\" y=\"{F.N(T + ph + 18)}\" font-size=\"11\" text-anchor=\"middle\" fill=\"{Pal.Text2}\">{F.N(x)}</text>\n");
            }
            foreach (var (x, label) in vRefs)
            {
                sb.Append($"<line x1=\"{F.N(X(x))}\" y1=\"{F.N(T - 4)}\" x2=\"{F.N(X(x))}\" y2=\"{F.N(T + ph)}\" stroke=\"{Pal.Ref}\" stroke-width=\"1.5\" stroke-dasharray=\"2 4\"/>");
                sb.Append($"<text x=\"{F.N(X(x) + 3)}\" y=\"{F.N(T + ph + 34)}\" font-size=\"11\" fill=\"{Pal.Text2}\">{F.Esc(label)}</text>\n");
            }
            sb.Append($"<text x=\"{F.N(L + pw / 2)}\" y=\"{F.N(H - 8)}\" font-size=\"12\" text-anchor=\"middle\" fill=\"{Pal.Text2}\">{F.Esc(xLabel)}</text>\n");
            for (int r = 0; r < rows.Count; r++)
            {
                double ry = T + r * rowH;
                sb.Append($"<text x=\"{F.N(L - 10)}\" y=\"{F.N(ry + rowH / 2 + 4)}\" font-size=\"12\" text-anchor=\"end\" fill=\"{Pal.Text}\">{F.Esc(rows[r])}</text>\n");
                for (int g = 0; g < groups.Count; g++)
                {
                    double y = ry + 10 + g * 14;
                    double lo = v[r, g, 0], mid = v[r, g, 1], hi = v[r, g, 2], never = v[r, g, 3];
                    string col = groups[g].color;
                    if (double.IsNaN(mid))
                    {
                        sb.Append($"<text x=\"{F.N(X(x1) + 6)}\" y=\"{F.N(y + 4)}\" font-size=\"11\" fill=\"{Pal.Text2}\">never</text>");
                        continue;
                    }
                    if (!double.IsNaN(lo)) sb.Append($"<line x1=\"{F.N(X(lo))}\" y1=\"{F.N(y)}\" x2=\"{F.N(X(double.IsNaN(hi) ? x1 : Math.Min(hi, x1)))}\" y2=\"{F.N(y)}\" stroke=\"{col}\" stroke-width=\"2\" stroke-linecap=\"round\"/>");
                    sb.Append($"<circle cx=\"{F.N(X(mid))}\" cy=\"{F.N(y)}\" r=\"4.5\" fill=\"{col}\" stroke=\"{Pal.Surface}\" stroke-width=\"2\"><title>{F.Esc(rows[r])}, {F.Esc(groups[g].name)}: median day {mid:0.0}, p10-p90 {lo:0.0}-{hi:0.0}, never {never:P0}</title></circle>");
                    if (never >= 0.05) sb.Append($"<text x=\"{F.N(X(x1) + 6)}\" y=\"{F.N(y + 4)}\" font-size=\"10\" fill=\"{Pal.Text2}\">{never:P0} never</text>");
                }
            }
            sb.Append("</svg>\n");
            return sb.ToString();
        }
    }

    /// <summary>Grouped vertical bars (2px surface gap between neighbours), values labelled above when asked.</summary>
    public sealed class BarChart
    {
        public string title, subtitle, yLabel, yFormat = "0.##";
        public double y0 = 0, y1, yStep;
        public List<string> cats = new List<string>();
        public List<(string name, string color)> groups = new List<(string, string)>();
        public double[,] v;   // [cat, group]
        public List<(double y, string label)> hRefs = new List<(double, string)>();
        public bool valueLabels;
        public int W = 780, H = 420;
        public double top = 84;

        public string Render()
        {
            var sb = new StringBuilder();
            F.Head(sb, W, H, title, subtitle);
            double L = 64, R = 24, T = top, B = 52;
            double pw = W - L - R, ph = H - T - B;
            double Y(double y) => T + ph - (y - y0) / (y1 - y0) * ph;
            F.Legend(sb, groups.Select(g => (g.name, g.color, false)), L, 66, W - 20);
            double ys = yStep > 0 ? yStep : F.NiceStep(y1 - y0);
            for (double y = y0; y <= y1 + 1e-9; y += ys)
            {
                sb.Append($"<line x1=\"{F.N(L)}\" y1=\"{F.N(Y(y))}\" x2=\"{F.N(L + pw)}\" y2=\"{F.N(Y(y))}\" stroke=\"{Pal.Grid}\"/>");
                sb.Append($"<text x=\"{F.N(L - 8)}\" y=\"{F.N(Y(y) + 4)}\" font-size=\"11\" text-anchor=\"end\" fill=\"{Pal.Text2}\">{y.ToString(yFormat, CultureInfo.InvariantCulture)}</text>\n");
            }
            sb.Append($"<text transform=\"translate(16 {F.N(T + ph / 2)}) rotate(-90)\" font-size=\"12\" text-anchor=\"middle\" fill=\"{Pal.Text2}\">{F.Esc(yLabel)}</text>\n");
            double cw = pw / cats.Count, gw = (cw * 0.78) / groups.Count;
            for (int c = 0; c < cats.Count; c++)
            {
                double cx = L + c * cw + cw * 0.11;
                sb.Append($"<text x=\"{F.N(L + c * cw + cw / 2)}\" y=\"{F.N(T + ph + 18)}\" font-size=\"11\" text-anchor=\"middle\" fill=\"{Pal.Text}\">{F.Esc(cats[c])}</text>\n");
                for (int g = 0; g < groups.Count; g++)
                {
                    double val = v[c, g];
                    if (double.IsNaN(val)) continue;
                    double top = Y(Math.Min(val, y1)), bottom = Y(y0);
                    double x = cx + g * gw + 1, w = Math.Max(1, gw - 2);
                    double h = Math.Max(0, bottom - top);
                    double rr = Math.Min(4, h);
                    // rounded data end, square at the baseline
                    sb.Append($"<path d=\"M{F.N(x)},{F.N(bottom)} V{F.N(top + rr)} Q{F.N(x)},{F.N(top)} {F.N(x + rr)},{F.N(top)} H{F.N(x + w - rr)} Q{F.N(x + w)},{F.N(top)} {F.N(x + w)},{F.N(top + rr)} V{F.N(bottom)} Z\" fill=\"{groups[g].color}\"><title>{F.Esc(cats[c])}, {F.Esc(groups[g].name)}: {val.ToString(yFormat, CultureInfo.InvariantCulture)}</title></path>");
                    if (valueLabels) sb.Append($"<text x=\"{F.N(x + w / 2)}\" y=\"{F.N(top - 4)}\" font-size=\"10\" text-anchor=\"middle\" fill=\"{Pal.Text2}\">{val.ToString(yFormat, CultureInfo.InvariantCulture)}</text>");
                }
            }
            sb.Append($"<line x1=\"{F.N(L)}\" y1=\"{F.N(Y(y0))}\" x2=\"{F.N(L + pw)}\" y2=\"{F.N(Y(y0))}\" stroke=\"{Pal.Axis}\"/>\n");
            foreach (var (y, label) in hRefs)
            {
                sb.Append($"<line x1=\"{F.N(L)}\" y1=\"{F.N(Y(y))}\" x2=\"{F.N(L + pw)}\" y2=\"{F.N(Y(y))}\" stroke=\"{Pal.Ref}\" stroke-width=\"1.5\" stroke-dasharray=\"2 4\"/>");
                sb.Append($"<text x=\"{F.N(L + pw - 4)}\" y=\"{F.N(Y(y) - 5)}\" font-size=\"11\" text-anchor=\"end\" fill=\"{Pal.Text2}\">{F.Esc(label)}</text>\n");
            }
            sb.Append("</svg>\n");
            return sb.ToString();
        }
    }

    /// <summary>Tornado: each knob's low and high setting as bars from the baseline value.</summary>
    public sealed class Tornado
    {
        public string title, subtitle, xLabel, fmt = "0.##";
        public double baseline, x0, x1;
        public List<(string knob, string lowLabel, double low, string highLabel, double high)> rows = new List<(string, string, double, string, double)>();
        public List<(double x, string label)> vRefs = new List<(double, string)>();
        public int W = 780;

        public string Render()
        {
            double L = 200, R = 40, T = 84, B = 52, rowH = 26;
            var ordered = rows.OrderByDescending(r => Math.Abs(r.high - r.low)).ToList();
            int H = (int)(T + B + rowH * ordered.Count);
            var sb = new StringBuilder();
            F.Head(sb, W, H, title, subtitle);
            double pw = W - L - R;
            double X(double x) => L + (Math.Clamp(x, x0, x1) - x0) / (x1 - x0) * pw;
            F.Legend(sb, new[] { ("low setting", Pal.S[0], false), ("high setting", Pal.S[1], false) }, L, 66, W - 20);
            double xs = F.NiceStep(x1 - x0, 8), ph = rowH * ordered.Count;
            for (double x = Math.Ceiling(x0 / xs) * xs; x <= x1 + 1e-9; x += xs)
            {
                sb.Append($"<line x1=\"{F.N(X(x))}\" y1=\"{F.N(T)}\" x2=\"{F.N(X(x))}\" y2=\"{F.N(T + ph)}\" stroke=\"{Pal.Grid}\"/>");
                sb.Append($"<text x=\"{F.N(X(x))}\" y=\"{F.N(T + ph + 18)}\" font-size=\"11\" text-anchor=\"middle\" fill=\"{Pal.Text2}\">{x.ToString(fmt, CultureInfo.InvariantCulture)}</text>\n");
            }
            foreach (var (x, label) in vRefs)
            {
                sb.Append($"<line x1=\"{F.N(X(x))}\" y1=\"{F.N(T)}\" x2=\"{F.N(X(x))}\" y2=\"{F.N(T + ph)}\" stroke=\"{Pal.Ref}\" stroke-width=\"1.5\" stroke-dasharray=\"2 4\"/>");
                sb.Append($"<text x=\"{F.N(X(x) + 3)}\" y=\"{F.N(T - 4)}\" font-size=\"10\" fill=\"{Pal.Text2}\">{F.Esc(label)}</text>\n");
            }
            sb.Append($"<text x=\"{F.N(L + pw / 2)}\" y=\"{F.N(H - 10)}\" font-size=\"12\" text-anchor=\"middle\" fill=\"{Pal.Text2}\">{F.Esc(xLabel)}</text>\n");
            for (int i = 0; i < ordered.Count; i++)
            {
                var r = ordered[i];
                double y = T + i * rowH + 4, h = rowH - 10;
                sb.Append($"<text x=\"{F.N(L - 10)}\" y=\"{F.N(y + h / 2 + 4)}\" font-size=\"12\" text-anchor=\"end\" fill=\"{Pal.Text}\">{F.Esc(r.knob)}</text>\n");
                void Bar(double val, string col, string label, double dy, double hh)
                {
                    double a = X(Math.Min(baseline, val)), b = X(Math.Max(baseline, val));
                    sb.Append($"<rect x=\"{F.N(a)}\" y=\"{F.N(y + dy)}\" width=\"{F.N(Math.Max(1.5, b - a))}\" height=\"{F.N(hh)}\" rx=\"2\" fill=\"{col}\"><title>{F.Esc(r.knob)} {F.Esc(label)}: {val.ToString(fmt, CultureInfo.InvariantCulture)}</title></rect>");
                    bool right = val >= baseline;
                    sb.Append($"<text x=\"{F.N(right ? b + 4 : a - 4)}\" y=\"{F.N(y + dy + hh - 1)}\" font-size=\"10\" text-anchor=\"{(right ? "start" : "end")}\" fill=\"{Pal.Text2}\">{F.Esc(label)}</text>");
                }
                Bar(r.low, Pal.S[0], r.lowLabel, 0, h / 2 - 1);
                Bar(r.high, Pal.S[1], r.highLabel, h / 2 + 1, h / 2 - 1);
            }
            sb.Append($"<line x1=\"{F.N(X(baseline))}\" y1=\"{F.N(T - 2)}\" x2=\"{F.N(X(baseline))}\" y2=\"{F.N(T + ph)}\" stroke=\"{Pal.Text}\" stroke-width=\"1.5\"/>");
            sb.Append($"<text x=\"{F.N(X(baseline))}\" y=\"{F.N(T + ph + 34)}\" font-size=\"11\" text-anchor=\"middle\" fill=\"{Pal.Text}\">baseline {baseline.ToString(fmt, CultureInfo.InvariantCulture)}</text>");
            sb.Append("</svg>\n");
            return sb.ToString();
        }
    }
}
