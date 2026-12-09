namespace QueueModelingGUI.Models
{
    public sealed class ComparisonMetricRow
    {
        public string Metric { get; init; } = "";
        public string Unit { get; init; } = "";
        public string AnalyticalDisplay { get; init; } = "—";
        public string SimulationDisplay { get; init; } = "—";
        public string DifferenceDisplay { get; init; } = "—";
        public double AnalyticalNumeric { get; init; }
        public double SimulationNumeric { get; init; }
    }

    public sealed class TimelinePoint
    {
        public double Time { get; init; }
        public int QueueLength { get; init; }
        public int InSystem { get; init; }
        public double AvgQueueLength { get; init; }
        public double Utilization { get; init; }
        public double AvgWaitingTime { get; init; }
        public double ThroughputPerHour { get; init; }
    }
}
