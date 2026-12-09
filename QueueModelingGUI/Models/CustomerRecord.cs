namespace QueueModelingGUI.Models
{
    public sealed class CustomerRecord
    {
        public int CustomerId { get; init; }
        public string CustomerCode => $"C-{CustomerId:D4}";
        public double ArrivalTime { get; init; }
        public double? ServiceStartTime { get; set; }
        public double? ServiceCompletionTime { get; set; }
        public double? ServiceDuration { get; set; }
        public int? ServerNumber { get; set; }
        public string Status { get; set; } = "Waiting";
        public double CurrentClock { get; set; }

        public double WaitingTime =>
            ServiceStartTime.HasValue
                ? ServiceStartTime.Value - ArrivalTime
                : System.Math.Max(0.0, CurrentClock - ArrivalTime);

        public double TimeInSystem =>
            ServiceCompletionTime.HasValue
                ? ServiceCompletionTime.Value - ArrivalTime
                : System.Math.Max(0.0, CurrentClock - ArrivalTime);

        public string ArrivalDisplay => $"{ArrivalTime:F2} min";
        public string ServiceStartDisplay => ServiceStartTime.HasValue ? $"{ServiceStartTime.Value:F2} min" : "—";
        public string ServiceCompletionDisplay => ServiceCompletionTime.HasValue ? $"{ServiceCompletionTime.Value:F2} min" : "—";
        public string WaitingTimeDisplay => $"{WaitingTime:F2} min";
        public string ServerDisplay => ServerNumber.HasValue ? $"Counter {ServerNumber.Value}" : "Queue";

        public string StatusBackground => Status switch
        {
            "Completed" => "#14532D",
            "In Service" => "#7C2D12",
            _ => "#1E3A5F"
        };

        public string StatusForeground => Status switch
        {
            "Completed" => "#86EFAC",
            "In Service" => "#FDBA74",
            _ => "#93C5FD"
        };
    }
}
