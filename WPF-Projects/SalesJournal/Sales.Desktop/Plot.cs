using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Sales.Core;
using static Sales.Core.Numbers;

namespace Sales.Desktop;

// Обе диаграммы используют одни и те же оси и правила отображения пропусков.
public class Plot : FrameworkElement
{
    private List<PointData> points = new();
    private string title = "";
    private int hover = -1;
    private double left, span;
    private static readonly Brush ActualBrush = new SolidColorBrush(Color.FromRgb(21, 107, 97)), PlanBrush = new SolidColorBrush(Color.FromRgb(186, 114, 41));
    public void Show(List<PointData> values, string name)
    {
        points = values;
        title = name;
        hover = -1;
        InvalidateVisual();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (span <= 0 || points.Count == 0) return;
        int i = (int)Math.Round((e.GetPosition(this).X - left) / span * (points.Count - 1));
        i = Math.Clamp(i, 0, points.Count - 1);
        if (hover == i) return;
        hover = i;
        InvalidateVisual();
    }
    protected override void OnMouseLeave(MouseEventArgs e) { hover = -1; InvalidateVisual(); }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, w, h));
        if (w < 250 || h < 90) return;
        FormattedText Text(string text, Brush brush) => new(text, Ru, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 12, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        void Label(string s, double x, double y, Brush brush, double align = 0)
        {
            var label = Text(s, brush);
            dc.DrawText(label, new Point(Math.Max(0, Math.Min(w - label.Width, x - align * label.Width)), y));
        }
        if (hover < 0) Label(title, 0, 4, Brushes.Black);
        Label("┄┄ План", w - 134, 4, PlanBrush);
        Label("━━ Факт", w - 67, 4, ActualBrush);
        var known = points.SelectMany(p => new[] { p.Plan, p.Fact }).OfType<decimal>().ToArray();
        if (known.Length == 0)
        {
            Label("Нет данных для графика", w / 2, h / 2, Brushes.DimGray, .5);
            return;
        }
        decimal low = Math.Min(0, known.Min()), high = Math.Max(0, known.Max());
        if (low == high) high = 1;
        double top = 36, bottom = h - 26;
        left = Math.Max(Text(F(high), ActualBrush).Width, Text(F(low), ActualBrush).Width) + 22;
        span = w - left - 38;
        double X(int i) => left + (points.Count == 1 ? span / 2 : i * span / (points.Count - 1));
        double Y(decimal value) => bottom - (bottom - top) * (double)((value - low) / (high - low));
        int ticks = h < 185 ? 2 : 4;
        for (int j = 0; j <= ticks; j++)
        {
            decimal amount = low + (high - low) * j / ticks;
            double y = Y(amount);
            Label(F(amount), left - 7, y - 9, Brushes.DimGray, 1);
            dc.DrawLine(new Pen(new SolidColorBrush(Color.FromRgb(220, 229, 227)), 1), new Point(left, y), new Point(left + span, y));
        }
        int stride = Math.Max(1, (int)Math.Ceiling(points.Count * 64 / span));
        for (int i = 0; i < points.Count; i += stride)
            Label(points[i].Label, X(i), bottom + 5, Brushes.DimGray, .5);

        void Series(Func<PointData, decimal?> selector, Brush brush)
        {
            var pen = new Pen(brush, brush == PlanBrush ? 1.8 : 2.4);
            if (brush == PlanBrush) pen.DashStyle = DashStyles.Dash;
            Point? previous = null;
            for (int i = 0; i < points.Count; i++)
            {
                if (selector(points[i]) is not decimal number) { previous = null; continue; }
                var current = new Point(X(i), Y(number));
                if (previous != null) dc.DrawLine(pen, previous.Value, current);
                if (previous == null || points.Count < 65 || i == hover)
                    dc.DrawEllipse(brush, new Pen(Brushes.White, 1), current, i == hover ? 5 : 3.6, i == hover ? 5 : 3.6);
                previous = current;
            }
        }
        Series(p => p.Plan, PlanBrush);
        Series(p => p.Fact, ActualBrush);
        if (hover >= 0 && hover < points.Count)
        {
            var p = points[hover];
            dc.DrawLine(new Pen(Brushes.Gray, 1), new(X(hover), top), new(X(hover), bottom));
            Label($"{p.Label}     План {F(p.Plan)}     Факт {F(p.Fact)}     {P(p.Fact, p.Plan)}",
                w / 2, 4, Brushes.Black, .5);
        }
    }
}
