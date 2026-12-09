namespace QueueModelingGUI.Models
{
    public sealed class ServerStatusItem
    {
        public int ServerNumber { get; init; }
        public string ServerName => $"Counter {ServerNumber}";
        public bool IsBusy { get; set; }
        public string CurrentCustomer { get; set; } = "Idle";
        public double BusyTime { get; set; }
        public double UtilizationPercent { get; set; }

        public string StateLabel => IsBusy ? $"Serving {CurrentCustomer}" : "Available";
        public string BusyTimeDisplay => $"{BusyTime:F1} min";
        public string UtilizationDisplay => $"{UtilizationPercent:F1}%";
        public string BadgeBackground => IsBusy ? "#EA580C" : "#15803D";
    }
}
