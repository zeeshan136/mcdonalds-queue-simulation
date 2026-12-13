#nullable enable
using System;
using System.Collections.Generic;

namespace McDonaldsSimulation.Simulation
{
    public class SimResult
    {
        public int Arrived, Served, RemainingInSystem;
        public int TargetArrivals;
        public double CumulativeFrequency, ArrivalCutoffTime, CompletionTime;
        public double Lq, Ls, Wq, Ws, Rho;
    }

    public sealed class SimCustomerEventRecord
    {
        public int CustomerId { get; init; }
        public double ArrivalTime { get; init; }
        public double? ServiceStartTime { get; set; }
        public double? ServiceCompletionTime { get; set; }
        public double? ServiceDuration { get; set; }
        public int? ServerNumber { get; set; }
        public string Status { get; set; } = "Waiting";
        public double CurrentClock { get; set; }
    }

    public sealed class SimServerState
    {
        public int ServerNumber { get; init; }
        public bool IsBusy { get; init; }
        public int CurrentCustomerId { get; init; }
        public double BusyTime { get; init; }
        public double UtilizationPercent { get; init; }
    }

    public sealed class SimTimelineSample
    {
        public double Time { get; init; }
        public int QueueLength { get; init; }
        public int InSystem { get; init; }
        public int InService { get; init; }
        public double AvgQueueLength { get; init; }
        public double Utilization { get; init; }
        public double AvgWaitingTime { get; init; }
        public double ThroughputPerHour { get; init; }
    }

    /// <summary>
    /// Unified discrete-event queueing simulation engine shared by both the
    /// console application and the Avalonia GUI (Start / Pause / Resume / Reset).
    /// </summary>
    public sealed class DiscreteEventEngine
    {
        public const int MaxSupportedArrivals = 1_000_000;

        private readonly struct SimEvent
        {
            public readonly double Time;
            public readonly int Type; // 0 = arrival, 1 = departure
            public readonly int CustomerId;
            public readonly int ServerIndex;

            public SimEvent(double time, int type, int customerId, int serverIndex = -1)
            {
                Time = time;
                Type = type;
                CustomerId = customerId;
                ServerIndex = serverIndex;
            }
        }

        private Random _rng = new Random();
        private readonly List<SimEvent> _eventList = new();
        private readonly Queue<int> _waitingQueue = new();
        private readonly Dictionary<int, SimCustomerEventRecord> _customers = new();
        private readonly List<SimCustomerEventRecord> _customerOrder = new();
        private readonly List<SimTimelineSample> _timeline = new();

        private double[] _serverFreeAt = Array.Empty<double>();
        private int[] _serverCustomerId = Array.Empty<int>();
        private double[] _serverBusyTime = Array.Empty<double>();

        private double _lambdaPerMin;
        private double _muPerMin;
        private double _cv2A;
        private double _cv2S;
        private int _numServers;
        private int _targetArrivals;

        private int _nextCustomerId = 1;
        private int _arrived;
        private int _served;
        private int _inQueue;
        private int _inSystem;
        private int _inService;
        private int _maxQueueLength;
        private double _areaQueue;
        private double _areaSystem;
        private double _lastIntegralTime;
        private double _sumWaitCompleted;
        private double _sumServiceCompleted;
        private double _sumSystemCompleted;
        private double _completedBusyTime;
        private int _waitStartedCount;
        private double _sumWaitStarted;
        private double _maxWaitTime;
        private double _arrivalCutoffTime;

        public bool IsInitialized { get; private set; }
        public bool IsCompleted =>
            IsInitialized &&
            CumulativeFrequency >= 1.0 &&
            _inSystem == 0 &&
            _inQueue == 0 &&
            _inService == 0 &&
            _eventList.Count == 0;
        public double CurrentTime { get; private set; }
        public int TargetArrivals => _targetArrivals;
        public int NumServers => _numServers;

        public int Arrived => _arrived;
        public int Served => _served;
        public double CumulativeFrequency =>
            _targetArrivals > 0 ? Math.Clamp(_arrived / (double)_targetArrivals, 0.0, 1.0) : 0.0;
        public int CurrentQueueLength => _inQueue;
        public int MaxQueueLength => _maxQueueLength;
        public double MaxWaitTime => _maxWaitTime;
        public int CurrentInService => _inService;
        public int CurrentInSystem => _inSystem;
        public int RemainingInSystem => _inSystem;

        public double AverageQueueLength => CurrentTime > 0 ? _areaQueue / CurrentTime : 0.0;
        public double AverageSystemLength => CurrentTime > 0 ? _areaSystem / CurrentTime : 0.0;

        public double AverageWaitingTime =>
            _served > 0
                ? _sumWaitCompleted / _served
                : (_waitStartedCount > 0 ? _sumWaitStarted / _waitStartedCount : 0.0);

        public double AverageServiceTime => _served > 0 ? _sumServiceCompleted / _served : 0.0;
        public double AverageSystemTime => _served > 0 ? _sumSystemCompleted / _served : 0.0;

        public double ServerUtilization
        {
            get
            {
                if (CurrentTime <= 0 || _numServers <= 0) return 0.0;
                double totalBusy = 0.0;
                for (int s = 0; s < _numServers; s++)
                    totalBusy += _serverBusyTime[s];
                return Math.Clamp(totalBusy / (_numServers * CurrentTime), 0.0, 1.0);
            }
        }

        public double ThroughputPerMinute => CurrentTime > 0 ? _served / CurrentTime : 0.0;
        public double ThroughputPerHour => ThroughputPerMinute * 60.0;

        public IReadOnlyList<SimCustomerEventRecord> Customers => _customerOrder;
        public IReadOnlyList<SimTimelineSample> Timeline => _timeline;

        public static SimResult Run(
            double lambdaPerMin,
            double muPerMin,
            double cv2A,
            double cv2S,
            int numServers,
            int targetArrivals,
            int seed)
        {
            var engine = new DiscreteEventEngine();
            engine.Initialize(lambdaPerMin, muPerMin, cv2A, cv2S, numServers, targetArrivals, seed);
            engine.RunToEnd();
            return engine.BuildSimResult();
        }

        public void Initialize(
            double lambdaPerMin,
            double muPerMin,
            double cv2A,
            double cv2S,
            int numServers,
            int targetArrivals,
            int seed)
        {
            if (!double.IsFinite(lambdaPerMin) || lambdaPerMin <= 0)
                throw new ArgumentOutOfRangeException(nameof(lambdaPerMin), "Arrival rate must be finite and positive.");
            if (!double.IsFinite(muPerMin) || muPerMin <= 0)
                throw new ArgumentOutOfRangeException(nameof(muPerMin), "Service rate must be finite and positive.");
            if (!double.IsFinite(cv2A) || cv2A < 0)
                throw new ArgumentOutOfRangeException(nameof(cv2A), "Arrival CV² must be finite and non-negative.");
            if (!double.IsFinite(cv2S) || cv2S < 0)
                throw new ArgumentOutOfRangeException(nameof(cv2S), "Service CV² must be finite and non-negative.");
            if (targetArrivals < 1 || targetArrivals > MaxSupportedArrivals)
                throw new ArgumentOutOfRangeException(
                    nameof(targetArrivals),
                    $"Target arrivals must be between 1 and {MaxSupportedArrivals}.");

            _lambdaPerMin = lambdaPerMin;
            _muPerMin = muPerMin;
            _cv2A = cv2A;
            _cv2S = cv2S;
            _numServers = Math.Max(1, numServers);
            _targetArrivals = targetArrivals;

            _rng = new Random(seed);
            _eventList.Clear();
            _waitingQueue.Clear();
            _customers.Clear();
            _customerOrder.Clear();
            _timeline.Clear();

            _serverFreeAt = new double[_numServers];
            _serverCustomerId = new int[_numServers];
            _serverBusyTime = new double[_numServers];
            for (int s = 0; s < _numServers; s++)
                _serverCustomerId[s] = -1;

            _nextCustomerId = 1;
            _arrived = 0;
            _served = 0;
            _inQueue = 0;
            _inSystem = 0;
            _inService = 0;
            _maxQueueLength = 0;
            _areaQueue = 0.0;
            _areaSystem = 0.0;
            _lastIntegralTime = 0.0;
            _sumWaitCompleted = 0.0;
            _sumServiceCompleted = 0.0;
            _sumSystemCompleted = 0.0;
            _completedBusyTime = 0.0;
            _waitStartedCount = 0;
            _sumWaitStarted = 0.0;
            _maxWaitTime = 0.0;
            _arrivalCutoffTime = 0.0;
            CurrentTime = 0.0;

            double firstArr = SampleNextEventTime(0.0, SampleInterarrival(_rng, _lambdaPerMin, _cv2A));
            _eventList.Add(new SimEvent(firstArr, 0, _nextCustomerId++));
            _timeline.Add(new SimTimelineSample
            {
                Time = 0.0,
                QueueLength = 0,
                InSystem = 0,
                InService = 0,
                AvgQueueLength = 0.0,
                Utilization = 0.0,
                AvgWaitingTime = 0.0,
                ThroughputPerHour = 0.0
            });

            IsInitialized = true;
        }

        public void Reset()
        {
            IsInitialized = false;
            CurrentTime = 0.0;
            _eventList.Clear();
            _waitingQueue.Clear();
            _customers.Clear();
            _customerOrder.Clear();
            _timeline.Clear();
            _arrived = 0;
            _served = 0;
            _inQueue = 0;
            _inSystem = 0;
            _inService = 0;
            _maxQueueLength = 0;
            _areaQueue = 0.0;
            _areaSystem = 0.0;
            _lastIntegralTime = 0.0;
            _sumWaitCompleted = 0.0;
            _sumServiceCompleted = 0.0;
            _sumSystemCompleted = 0.0;
            _completedBusyTime = 0.0;
            _waitStartedCount = 0;
            _sumWaitStarted = 0.0;
            _maxWaitTime = 0.0;
            _arrivalCutoffTime = 0.0;
        }

        public void StepTo(double targetTime)
        {
            if (!IsInitialized || IsCompleted) return;
            if (!double.IsFinite(targetTime))
                throw new ArgumentOutOfRangeException(nameof(targetTime), "Target time must be finite.");
            if (targetTime < CurrentTime) return;

            while (_eventList.Count > 0)
            {
                int bestIdx = 0;
                for (int i = 1; i < _eventList.Count; i++)
                {
                    if (_eventList[i].Time < _eventList[bestIdx].Time)
                        bestIdx = i;
                }

                var ev = _eventList[bestIdx];
                if (ev.Time > targetTime)
                    break;

                _eventList.RemoveAt(bestIdx);
                IntegrateUntil(ev.Time);

                if (ev.Type == 0)
                    ProcessArrival(ev);
                else
                    ProcessDeparture(ev);

                if (IsCompleted)
                {
                    CurrentTime = ev.Time;
                    break;
                }
            }

            if (!IsCompleted)
            {
                IntegrateUntil(targetTime);
                CurrentTime = targetTime;
            }

            for (int i = 0; i < _customerOrder.Count; i++)
                _customerOrder[i].CurrentClock = CurrentTime;

            _timeline.Add(new SimTimelineSample
            {
                Time = CurrentTime,
                QueueLength = _inQueue,
                InSystem = _inSystem,
                InService = _inService,
                AvgQueueLength = AverageQueueLength,
                Utilization = ServerUtilization,
                AvgWaitingTime = AverageWaitingTime,
                ThroughputPerHour = ThroughputPerHour
            });
        }

        public void RunToEnd()
        {
            if (!IsInitialized) return;
            while (!IsCompleted)
            {
                if (_eventList.Count == 0)
                    throw new InvalidOperationException("Simulation cannot complete: no events remain while customers are still active.");

                double nextEventTime = _eventList[0].Time;
                for (int i = 1; i < _eventList.Count; i++)
                    nextEventTime = Math.Min(nextEventTime, _eventList[i].Time);

                StepTo(nextEventTime);
            }
        }

        public SimResult BuildSimResult()
        {
            double lq = CurrentTime > 0 ? _areaQueue / CurrentTime : 0.0;
            double ls = CurrentTime > 0 ? _areaSystem / CurrentTime : 0.0;
            double wq = _served > 0 ? _sumWaitCompleted / _served : 0.0;
            double ws = _served > 0 ? _sumSystemCompleted / _served : 0.0;
            double rho = (_numServers > 0 && CurrentTime > 0)
                ? _completedBusyTime / (_numServers * CurrentTime)
                : 0.0;

            return new SimResult
            {
                Arrived = _arrived,
                Served = _served,
                RemainingInSystem = _inSystem,
                TargetArrivals = _targetArrivals,
                CumulativeFrequency = CumulativeFrequency,
                ArrivalCutoffTime = _arrivalCutoffTime,
                CompletionTime = CurrentTime,
                Lq = lq,
                Ls = ls,
                Wq = wq,
                Ws = ws,
                Rho = rho
            };
        }

        public List<SimServerState> GetServerStatuses()
        {
            var list = new List<SimServerState>(_numServers);
            for (int s = 0; s < _numServers; s++)
            {
                int cid = _serverCustomerId[s];
                bool isBusy = cid > 0;
                double utilPct = CurrentTime > 0
                    ? Math.Clamp((_serverBusyTime[s] / CurrentTime) * 100.0, 0.0, 100.0)
                    : 0.0;

                list.Add(new SimServerState
                {
                    ServerNumber = s + 1,
                    IsBusy = isBusy,
                    CurrentCustomerId = cid,
                    BusyTime = _serverBusyTime[s],
                    UtilizationPercent = utilPct
                });
            }
            return list;
        }

        private void IntegrateUntil(double time)
        {
            double dt = time - _lastIntegralTime;
            if (dt <= 0) return;

            _areaQueue += _inQueue * dt;
            _areaSystem += _inSystem * dt;

            for (int s = 0; s < _numServers; s++)
            {
                if (_serverCustomerId[s] > 0)
                    _serverBusyTime[s] += dt;
            }

            _lastIntegralTime = time;
        }

        private void ProcessArrival(SimEvent ev)
        {
            _arrived++;
            _inSystem++;
            if (_arrived == _targetArrivals)
                _arrivalCutoffTime = ev.Time;

            var record = new SimCustomerEventRecord
            {
                CustomerId = ev.CustomerId,
                ArrivalTime = ev.Time,
                Status = "Waiting",
                CurrentClock = ev.Time
            };
            _customers[ev.CustomerId] = record;
            _customerOrder.Add(record);

            if (_arrived < _targetArrivals)
            {
                double nextArr = SampleNextEventTime(ev.Time, SampleInterarrival(_rng, _lambdaPerMin, _cv2A));
                _eventList.Add(new SimEvent(nextArr, 0, _nextCustomerId++));
            }

            int freeServer = -1;
            for (int s = 0; s < _numServers; s++)
            {
                if (_serverCustomerId[s] <= 0 && _serverFreeAt[s] <= ev.Time + 1e-9)
                {
                    freeServer = s;
                    break;
                }
            }

            if (freeServer >= 0)
            {
                StartServiceForCustomer(record, freeServer, ev.Time);
            }
            else
            {
                _inQueue++;
                if (_inQueue > _maxQueueLength)
                    _maxQueueLength = _inQueue;
                _waitingQueue.Enqueue(ev.CustomerId);
            }
        }

        private void ProcessDeparture(SimEvent ev)
        {
            _served++;
            _inSystem--;

            if (_customers.TryGetValue(ev.CustomerId, out var finished))
            {
                finished.ServiceCompletionTime = ev.Time;
                finished.Status = "Completed";
                finished.CurrentClock = ev.Time;

                if (finished.ServiceStartTime.HasValue)
                {
                    double svcDuration = ev.Time - finished.ServiceStartTime.Value;
                    double waitDuration = finished.ServiceStartTime.Value - finished.ArrivalTime;
                    _maxWaitTime = Math.Max(_maxWaitTime, waitDuration);
                    _completedBusyTime += svcDuration;
                    _sumWaitCompleted += waitDuration;
                    _sumServiceCompleted += svcDuration;
                    _sumSystemCompleted += ev.Time - finished.ArrivalTime;
                }
            }

            int freedServer = ev.ServerIndex;
            if (freedServer >= 0 && freedServer < _numServers)
            {
                _serverCustomerId[freedServer] = -1;
                if (_inService > 0) _inService--;
            }

            if (_waitingQueue.Count > 0)
            {
                int nextCustId = _waitingQueue.Dequeue();
                _inQueue--;
                if (_customers.TryGetValue(nextCustId, out var nextRecord))
                {
                    int targetServer = freedServer >= 0 ? freedServer : 0;
                    StartServiceForCustomer(nextRecord, targetServer, ev.Time);
                }
            }
        }

        private void StartServiceForCustomer(SimCustomerEventRecord record, int serverIndex, double time)
        {
            double svc = SampleService(_rng, _muPerMin, _cv2S);
            record.ServiceStartTime = time;
            record.ServiceDuration = svc;
            record.ServerNumber = serverIndex + 1;
            record.Status = "In Service";
            record.CurrentClock = time;

            _inService++;
            _waitStartedCount++;
            _sumWaitStarted += time - record.ArrivalTime;

            _serverCustomerId[serverIndex] = record.CustomerId;
            _serverFreeAt[serverIndex] = SampleNextEventTime(time, svc);
            _eventList.Add(new SimEvent(_serverFreeAt[serverIndex], 1, record.CustomerId, serverIndex));
        }

        private static double SampleNextEventTime(double currentTime, double duration)
        {
            double nextTime = currentTime + duration;
            if (!double.IsFinite(duration) || duration <= 0 ||
                !double.IsFinite(nextTime) || nextTime <= currentTime)
                throw new InvalidOperationException("A sampled event time could not advance the simulation clock.");
            return nextTime;
        }

        private static double SampleInterarrival(Random rng, double lambdaPerMin, double cv2)
        {
            double mean = 1.0 / lambdaPerMin;
            if (cv2 <= 1e-9)
                return mean;
            if (Math.Abs(cv2 - 1.0) < 1e-9)
                return -Math.Log(1.0 - rng.NextDouble()) * mean;

            double k = 1.0 / cv2;
            double theta = mean / k;
            return SampleGamma(rng, k, theta);
        }

        private static double SampleService(Random rng, double muPerMin, double cv2)
        {
            double mean = 1.0 / muPerMin;
            if (cv2 <= 1e-9)
                return mean;
            if (Math.Abs(cv2 - 1.0) < 1e-9)
                return -Math.Log(1.0 - rng.NextDouble()) * mean;

            double k = 1.0 / cv2;
            double theta = mean / k;
            return SampleGamma(rng, k, theta);
        }

        private static double SampleGamma(Random rng, double k, double theta)
        {
            if (k < 1.0)
            {
                double u = Math.Max(1e-12, rng.NextDouble());
                return SampleGamma(rng, k + 1.0, theta) * Math.Pow(u, 1.0 / k);
            }

            double d = k - 1.0 / 3.0;
            double c = 1.0 / Math.Sqrt(9.0 * d);
            while (true)
            {
                double x, v;
                do
                {
                    x = SampleNormal(rng);
                    v = 1.0 + c * x;
                } while (v <= 0);

                v = v * v * v;
                double u = Math.Max(1e-12, rng.NextDouble());
                if (u < 1.0 - 0.0331 * x * x * x * x) return d * v * theta;
                if (Math.Log(u) < 0.5 * x * x + d * (1.0 - v + Math.Log(v))) return d * v * theta;
            }
        }

        private static double SampleNormal(Random rng)
        {
            double u1 = Math.Max(1e-12, 1.0 - rng.NextDouble());
            double u2 = 1.0 - rng.NextDouble();
            return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
        }
    }
}
