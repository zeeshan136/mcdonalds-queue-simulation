using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using QueueModelingGUI.Models;

namespace QueueModelingGUI.Controls
{
    public sealed class QueueTimelineChart : Control
    {
        public static readonly StyledProperty<IReadOnlyList<TimelinePoint>?> PointsProperty =
            AvaloniaProperty.Register<QueueTimelineChart, IReadOnlyList<TimelinePoint>?>(nameof(Points));

        public static readonly StyledProperty<double> HorizonMinutesProperty =
            AvaloniaProperty.Register<QueueTimelineChart, double>(nameof(HorizonMinutes), 480.0);

        static QueueTimelineChart()
        {
            AffectsRender<QueueTimelineChart>(PointsProperty, HorizonMinutesProperty);
        }

        public IReadOnlyList<TimelinePoint>? Points
        {
            get => GetValue(PointsProperty);
            set => SetValue(PointsProperty, value);
        }

        public double HorizonMinutes
        {
            get => GetValue(HorizonMinutesProperty);
            set => SetValue(HorizonMinutesProperty, value);
        }

        public override void Render(DrawingContext context)
        {
            base.Render(context);

            var rect = new Rect(0, 0, Bounds.Width, Bounds.Height);
            if (rect.Width < 80 || rect.Height < 80) return;

            var bgBrush = new SolidColorBrush(Color.Parse("#0B1324"));
            var borderPen = new Pen(new SolidColorBrush(Color.Parse("#1E293B")), 1);
            context.DrawRectangle(bgBrush, borderPen, rect, 8, 8);

            const double leftPad = 46;
            const double rightPad = 20;
            const double topPad = 32;
            const double bottomPad = 30;

            var plotRect = new Rect(
                leftPad,
                topPad,
                Math.Max(10, rect.Width - leftPad - rightPad),
                Math.Max(10, rect.Height - topPad - bottomPad));

            // Legend
            var orangeBrush = new SolidColorBrush(Color.Parse("#F97316"));
            var blueBrush = new SolidColorBrush(Color.Parse("#38BDF8"));
            var mutedBrush = new SolidColorBrush(Color.Parse("#94A3B8"));
            var gridPen = new Pen(new SolidColorBrush(Color.Parse("#1E293B")), 1);

            context.DrawRectangle(orangeBrush, null, new Rect(leftPad, 10, 12, 4), 2, 2);
            DrawLabel(context, "Queue Length", leftPad + 18, 5, 11, mutedBrush);
            context.DrawRectangle(blueBrush, null, new Rect(leftPad + 115, 10, 12, 4), 2, 2);
            DrawLabel(context, "Avg Queue (Lq)", leftPad + 133, 5, 11, mutedBrush);

            var points = Points;
            if (points == null || points.Count < 2)
            {
                DrawLabel(context, "Start the simulation to plot live queue dynamics.", plotRect.X + 16, plotRect.Center.Y - 8, 12, mutedBrush);
                return;
            }

            double maxY = 4.0;
            double maxX = Math.Max(1.0, HorizonMinutes);
            for (int i = 0; i < points.Count; i++)
            {
                if (points[i].QueueLength > maxY) maxY = points[i].QueueLength;
                if (points[i].AvgQueueLength > maxY) maxY = points[i].AvgQueueLength;
                if (points[i].Time > maxX) maxX = points[i].Time;
            }
            maxY = Math.Ceiling(maxY * 1.15);

            // Grid lines (4 steps)
            for (int step = 0; step <= 4; step++)
            {
                double frac = step / 4.0;
                double y = plotRect.Bottom - frac * plotRect.Height;
                context.DrawLine(gridPen, new Point(plotRect.Left, y), new Point(plotRect.Right, y));
                double val = frac * maxY;
                DrawLabel(context, val.ToString("F1", CultureInfo.InvariantCulture), 8, y - 7, 10, mutedBrush);
            }

            // X-axis labels
            for (int step = 0; step <= 4; step++)
            {
                double frac = step / 4.0;
                double x = plotRect.Left + frac * plotRect.Width;
                double tVal = frac * maxX;
                DrawLabel(context, $"{tVal:F0}m", x - 12, plotRect.Bottom + 6, 10, mutedBrush);
            }

            // Polylines
            var qGeo = new StreamGeometry();
            var avgGeo = new StreamGeometry();
            using (var ctxQ = qGeo.Open())
            using (var ctxAvg = avgGeo.Open())
            {
                for (int i = 0; i < points.Count; i++)
                {
                    double x = plotRect.Left + (points[i].Time / maxX) * plotRect.Width;
                    double yQ = plotRect.Bottom - (points[i].QueueLength / maxY) * plotRect.Height;
                    double yAvg = plotRect.Bottom - (points[i].AvgQueueLength / maxY) * plotRect.Height;

                    var ptQ = new Point(x, yQ);
                    var ptAvg = new Point(x, yAvg);

                    if (i == 0)
                    {
                        ctxQ.BeginFigure(ptQ, false);
                        ctxAvg.BeginFigure(ptAvg, false);
                    }
                    else
                    {
                        ctxQ.LineTo(ptQ);
                        ctxAvg.LineTo(ptAvg);
                    }
                }
            }

            context.DrawGeometry(null, new Pen(orangeBrush, 2.0), qGeo);
            context.DrawGeometry(null, new Pen(blueBrush, 2.0), avgGeo);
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
