using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using QueueModelingGUI.Models;

namespace QueueModelingGUI.Controls
{
    public sealed class ServerUtilizationTimelineChart : Control
    {
        private readonly record struct TimelineHit(Rect Bounds, string Tooltip);

        public static readonly StyledProperty<IReadOnlyList<ServerStatusItem>?> ServersProperty =
            AvaloniaProperty.Register<ServerUtilizationTimelineChart, IReadOnlyList<ServerStatusItem>?>(nameof(Servers));

        public static readonly StyledProperty<IReadOnlyList<CustomerRecord>?> CustomersProperty =
            AvaloniaProperty.Register<ServerUtilizationTimelineChart, IReadOnlyList<CustomerRecord>?>(nameof(Customers));

        public static readonly StyledProperty<double> CurrentTimeProperty =
            AvaloniaProperty.Register<ServerUtilizationTimelineChart, double>(nameof(CurrentTime));

        private readonly List<TimelineHit> _hits = new();

        static ServerUtilizationTimelineChart()
        {
            AffectsRender<ServerUtilizationTimelineChart>(ServersProperty, CustomersProperty, CurrentTimeProperty);
        }

        public IReadOnlyList<ServerStatusItem>? Servers
        {
            get => GetValue(ServersProperty);
            set => SetValue(ServersProperty, value);
        }

        public IReadOnlyList<CustomerRecord>? Customers
        {
            get => GetValue(CustomersProperty);
            set => SetValue(CustomersProperty, value);
        }

        public double CurrentTime
        {
            get => GetValue(CurrentTimeProperty);
            set => SetValue(CurrentTimeProperty, value);
        }

        public override void Render(DrawingContext context)
        {
            base.Render(context);
            _hits.Clear();

            var bounds = new Rect(0, 0, Bounds.Width, Bounds.Height);
            if (bounds.Width < 220 || bounds.Height < 100) return;

            var background = new SolidColorBrush(Color.Parse("#0B1324"));
            var border = new Pen(new SolidColorBrush(Color.Parse("#1E293B")), 1);
            var busyBrush = new SolidColorBrush(Color.Parse("#22C55E"));
            var idleBrush = new SolidColorBrush(Color.Parse("#64748B"));
            var mutedBrush = new SolidColorBrush(Color.Parse("#94A3B8"));
            var labelBrush = new SolidColorBrush(Color.Parse("#CBD5E1"));
            var gridPen = new Pen(new SolidColorBrush(Color.Parse("#1E293B")), 1);

            context.DrawRectangle(background, border, bounds, 8, 8);

            const double leftPad = 128;
            const double rightPad = 22;
            const double topPad = 52;
            const double bottomPad = 34;
            const double rowHeight = 50;
            const double barHeight = 18;

            var plotRect = new Rect(
                leftPad,
                topPad,
                Math.Max(10, bounds.Width - leftPad - rightPad),
                Math.Max(10, bounds.Height - topPad - bottomPad));

            context.DrawRectangle(busyBrush, null, new Rect(leftPad, 14, 14, 9), 3, 3);
            DrawLabel(context, "Busy / service", leftPad + 20, 10, 11, mutedBrush);
            context.DrawRectangle(idleBrush, null, new Rect(leftPad + 120, 14, 14, 9), 3, 3);
            DrawLabel(context, "Idle", leftPad + 140, 10, 11, mutedBrush);

            var servers = Servers;
            var customers = Customers;
            if (servers == null || servers.Count == 0 || customers == null)
            {
                DrawLabel(context, "Start a simulation to view server utilization.", leftPad + 12, plotRect.Center.Y - 8, 12, mutedBrush);
                return;
            }

            double elapsed = double.IsFinite(CurrentTime) && CurrentTime > 0 ? CurrentTime : 0;
            double maxTime = Math.Max(1.0, elapsed);
            double overallUtilization = 0;
            for (int i = 0; i < servers.Count; i++)
                overallUtilization += servers[i].UtilizationPercent;
            overallUtilization = servers.Count > 0 ? overallUtilization / servers.Count : 0;

            DrawLabel(
                context,
                $"Overall utilization: {overallUtilization:F1}%   ·   Elapsed: {elapsed:F2} min",
                leftPad,
                30,
                11,
                labelBrush);

            for (int step = 0; step <= 4; step++)
            {
                double fraction = step / 4.0;
                double x = plotRect.Left + fraction * plotRect.Width;
                context.DrawLine(gridPen, new Point(x, plotRect.Top), new Point(x, plotRect.Bottom));
                DrawLabel(context, $"{maxTime * fraction:F1} min", x - 24, plotRect.Bottom + 8, 10, mutedBrush);
            }

            for (int row = 0; row < servers.Count; row++)
            {
                var server = servers[row];
                double rowTop = plotRect.Top + row * rowHeight;
                double centerY = rowTop + rowHeight / 2.0;
                double barY = centerY - barHeight / 2.0;

                if (row % 2 == 1)
                    context.DrawRectangle(
                        new SolidColorBrush(Color.Parse("#0F1A2E")),
                        null,
                        new Rect(plotRect.Left, rowTop, plotRect.Width, rowHeight));

                DrawLabel(context, server.ServerName, 10, centerY - 12, 11, labelBrush);
                DrawLabel(context, $"{server.UtilizationPercent:F1}% busy", 10, centerY + 3, 10, mutedBrush);

                var activities = new List<CustomerRecord>();
                for (int i = 0; i < customers.Count; i++)
                {
                    if (customers[i].ServerNumber == server.ServerNumber &&
                        customers[i].ServiceStartTime.HasValue)
                    {
                        activities.Add(customers[i]);
                    }
                }
                activities.Sort((left, right) =>
                    left.ServiceStartTime!.Value.CompareTo(right.ServiceStartTime!.Value));

                double cursor = 0;
                for (int i = 0; i < activities.Count; i++)
                {
                    var activity = activities[i];
                    double start = Math.Clamp(activity.ServiceStartTime!.Value, 0.0, elapsed);
                    double end = activity.ServiceCompletionTime.HasValue
                        ? Math.Clamp(activity.ServiceCompletionTime.Value, start, elapsed)
                        : Math.Clamp(activity.CurrentClock, start, elapsed);

                    if (start > cursor)
                        DrawIdleInterval(context, server.ServerNumber, cursor, start, barY, barHeight, maxTime, plotRect, idleBrush);

                    if (end > start)
                    {
                        var serviceRect = CreateInterval(start, end, barY, barHeight, maxTime, plotRect);
                        context.DrawRectangle(busyBrush, null, serviceRect, 4, 4);
                        if (serviceRect.Width >= 42)
                            DrawLabel(context, activity.CustomerCode, serviceRect.X + 4, serviceRect.Y + 2, 9, Brushes.White);
                        _hits.Add(new TimelineHit(
                            Inflate(serviceRect, 4),
                            BuildServiceTooltip(activity, server.ServerNumber, start, end)));
                    }

                    cursor = Math.Max(cursor, end);
                }

                if (elapsed > cursor)
                    DrawIdleInterval(context, server.ServerNumber, cursor, elapsed, barY, barHeight, maxTime, plotRect, idleBrush);
            }
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            var point = e.GetPosition(this);
            for (int i = _hits.Count - 1; i >= 0; i--)
            {
                if (_hits[i].Bounds.Contains(point))
                {
                    ToolTip.SetTip(this, _hits[i].Tooltip);
                    return;
                }
            }

            ToolTip.SetTip(this, null);
        }

        protected override void OnPointerExited(PointerEventArgs e)
        {
            base.OnPointerExited(e);
            ToolTip.SetTip(this, null);
        }

        private void DrawIdleInterval(
            DrawingContext context,
            int serverNumber,
            double start,
            double end,
            double y,
            double height,
            double maxTime,
            Rect plotRect,
            IBrush brush)
        {
            var idleRect = CreateInterval(start, end, y, height, maxTime, plotRect);
            context.DrawRectangle(brush, null, idleRect, 4, 4);
            _hits.Add(new TimelineHit(
                Inflate(idleRect, 3),
                $"Server S{serverNumber} · Idle\n{start:F2}–{end:F2} min"));
        }

        private static Rect CreateInterval(
            double start,
            double end,
            double y,
            double height,
            double maxTime,
            Rect plotRect)
        {
            double x1 = ToX(start, maxTime, plotRect);
            double x2 = ToX(end, maxTime, plotRect);
            return new Rect(x1, y, Math.Max(2, x2 - x1), height);
        }

        private static double ToX(double time, double maxTime, Rect plotRect) =>
            plotRect.Left + Math.Clamp(time / maxTime, 0.0, 1.0) * plotRect.Width;

        private static Rect Inflate(Rect rect, double amount) =>
            new(rect.X - amount, rect.Y - amount, rect.Width + amount * 2, rect.Height + amount * 2);

        private static string BuildServiceTooltip(
            CustomerRecord customer,
            int serverNumber,
            double start,
            double end)
        {
            double completionTime = customer.ServiceCompletionTime ??
                (customer.ServiceDuration.HasValue ? start + customer.ServiceDuration.Value : end);
            string completionLabel = customer.ServiceCompletionTime.HasValue
                ? "Service completion"
                : "Scheduled completion";
            double duration = customer.ServiceDuration ?? Math.Max(0, completionTime - start);

            return $"{customer.CustomerCode} · Server S{serverNumber}\n" +
                   $"Service start: {start:F2} min\n" +
                   $"{completionLabel}: {completionTime:F2} min\n" +
                   $"Service duration: {duration:F2} min";
        }

        private static void DrawLabel(
            DrawingContext context,
            string text,
            double x,
            double y,
            double size,
            IBrush brush)
        {
            var formatted = new FormattedText(
                text,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                Typeface.Default,
                size,
                brush);
            context.DrawText(formatted, new Point(x, y));
        }
    }
}
