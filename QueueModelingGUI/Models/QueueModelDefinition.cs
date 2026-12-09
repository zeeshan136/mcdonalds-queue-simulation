namespace QueueModelingGUI.Models
{
    public sealed class QueueModelDefinition
    {
        public string Name { get; }
        public string Description { get; }
        public int MathEngineIndex { get; }
        public bool HasMultipleServers { get; }
        public bool ArrivalIsMarkov { get; }
        public bool ServiceIsMarkov { get; }

        public QueueModelDefinition(
            string name,
            string description,
            int mathEngineIndex,
            bool hasMultipleServers,
            bool arrivalIsMarkov,
            bool serviceIsMarkov)
        {
            Name = name;
            Description = description;
            MathEngineIndex = mathEngineIndex;
            HasMultipleServers = hasMultipleServers;
            ArrivalIsMarkov = arrivalIsMarkov;
            ServiceIsMarkov = serviceIsMarkov;
        }

        public override string ToString() => Name;
    }
}
