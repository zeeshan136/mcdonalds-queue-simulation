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
    public sealed class CustomerGanttChart : Control
    {
        private readonly record struct CustomerHit(Rect Bounds, CustomerRecord Customer);

        public static readonly StyledProperty<IReadOnlyList<CustomerRecord>?> CustomersProperty =
            AvaloniaProperty.Register<CustomerGanttChart, IReadOnlyList<CustomerRecord>?>(nameof(Customers));

        public static readonly StyledProperty<double> CurrentTimeProperty =
            AvaloniaProperty.Register<CustomerGanttChart, double>(nameof(CurrentTime));

        private readonly List<CustomerHit> _customerHits = new();

        static CustomerGanttChart()
        {
            AffectsRender<CustomerGanttChart>(CustomersProperty, CurrentTimeProperty);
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
            _customerHits.Clear();

            var bounds = new Rect(0, 0, Bounds.Width, Bounds.Height);
            if (bounds.Width < 200 || bounds.Height < 80) return;

            var background = new SolidColorBrush(Color.Parse("#0B1324"));
            var border = new Pen(new SolidColorBrush(Color.Parse("#1E293B")), 1);
            var waitingBrush = new SolidColorBrush(Color.Parse("#F59E0B"));
            var serviceBrush = new SolidColorBrush(Color.Parse("#22C55E"));
            var arrivalBrush = new SolidColorBrush(Color.Parse("#E2E8F0"));
            var mutedBrush = new SolidColorBrush(Color.Parse("#94A3B8"));
            var labelBrush = new SolidColorBrush(Color.Parse("#CBD5E1"));
            var gridPen = new Pen(new SolidColorBrush(Color.Parse("#1E293B")), 1);

            context.DrawRectangle(background, border, bounds, 8, 8);

            const double leftPad = 116;
            const double rightPad = 22;
            const double topPad = 42;
            const double bottomPad = 34;
            const double rowHeight = 26;
            const double barHeight = 12;

            var plotRect = new Rect(
                leftPad,
                topPad,
                Math.Max(10, bounds.Width - leftPad - rightPad),
                Math.Max(10, bounds.Height - topPad - bottomPad));

            context.DrawRectangle(waitingBrush, null, new Rect(leftPad, 14, 14, 8), 3, 3);
            DrawLabel(context, "Waiting", leftPad + 20, 10, 11, mutedBrush);
            context.DrawRectangle(serviceBrush, null, new Rect(leftPad + 92, 14, 14, 8), 3, 3);
            DrawLabel(context, "In service", leftPad + 112, 10, 11, mutedBrush);
            context.DrawEllipse(arrivalBrush, null, new Point(leftPad + 208, 18), 4, 4);
            DrawLabel(context, "Arrival", leftPad + 218, 10, 11, mutedBrush);

            var customers = Customers;
            if (customers == null || customers.Count == 0)
            {
                DrawLabel(context, "Run a simulation to view customer activity.", leftPad + 12, plotRect.Center.Y - 8, 12, mutedBrush);
                return;
            }

            double maxTime = double.IsFinite(CurrentTime) && CurrentTime > 0 ? CurrentTime : 1.0;
            double rowCount = Math.Min(customers.Count, Math.Max(1, Math.Ceiling(plotRect.Height / rowHeight)));

            for (int step = 0; step <= 4; step++)
            {
                double fraction = step / 4.0;
                double x = plotRect.Left + fraction * plotRect.Width;
                context.DrawLine(gridPen, new Point(x, plotRect.Top), new Point(x, plotRect.Bottom));
                DrawLabel(context, $"{maxTime * fraction:F1} min", x - 24, plotRect.Bottom + 8, 10, mutedBrush);
            }

            int visibleRows = (int)rowCount;
            for (int row = 0; row < visibleRows; row++)
            {
                var customer = customers[row];
                double centerY = plotRect.Top + row * rowHeight + rowHeight / 2.0;
                double y = centerY - barHeight / 2.0;

                if (row % 2 == 1)
                    context.DrawRectangle(new SolidColorBrush(Color.Parse("#0F1A2E")),
                        null,
                        new Rect(plotRect.Left, centerY - rowHeight / 2.0, plotRect.Width, rowHeight));

                string serverLabel = customer.ServerNumber.HasValue
                    ? $"S{customer.ServerNumber.Value}"
                    : "Queue";
                DrawLabel(context, $"{customer.CustomerCode} · {serverLabel}", 8, centerY - 7, 10, labelBrush);

                double arrival = Math.Clamp(customer.ArrivalTime, 0.0, maxTime);
                double waitingEnd = customer.ServiceStartTime.HasValue
                    ? Math.Clamp(customer.ServiceStartTime.Value, arrival, maxTime)
                    : Math.Clamp(customer.CurrentClock, arrival, maxTime);

                double arrivalX = ToX(arrival, maxTime, plotRect);

                if (waitingEnd > arrival)
                {
                    var waitingRect = CreateBar(arrival, waitingEnd, y, barHeight, maxTime, plotRect);
                    context.DrawRectangle(waitingBrush, null, waitingRect, 3, 3);
                    _customerHits.Add(new CustomerHit(Inflate(waitingRect, 4), customer));
                }

                if (customer.ServiceStartTime.HasValue)
                {
                    double serviceStart = Math.Clamp(customer.ServiceStartTime.Value, arrival, maxTime);
                    double serviceEnd = customer.ServiceCompletionTime.HasValue
                        ? Math.Clamp(customer.ServiceCompletionTime.Value, serviceStart, maxTime)
                        : Math.Clamp(customer.CurrentClock, serviceStart, maxTime);
                    if (serviceEnd > serviceStart)
                    {
                        var serviceRect = CreateBar(serviceStart, serviceEnd, y, barHeight, maxTime, plotRect);
                        context.DrawRectangle(serviceBrush, null, serviceRect, 3, 3);
                        _customerHits.Add(new CustomerHit(Inflate(serviceRect, 4), customer));
                    }
                }

                context.DrawEllipse(arrivalBrush, null, new Point(arrivalX, centerY), 4, 4);
                _customerHits.Add(new CustomerHit(
                    new Rect(arrivalX - 6, centerY - 7, 12, 14),
                    customer));
            }
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            var point = e.GetPosition(this);
            for (int i = 0; i < _customerHits.Count; i++)
            {
                var hit = _customerHits[i];
                if (!hit.Bounds.Contains(point)) continue;
                ToolTip.SetTip(this, BuildTooltip(hit.Customer));
                return;
            }

            ToolTip.SetTip(this, null);
        }

        protected override void OnPointerExited(PointerEventArgs e)
        {
            base.OnPointerExited(e);
            ToolTip.SetTip(this, null);
        }

        private static Rect CreateBar(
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

        private static string BuildTooltip(CustomerRecord customer)
        {
            string serviceDuration = customer.ServiceDuration.HasValue
                ? $"{customer.ServiceDuration.Value:F2} min"
                : "—";
            string completion = customer.ServiceCompletionTime.HasValue
                ? $"{customer.ServiceCompletionTime.Value:F2} min"
                : "—";
            string server = customer.ServerNumber.HasValue
                ? $"Server S{customer.ServerNumber.Value}"
                : "Waiting for a server";

            return $"{customer.CustomerCode} · {server}\n" +
                   $"Arrival: {customer.ArrivalTime:F2} min\n" +
                   $"Waiting time: {customer.WaitingTime:F2} min\n" +
                   $"Service start: {FormatTime(customer.ServiceStartTime)}\n" +
                   $"Service duration: {serviceDuration}\n" +
                   $"Completion: {completion}";
        }

        private static string FormatTime(double? time) =>
            time.HasValue ? $"{time.Value:F2} min" : "—";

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
