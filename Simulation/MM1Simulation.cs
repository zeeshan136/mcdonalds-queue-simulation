using System;

namespace McDonaldsSimulation.Simulation
{
    public class MM1Simulation
    {
        private double _areaInQueue;
        private double _areaInSystem;
        private double _completionTime;

        public double Lambda { get; }
        public double Mu { get; }
        public int TargetArrivals { get; }

        public int TotalArrivals { get; private set; }
        public int TotalServed { get; private set; }
        public double TotalWaitTime { get; private set; }
        public double TotalServiceTime { get; private set; }
        public double TotalSystemTime { get; private set; }
        public double TotalIdleTime { get; private set; }
        public double MaxWaitTime { get; private set; }
        public int MaxQueueLength { get; private set; }

        public double AverageWaitTime => TotalServed > 0 ? TotalWaitTime / TotalServed : 0;
        public double AverageServiceTime => TotalServed > 0 ? TotalServiceTime / TotalServed : 0;
        public double AverageSystemTime => TotalServed > 0 ? TotalSystemTime / TotalServed : 0;
        public double AverageQueueLength => _completionTime > 0 ? _areaInQueue / _completionTime : 0;
        public double AverageNumberInSystem => _completionTime > 0 ? _areaInSystem / _completionTime : 0;
        public double ServerUtilization => _completionTime > 0 ? 1.0 - TotalIdleTime / _completionTime : 0;
        public double ProbabilityIdle => _completionTime > 0 ? TotalIdleTime / _completionTime : 0;

        public MM1Simulation(double lambda, double mu, int targetArrivals)
        {
            Lambda = lambda;
            Mu = mu;
            TargetArrivals = targetArrivals;
        }

        public void Run()
        {
            var engine = new DiscreteEventEngine();
            engine.Initialize(Lambda, Mu, 1.0, 1.0, 1, TargetArrivals, Environment.TickCount);
            engine.RunToEnd();

            var result = engine.BuildSimResult();
            TotalArrivals = result.Arrived;
            TotalServed = result.Served;
            TotalWaitTime = result.Wq * result.Served;
            TotalServiceTime = engine.AverageServiceTime * result.Served;
            TotalSystemTime = result.Ws * result.Served;
            TotalIdleTime = Math.Max(0.0, result.CompletionTime * (1.0 - result.Rho));
            MaxWaitTime = engine.MaxWaitTime;
            MaxQueueLength = engine.MaxQueueLength;
            _completionTime = result.CompletionTime;
            _areaInQueue = result.Lq * _completionTime;
            _areaInSystem = result.Ls * _completionTime;
        }

        public double Rho => Lambda / Mu;
        public double P0 => 1 - Rho;
        public double Lq => Rho * Rho / (1 - Rho);
        public double Ls => Rho / (1 - Rho);
        public double Wq => Lq / Lambda;
        public double Ws => Ls / Lambda;
        public double Pn(int n) => P0 * Math.Pow(Rho, n);
    }
}
