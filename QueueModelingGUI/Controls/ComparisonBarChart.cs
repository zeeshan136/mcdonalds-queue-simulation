using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using QueueModelingGUI.Models;

namespace QueueModelingGUI.Controls
{
    public sealed class ComparisonBarChart : Control
    {
        public static readonly StyledProperty<IReadOnlyList<ComparisonMetricRow>?> ItemsProperty =
            AvaloniaProperty.Register<ComparisonBarChart, IReadOnlyList<ComparisonMetricRow>?>(nameof(Items));

        static ComparisonBarChart()
        {
            AffectsRender<ComparisonBarChart>(ItemsProperty);
        }

        public IReadOnlyList<ComparisonMetricRow>? Items
        {
            get => GetValue(ItemsProperty);
            set => SetValue(ItemsProperty, value);
        }

        public override void Render(DrawingContext context)
        {
            base.Render(context);

            var rect = new Rect(0, 0, Bounds.Width, Bounds.Height);
            if (rect.Width < 100 || rect.Height < 100) return;

            var bgBrush = new SolidColorBrush(Color.Parse("#0B1324"));
            var borderPen = new Pen(new SolidColorBrush(Color.Parse("#1E293B")), 1);
            context.DrawRectangle(bgBrush, borderPen, rect, 8, 8);

            var blueBrush = new SolidColorBrush(Color.Parse("#38BDF8"));
            var orangeBrush = new SolidColorBrush(Color.Parse("#F97316"));
            var mutedBrush = new SolidColorBrush(Color.Parse("#94A3B8"));
            var textBrush = new SolidColorBrush(Color.Parse("#E2E8F0"));
            var gridPen = new Pen(new SolidColorBrush(Color.Parse("#1E293B")), 1);

            context.DrawRectangle(blueBrush, null, new Rect(20, 12, 10, 10), 2, 2);
            DrawLabel(context, "Analytical", 36, 10, 11, mutedBrush);
            context.DrawRectangle(orangeBrush, null, new Rect(112, 12, 10, 10), 2, 2);
            DrawLabel(context, "Simulation", 128, 10, 11, mutedBrush);

            var items = Items;
            if (items == null || items.Count == 0)
            {
                DrawLabel(context, "Calculate analytical model and run simulation to compare metrics.", 20, rect.Center.Y - 8, 12, mutedBrush);
                return;
            }

            const double leftPad = 42;
            const double rightPad = 20;
            const double topPad = 36;
            const double bottomPad = 34;

            var plotRect = new Rect(
                leftPad,
                topPad,
                Math.Max(10, rect.Width - leftPad - rightPad),
                Math.Max(10, rect.Height - topPad - bottomPad));

            double maxVal = 1.0;
            for (int i = 0; i < items.Count; i++)
            {
                if (double.IsFinite(items[i].AnalyticalNumeric) && items[i].AnalyticalNumeric > maxVal)
                    maxVal = items[i].AnalyticalNumeric;
                if (double.IsFinite(items[i].SimulationNumeric) && items[i].SimulationNumeric > maxVal)
                    maxVal = items[i].SimulationNumeric;
            }
            maxVal *= 1.15;

            for (int step = 0; step <= 4; step++)
            {
                double frac = step / 4.0;
                double y = plotRect.Bottom - frac * plotRect.Height;
                context.DrawLine(gridPen, new Point(plotRect.Left, y), new Point(plotRect.Right, y));
                DrawLabel(context, (frac * maxVal).ToString("F1", CultureInfo.InvariantCulture), 6, y - 7, 10, mutedBrush);
            }

            double groupWidth = plotRect.Width / items.Count;
            double barWidth = Math.Clamp(groupWidth * 0.28, 8, 28);
            double gap = Math.Clamp(groupWidth * 0.08, 3, 10);

            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                double cx = plotRect.Left + (i + 0.5) * groupWidth;

                double aVal = double.IsFinite(item.AnalyticalNumeric) ? Math.Max(0, item.AnalyticalNumeric) : 0;
                double sVal = double.IsFinite(item.SimulationNumeric) ? Math.Max(0, item.SimulationNumeric) : 0;

                double aH = (aVal / maxVal) * plotRect.Height;
                double sH = (sVal / maxVal) * plotRect.Height;

                var aRect = new Rect(cx - barWidth - gap * 0.5, plotRect.Bottom - aH, barWidth, aH);
                var sRect = new Rect(cx + gap * 0.5, plotRect.Bottom - sH, barWidth, sH);

                if (aH > 0.5)
                {
                    context.DrawRectangle(blueBrush, null, aRect, 3, 3);
                    DrawLabel(context, aVal.ToString("F2", CultureInfo.InvariantCulture), aRect.X - 2, Math.Max(topPad - 14, aRect.Y - 14), 9.5, blueBrush);
                }
                if (sH > 0.5)
                {
                    context.DrawRectangle(orangeBrush, null, sRect, 3, 3);
                    DrawLabel(context, sVal.ToString("F2", CultureInfo.InvariantCulture), sRect.X - 2, Math.Max(topPad - 14, sRect.Y - 14), 9.5, orangeBrush);
                }

                DrawLabel(context, item.Metric, cx - 10, plotRect.Bottom + 8, 11, textBrush);
            }
        }

        private static void DrawLabel(DrawingContext context, string text, double x, double y, double size, IBrush brush)
        {
            var ft = new FormattedText(
                text,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                Typeface.Default,
                size,
                brush);
            context.DrawText(ft, new Point(x, y));
        }
    }
}
