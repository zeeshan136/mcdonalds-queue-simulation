using System;
using System.Collections.Generic;

namespace McDonaldsSimulation.Simulation
{
    public class MM1Simulation
    {
        public double Lambda { get; }
        public double Mu { get; }
        public double SimulationTime { get; }

        private readonly Random _rng = new Random();

        public int TotalArrivals { get; private set; }
        public int TotalServed { get; private set; }
        public double TotalWaitTime { get; private set; }
        public double TotalServiceTime { get; private set; }
        public double TotalSystemTime { get; private set; }
        public double TotalIdleTime { get; private set; }
        public double MaxWaitTime { get; private set; }
        public int MaxQueueLength { get; private set; }

        private double _areaInQueue;
        private double _areaInSystem;
        private double _areaBusy;

        public double AverageWaitTime => TotalServed > 0 ? TotalWaitTime / TotalServed : 0;
        public double AverageServiceTime => TotalServed > 0 ? TotalServiceTime / TotalServed : 0;
        public double AverageSystemTime => TotalServed > 0 ? TotalSystemTime / TotalServed : 0;
        public double AverageQueueLength => SimulationTime > 0 ? _areaInQueue / SimulationTime : 0;
        public double AverageNumberInSystem => SimulationTime > 0 ? _areaInSystem / SimulationTime : 0;
        public double ServerUtilization => SimulationTime > 0 ? _areaBusy / SimulationTime : 0;
        public double ProbabilityIdle => SimulationTime > 0 ? TotalIdleTime / SimulationTime : 0;

        public MM1Simulation(double lambda, double mu, double simTime)
        {
            Lambda = lambda;
            Mu = mu;
            SimulationTime = simTime;
        }

        public void Run()
        {
            // ---- Pass 1: time-averaged statistics (Lq, Ls, ρ, P0) ----
            double t = 0;
            double nextArrival = Exp(Lambda);
            double nextDeparture = double.PositiveInfinity;
            int inQueue = 0;
            int inService = 0;
            double lastEventTime = 0;

            while (t < SimulationTime)
            {
                bool isArrival = nextArrival < nextDeparture;
                double nextEvent = isArrival ? nextArrival : nextDeparture;

                if (nextEvent > SimulationTime) break;

                double dt = nextEvent - lastEventTime;
                _areaInQueue += inQueue * dt;
                _areaInSystem += (inQueue + inService) * dt;
                _areaBusy += inService * dt;
                if (inService == 0) TotalIdleTime += dt;

                if (inQueue > MaxQueueLength) MaxQueueLength = inQueue;

                t = nextEvent;
                lastEventTime = t;

                if (isArrival)
                {
                    TotalArrivals++;
                    if (inService == 0 && inQueue == 0)
                    {
                        inService = 1;
                        nextDeparture = t + Exp(Mu);
                    }
                    else
                    {
                        inQueue++;
                    }
                    nextArrival = t + Exp(Lambda);
                }
                else
                {
                    if (inQueue > 0)
                    {
                        inQueue--;
                        nextDeparture = t + Exp(Mu);
                    }
                    else
                    {
                        inService = 0;
                        nextDeparture = double.PositiveInfinity;
                    }
                }
            }

            // ---- Pass 2: per-customer wait times (FIFO) ----
            RunDetailedStats();
        }

        private void RunDetailedStats()
        {
            double t = 0;
            double nextArrival = Exp(Lambda);
            double nextDeparture = double.PositiveInfinity;
            var queue = new Queue<double>();

            while (t < SimulationTime)
            {
                bool isArrival = nextArrival <= nextDeparture;
                double nextEvent = isArrival ? nextArrival : nextDeparture;
                if (nextEvent > SimulationTime) break;

                t = nextEvent;

                if (isArrival)
                {
                    if (nextDeparture == double.PositiveInfinity)
                    {
                        double svc = Exp(Mu);
                        nextDeparture = t + svc;
                        TotalServed++;
                        TotalServiceTime += svc;
                        TotalSystemTime += svc;
                    }
                    else
                    {
                        queue.Enqueue(t);
                    }
                    nextArrival = t + Exp(Lambda);
                }
                else
                {
                    if (queue.Count > 0)
                    {
                        double arrivalTime = queue.Dequeue();
                        double wait = t - arrivalTime;
                        double svc = Exp(Mu);
                        nextDeparture = t + svc;
                        TotalServed++;
                        TotalWaitTime += wait;
                        TotalServiceTime += svc;
                        TotalSystemTime += wait + svc;
                        if (wait > MaxWaitTime) MaxWaitTime = wait;
                    }
                    else
                    {
                        nextDeparture = double.PositiveInfinity;
                    }
                }
            }
        }

        private double Exp(double rate)
        {
            if (rate <= 0) return double.PositiveInfinity;
            double u = 1.0 - _rng.NextDouble();
            return -Math.Log(u) / rate;
        }

        // ---- Analytical M/M/1 formulas ----
        public double Rho => Lambda / Mu;
        public double P0 => 1 - Rho;
        public double Lq => Rho * Rho / (1 - Rho);
        public double Ls => Rho / (1 - Rho);
        public double Wq => Lq / Lambda;
        public double Ws => Ls / Lambda;
        public double Pn(int n) => P0 * Math.Pow(Rho, n);
    }
}
