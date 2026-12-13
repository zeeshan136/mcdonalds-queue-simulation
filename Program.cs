// See https://aka.ms/new-console-template for more information
using System;
using McDonaldsSimulation.Simulation;
using System.Collections.Generic;

namespace McDonaldsSimulation
{
    internal class Program
    {
        private const int DefaultTargetArrivals = 100;

        static void Main()
        {
            Console.Clear();
            Console.WriteLine("╔══════════════════════════════════════════╗");
            Console.WriteLine("║       CUSTOMER FLOW SIMULATION           ║");
            Console.WriteLine("║       McDonald's Nazimabad Branch        ║");
            Console.WriteLine("║          Simulation & Modeling           ║");
            Console.WriteLine("║             ─────────────                ║");
            Console.WriteLine("║             TEAM MEMBERS                 ║");
            Console.WriteLine("║       Zeeshan Haider                     ║");
            Console.WriteLine("║       Syed Saif                          ║");
            Console.WriteLine("║       Sami ur Rahman                     ║");
            Console.WriteLine("║       Zohaib Kamal                       ║");
            Console.WriteLine("║       Nahyan Ahsan                       ║");
            Console.WriteLine("║       Abdul Rahman                       ║");
            Console.WriteLine("╚══════════════════════════════════════════╝");
            Console.WriteLine();
            Console.Write("Press ENTER to select model...");
            Console.ReadLine();

             // ---- Model selection ----
            Console.Clear();
            Console.WriteLine("SELECT MODEL");
            Console.WriteLine("  1) M/M/1");
            Console.WriteLine("  2) M/M/c");
            Console.WriteLine("  3) M/G/1");
            Console.WriteLine("  4) G/G/1");
            Console.WriteLine("  5) M/G/c");
            Console.WriteLine("  6) G/G/c");
            Console.Write("Choice [1]: ");
            var choice = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(choice)) choice = "1";
            
            int modelIndex = int.TryParse(choice, out int m) ? m - 1 : 0;
            int numServers = 1;

            // Models that require c > 1: M/M/c (index 1), M/G/c (index 4), G/G/c (index 5)
            if (modelIndex == 1 || modelIndex == 4 || modelIndex == 5)
            {
                Console.Write("Enter number of servers (c): ");
                var cStr = Console.ReadLine();
                numServers = int.TryParse(cStr, out int c) && c >= 1 ? c : 2;
            }

            // ---- Time unit selection (shared for both arrival & service) ----
            TimeUnit unit = SelectTimeUnit();

            // ---- ARRIVAL DATA ----
            Console.Clear();
            Console.WriteLine("ARRIVAL DATA INPUT");
            InputResult arrival;
            while (true)
            {
                arrival = ReadArrivalInput(unit);
                if (arrival.Valid) break;
                Console.WriteLine("⚠ " + arrival.Error + " Please try again.\n");
            }

            // ---- SERVICE DATA ----
            Console.Clear();
            Console.WriteLine("SERVICE DATA INPUT");
            InputResult service;
            while (true)
            {
                service = ReadServiceInput(unit);
                if (service.Valid) break;
                Console.WriteLine("⚠ " + service.Error + " Please try again.\n");
            }

            
            // ---- Convert to per-minute rates ----
            double lambdaPerMin = ConvertRateToPerMinute(arrival.LambdaPerUnit, unit);
            double muPerMin     = ConvertRateToPerMinute(service.MuPerUnit, unit);

            if (!double.IsFinite(lambdaPerMin) || !double.IsFinite(muPerMin) ||
                lambdaPerMin <= 0 || muPerMin <= 0)
            {
                Console.WriteLine("⚠ Invalid derived rates. Exiting.");
                return;
            }

            // Calculate CV² for the math engine
            double cv2A = arrival.CvSquared ?? 1.0;
            double cv2S = service.CvSquared ?? 1.0;

            // ---- Call the Math Engine ----
            var res = QueueMathEngine.Calculate(modelIndex, lambdaPerMin, muPerMin, cv2A, cv2S, numServers);

            if (!res.IsStable)
            {
                Console.WriteLine($"⚠ System unstable: λ ({lambdaPerMin:F4}/min) must be < {numServers}·μ ({numServers * muPerMin:F4}/min).");
                Console.WriteLine("Press ENTER to exit.");
                Console.ReadLine();
                return;
            }
           

            // ---- Results ----
            Console.Clear();
            Console.WriteLine("══════════ INPUT SUMMARY ══════════");
            Console.WriteLine($"Time unit used              : {unit}");
            Console.WriteLine();
            Console.WriteLine($"-- ARRIVAL ({arrival.TypeLabel}) --");
            foreach (var line in arrival.DetailLines)
                Console.WriteLine($"   {line}");
            Console.WriteLine($"   Mean interarrival E[A]   : {arrival.MeanInterarrival:F6} {UnitShort(unit)}");
            Console.WriteLine($"   Converted λ              : {arrival.LambdaPerUnit:F6} per {UnitShort(unit)}");
            if (arrival.CvSquared.HasValue)
                Console.WriteLine($"   CV²                     : {arrival.CvSquared.Value:F4}");
            Console.WriteLine();
            Console.WriteLine($"-- SERVICE ({service.TypeLabel}) --");
            foreach (var line in service.DetailLines)
                Console.WriteLine($"   {line}");
            Console.WriteLine($"   Mean service time E[S]   : {service.MeanService:F6} {UnitShort(unit)}");
            Console.WriteLine($"   Converted μ              : {service.MuPerUnit:F6} per {UnitShort(unit)}");
            if (service.CvSquared.HasValue)
                Console.WriteLine($"   CV²                     : {service.CvSquared.Value:F4}");

            Console.WriteLine();
            Console.WriteLine("══════════ ANALYTICAL RESULTS ══════════");
            
            string modelName = choice switch {
                "1" => "M/M/1",
                "2" => $"M/M/{numServers}",
                "3" => "M/G/1",
                "4" => "G/G/1",
                "5" => $"M/G/{numServers}",
                "6" => $"G/G/{numServers}",
                _   => "Unknown"
            };
            
            Console.WriteLine($"Model                       : {modelName}");
            Console.WriteLine($"λ (per minute)              : {lambdaPerMin:F6}");
            Console.WriteLine($"μ (per minute)              : {muPerMin:F6}");
            Console.WriteLine($"Server utilization ρ        : {res.Rho:F4}");
            Console.WriteLine($"Probability p0              : {(double.IsNaN(res.P0) ? "N/A" : res.P0.ToString("F4"))}");
            Console.WriteLine($"Mean number in Queue        : {res.Lq:F4} customers");
            Console.WriteLine($"Mean number in System       : {res.Ls:F4} customers");
            Console.WriteLine($"Avg waiting time            : {res.Wq:F4} min");
            Console.WriteLine($"Avg waiting in system       : {res.Ws:F4} min");
            Console.WriteLine();


            // ============================================================
            // DISCRETE-EVENT SIMULATION (added — does not modify existing logic)
            // ============================================================

            Console.WriteLine();
            Console.WriteLine("══════════ SIMULATION RESULTS ══════════");
            Console.Write("Run simulation? (Y/n): ");
            var runSim = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(runSim) || runSim.Trim().ToLower().StartsWith("y"))
            {
                int targetArrivals = ReadTargetArrivals();
                int seed = Environment.TickCount;

                var simResult = DiscreteEventEngine.Run(
                    lambdaPerMin, muPerMin, cv2A, cv2S, numServers, targetArrivals, seed);

                Console.WriteLine();
                Console.WriteLine($"-- SIMULATION (target = {simResult.TargetArrivals} arrivals) --");
                Console.WriteLine($"Customers arrived          : {simResult.Arrived}");
                Console.WriteLine($"Cumulative frequency       : {simResult.CumulativeFrequency:P0}");
                Console.WriteLine($"Arrival generation stopped : {simResult.ArrivalCutoffTime:F2} min");
                Console.WriteLine($"Customers served           : {simResult.Served}");
                Console.WriteLine($"Customers remaining in sys : {simResult.RemainingInSystem}");
                Console.WriteLine($"Completion time            : {simResult.CompletionTime:F2} min");
                Console.WriteLine($"Mean number in queue (Lq)  : {simResult.Lq:F4}");
                Console.WriteLine($"Mean number in system (Ls) : {simResult.Ls:F4}");
                Console.WriteLine($"Avg waiting time (Wq)      : {simResult.Wq:F4} min");
                Console.WriteLine($"Avg time in system (Ws)    : {simResult.Ws:F4} min");
                Console.WriteLine($"Server utilization (ρ)     : {simResult.Rho:F4}");
                Console.WriteLine();
                Console.WriteLine("-- COMPARISON (Analytical vs Simulation) --");
                Console.WriteLine($"{"Metric",-28}{"Analytical",14}{"Simulation",14}");
                Console.WriteLine(new string('-', 56));
                Console.WriteLine($"{"Lq",-28}{res.Lq,14:F4}{simResult.Lq,14:F4}");
                Console.WriteLine($"{"Ls",-28}{res.Ls,14:F4}{simResult.Ls,14:F4}");
                Console.WriteLine($"{"Wq (min)",-28}{res.Wq,14:F4}{simResult.Wq,14:F4}");
                Console.WriteLine($"{"Ws (min)",-28}{res.Ws,14:F4}{simResult.Ws,14:F4}");
                Console.WriteLine($"{"ρ",-28}{res.Rho,14:F4}{simResult.Rho,14:F4}");
            }
            else
            {
                Console.WriteLine("Simulation skipped.");
            }
        }

        private static int ReadTargetArrivals()
        {
            while (true)
            {
                Console.Write($"Target arrivals [{DefaultTargetArrivals}]: ");
                var input = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(input))
                    return DefaultTargetArrivals;

                if (int.TryParse(input, out int target) &&
                    target >= 1 &&
                    target <= DiscreteEventEngine.MaxSupportedArrivals)
                    return target;

                Console.WriteLine($"Enter a whole number between 1 and {DiscreteEventEngine.MaxSupportedArrivals:N0}.");
            }
        }

        // ============================================================
        // TIME UNIT
        // ============================================================
        enum TimeUnit { Seconds, Minutes, Hours }

        static TimeUnit SelectTimeUnit()
        {
            Console.Clear();
            Console.WriteLine("SELECT TIME UNIT FOR ARRIVAL & SERVICE INPUT");
            Console.WriteLine("  1) Seconds");
            Console.WriteLine("  2) Minutes");
            Console.WriteLine("  3) Hours");
            Console.Write("Choice [2]: ");
            var c = Console.ReadLine();
            return c switch
            {
                "1" => TimeUnit.Seconds,
                "3" => TimeUnit.Hours,
                _   => TimeUnit.Minutes
            };
        }

        static string UnitShort(TimeUnit u) => u switch
        {
            TimeUnit.Seconds => "sec",
            TimeUnit.Hours   => "hr",
            _                => "min"
        };

        // Convert a rate expressed per <unit> into a per-minute rate.
        static double ConvertRateToPerMinute(double ratePerUnit, TimeUnit unit)
        {
            return unit switch
            {
                TimeUnit.Seconds => ratePerUnit * 60.0,
                TimeUnit.Hours   => ratePerUnit / 60.0,
                _                => ratePerUnit
            };
        }

        // ============================================================
        // INPUT RESULT CONTAINER
        // ============================================================
        class InputResult
        {
            public bool Valid;
            public string Error = "";
            public string TypeLabel = "";
            public System.Collections.Generic.List<string> DetailLines = new();

            public double MeanInterarrival;
            public double MeanService;
            public double LambdaPerUnit;
            public double MuPerUnit;
            public double? Variance;
            public double? CvSquared;
        }

        // ============================================================
        // ARRIVAL INPUT
        // ============================================================
        static InputResult ReadArrivalInput(TimeUnit unit)
        {
            Console.WriteLine("Choose arrival input format:");
            Console.WriteLine("  1) Mean interarrival time       E[A]");
            Console.WriteLine("  2) Variance of interarrival     V[A]   (requires mean too)");
            Console.WriteLine("  3) Mean and variance            E[A], V[A]");
            Console.WriteLine("  4) Exponential distribution     θ");
            Console.WriteLine("  5) Gamma distribution           k, θ");
            Console.WriteLine("  6) Direct mean arrival rate     λ");
            Console.WriteLine("  7) Uniform distribution         a, b");
            Console.WriteLine("  8) Poisson process (rate)       λ");
            Console.Write("Choice [1]: ");
            var c = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(c)) c = "1";

            var r = new InputResult();

            switch (c)
            {
                case "1":
                {
                    r.TypeLabel = "Mean interarrival time";
                    double ea = ReadPositive("E[A] (" + UnitShort(unit) + "): ");
                    if (ea <= 0) { r.Error = "Mean interarrival time must be > 0."; return r; }
                    r.MeanInterarrival = ea;
                    r.LambdaPerUnit = 1.0 / ea;
                    r.DetailLines.Add($"Average arrival time = {ea:G6} {UnitShort(unit)}");
                    break;
                }
                case "2":
                {
                    r.TypeLabel = "Variance of interarrival (with mean)";
                    Console.WriteLine("  NOTE: Variance alone cannot determine the mean — mean is required.");
                    double ea = ReadPositive("E[A] (" + UnitShort(unit) + "): ");
                    double va = ReadNonNegative("V[A] (" + UnitShort(unit) + "²): ");
                    if (ea <= 0) { r.Error = "Mean interarrival time must be > 0."; return r; }
                    if (va < 0)  { r.Error = "Variance cannot be negative."; return r; }
                    r.MeanInterarrival = ea;
                    r.Variance = va;
                    r.CvSquared = va / (ea * ea);
                    r.LambdaPerUnit = 1.0 / ea;
                    r.DetailLines.Add($"Average arrival time = {ea:G6} {UnitShort(unit)}");
                    r.DetailLines.Add($"Variance arrival time = {va:G6} {UnitShort(unit)}²");
                    break;
                }
                case "3":
                {
                    r.TypeLabel = "Mean and variance (E[A], V[A])";
                    double ea = ReadPositive("E[A] (" + UnitShort(unit) + "): ");
                    double va = ReadNonNegative("V[A] (" + UnitShort(unit) + "²): ");
                    if (ea <= 0) { r.Error = "Mean interarrival time must be > 0."; return r; }
                    if (va < 0)  { r.Error = "Variance cannot be negative."; return r; }
                    r.MeanInterarrival = ea;
                    r.Variance = va;
                    r.CvSquared = va / (ea * ea);
                    r.LambdaPerUnit = 1.0 / ea;
                    r.DetailLines.Add($"Average arrival time = {ea:G6} {UnitShort(unit)}");
                    r.DetailLines.Add($"Variance arrival time = {va:G6} {UnitShort(unit)}²");
                    break;
                }
                case "4":
                {
                    r.TypeLabel = "Exponential distribution";
                    double theta = ReadPositive("θ (mean, " + UnitShort(unit) + "): ");
                    if (theta <= 0) { r.Error = "θ must be > 0."; return r; }
                    r.MeanInterarrival = theta;
                    r.Variance = theta * theta;
                    r.CvSquared = 1.0;
                    r.LambdaPerUnit = 1.0 / theta;
                    r.DetailLines.Add($"Average time b/w customer (θ) = {theta:G6} {UnitShort(unit)}");
                    break;
                }
                case "5":
                {
                    r.TypeLabel = "Gamma distribution";
                    double k     = ReadPositive("k (shape): ");
                    double theta = ReadPositive("θ (scale, " + UnitShort(unit) + "): ");
                    if (k <= 0 || theta <= 0) { r.Error = "k and θ must both be > 0."; return r; }
                    double ea = k * theta;
                    r.MeanInterarrival = ea;
                    r.Variance = k * theta * theta;
                    r.CvSquared = 1.0 / k;
                    r.LambdaPerUnit = 1.0 / ea;
                    r.DetailLines.Add($"k = {k:G6}, θ = {theta:G6} {UnitShort(unit)}");
                    r.DetailLines.Add($"Average arrival time = k·θ = {ea:G6} {UnitShort(unit)}");
                    break;
                }
                case "6":
                {
                    r.TypeLabel = "Direct mean arrival rate λ";
                    double lam = ReadPositive("λ (per " + UnitShort(unit) + "): ");
                    if (lam <= 0) { r.Error = "λ must be > 0."; return r; }
                    r.LambdaPerUnit = lam;
                    r.MeanInterarrival = 1.0 / lam;
                    r.DetailLines.Add($"Arrival rate = {lam:G6} per {UnitShort(unit)}");
                    break;
                }
                case "7":
                {
                    r.TypeLabel = "Uniform distribution";
                    if (!ReadUniformBounds("Uniform", unit, out double a, out double b))
                    {
                        r.Error = "Uniform requires 0 < a < b.";
                        return r;
                    }
                    double ea = (a + b) / 2.0;
                    double va = (b - a) * (b - a) / 12.0;
                    r.MeanInterarrival = ea;
                    r.Variance = va;
                    r.CvSquared = va / (ea * ea);
                    r.LambdaPerUnit = 1.0 / ea;
                    r.DetailLines.Add($"a = {a:G6}, b = {b:G6} {UnitShort(unit)}");
                    r.DetailLines.Add($"Average arrival time  = (a+b)/2 = {ea:G6} {UnitShort(unit)}");
                    r.DetailLines.Add($"Variance arrival time = (b-a)²/12 = {va:G6} {UnitShort(unit)}²");
                    break;
                }
                case "8":
                {
                    r.TypeLabel = "Poisson arrival process";
                    double lam = ReadPositive("λ (arrivals per " + UnitShort(unit) + "): ");
                    if (lam <= 0) { r.Error = "λ must be > 0."; return r; }
                    double ea = 1.0 / lam;
                    r.MeanInterarrival = ea;
                    r.LambdaPerUnit = lam;
                    r.Variance = ea * ea;
                    r.CvSquared = 1.0;
                    r.DetailLines.Add($"λ = {lam:G6} per {UnitShort(unit)}");
                    r.DetailLines.Add($"Average arrival time = 1/λ = {ea:G6} {UnitShort(unit)}");
                    r.DetailLines.Add($"Variance arrival time = 1/λ² = {ea * ea:G6} {UnitShort(unit)}²");
                    break;
                }
                default:
                    r.Error = "Invalid choice.";
                    return r;
            }

            r.Valid = true;
            return r;
        }

        // ============================================================
        // SERVICE INPUT
        // ============================================================
        static InputResult ReadServiceInput(TimeUnit unit)
        {
            Console.WriteLine("Choose service input format:");
            Console.WriteLine("  1) Mean service time            E[S]");
            Console.WriteLine("  2) Variance of service time     V[S]   (requires mean too)");
            Console.WriteLine("  3) Mean and variance            E[S], V[S]");
            Console.WriteLine("  4) Exponential distribution     θ");
            Console.WriteLine("  5) Gamma distribution           k, θ");
            Console.WriteLine("  6) Direct mean service rate     μ");
            Console.WriteLine("  7) Uniform distribution         a, b");
            Console.WriteLine("  8) Poisson process (rate)       μ");
            Console.Write("Choice [1]: ");
            var c = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(c)) c = "1";

            var r = new InputResult();

            switch (c)
            {
                case "1":
                {
                    r.TypeLabel = "Mean service time";
                    double es = ReadPositive("E[S] (" + UnitShort(unit) + "): ");
                    if (es <= 0) { r.Error = "Mean service time must be > 0."; return r; }
                    r.MeanService = es;
                    r.MuPerUnit = 1.0 / es;
                    r.DetailLines.Add($"Average Service Time = {es:G6} {UnitShort(unit)}");
                    break;
                }
                case "2":
                {
                    r.TypeLabel = "Variance of service time (with mean)";
                    Console.WriteLine("  NOTE: Variance alone cannot determine the mean — mean is required.");
                    double es = ReadPositive("E[S] (" + UnitShort(unit) + "): ");
                    double vs = ReadNonNegative("V[S] (" + UnitShort(unit) + "²): ");
                    if (es <= 0) { r.Error = "Mean service time must be > 0."; return r; }
                    if (vs < 0)  { r.Error = "Variance cannot be negative."; return r; }
                    r.MeanService = es;
                    r.Variance = vs;
                    r.CvSquared = vs / (es * es);
                    r.MuPerUnit = 1.0 / es;
                    r.DetailLines.Add($"Average Service Time = {es:G6} {UnitShort(unit)}");
                    r.DetailLines.Add($"Variance Service Time = {vs:G6} {UnitShort(unit)}²");
                    break;
                }
                case "3":
                {
                    r.TypeLabel = "Mean and variance (E[S], V[S])";
                    double es = ReadPositive("E[S] (" + UnitShort(unit) + "): ");
                    double vs = ReadNonNegative("V[S] (" + UnitShort(unit) + "²): ");
                    if (es <= 0) { r.Error = "Mean service time must be > 0."; return r; }
                    if (vs < 0)  { r.Error = "Variance cannot be negative."; return r; }
                    r.MeanService = es;
                    r.Variance = vs;
                    r.CvSquared = vs / (es * es);
                    r.MuPerUnit = 1.0 / es;
                    r.DetailLines.Add($"Average Service Time = {es:G6} {UnitShort(unit)}");
                    r.DetailLines.Add($"Variance Service Time = {vs:G6} {UnitShort(unit)}²");
                    break;
                }
                case "4":
                {
                    r.TypeLabel = "Exponential distribution";
                    double theta = ReadPositive("θ (mean, " + UnitShort(unit) + "): ");
                    if (theta <= 0) { r.Error = "θ must be > 0."; return r; }
                    r.MeanService = theta;
                    r.Variance = theta * theta;
                    r.CvSquared = 1.0;
                    r.MuPerUnit = 1.0 / theta;
                    r.DetailLines.Add($"Average Time(θ) = {theta:G6} {UnitShort(unit)}");
                    break;
                }
                case "5":
                {
                    r.TypeLabel = "Gamma distribution";
                    double k     = ReadPositive("k (shape): ");
                    double theta = ReadPositive("θ (scale, " + UnitShort(unit) + "): ");
                    if (k <= 0 || theta <= 0) { r.Error = "k and θ must both be > 0."; return r; }
                    double es = k * theta;
                    r.MeanService = es;
                    r.Variance = k * theta * theta;
                    r.CvSquared = 1.0 / k;
                    r.MuPerUnit = 1.0 / es;
                    r.DetailLines.Add($"Shape(k) = {k:G6}, θ = {theta:G6} {UnitShort(unit)}");
                    r.DetailLines.Add($"Average service Time = k·θ = {es:G6} {UnitShort(unit)}");
                    break;
                }
                case "6":
                {
                    r.TypeLabel = "Direct mean service rate μ";
                    double mu = ReadPositive("μ (per " + UnitShort(unit) + "): ");
                    if (mu <= 0) { r.Error = "μ must be > 0."; return r; }
                    r.MuPerUnit = mu;
                    r.MeanService = 1.0 / mu;
                    r.DetailLines.Add($"Service Rate = {mu:G6} per {UnitShort(unit)}");
                    break;
                }
                case "7":
                {
                    r.TypeLabel = "Uniform distribution";
                    if (!ReadUniformBounds("Uniform", unit, out double a, out double b))
                    {
                        r.Error = "Uniform requires 0 < a < b.";
                        return r;
                    }
                    double es = (a + b) / 2.0;
                    double vs = (b - a) * (b - a) / 12.0;
                    r.MeanService = es;
                    r.Variance = vs;
                    r.CvSquared = vs / (es * es);
                    r.MuPerUnit = 1.0 / es;
                    r.DetailLines.Add($"a = {a:G6}, b = {b:G6} {UnitShort(unit)}");
                    r.DetailLines.Add($"Average Service Time = (a+b)/2 = {es:G6} {UnitShort(unit)}");
                    r.DetailLines.Add($"Variance Service Time = (b-a)²/12 = {vs:G6} {UnitShort(unit)}²");
                    break;
                }
                case "8":
                {
                    r.TypeLabel = "Poisson service process";
                    double mu = ReadPositive("μ (services per " + UnitShort(unit) + "): ");
                    if (mu <= 0) { r.Error = "μ must be > 0."; return r; }
                    double es = 1.0 / mu;
                    r.MeanService = es;
                    r.MuPerUnit = mu;
                    r.Variance = es * es;
                    r.CvSquared = 1.0;
                    r.DetailLines.Add($"μ = {mu:G6} per {UnitShort(unit)}");
                    r.DetailLines.Add($"Average service time = 1/μ = {es:G6} {UnitShort(unit)}");
                    r.DetailLines.Add($"Variance service time = 1/μ² = {es * es:G6} {UnitShort(unit)}²");
                    break;
                }
                default:
                    r.Error = "Invalid choice.";
                    return r;
            }

            r.Valid = true;
            return r;
        }

        // ============================================================
        // INPUT HELPERS
        // ============================================================
        static double ReadPositive(string prompt)
        {
            Console.Write(prompt);
            var s = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(s)) return -1;
            return double.TryParse(s, out var v) ? v : -1;
        }

        static double ReadNonNegative(string prompt)
        {
            Console.Write(prompt);
            var s = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(s)) return -1;
            return double.TryParse(s, out var v) ? v : -1;
        }

        // Reads a < b pair and returns via out params; returns false on invalid input.
        static bool ReadUniformBounds(string label, TimeUnit unit, out double a, out double b)
        {
            a = ReadPositive($"{label} a (lower bound, {UnitShort(unit)}): ");
            b = ReadPositive($"{label} b (upper bound, {UnitShort(unit)}): ");
            return a > 0 && b > a;
        }

        static double ReadDouble(string prompt, double defaultValue)
        {
            Console.Write(prompt);
            var s = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(s)) return defaultValue;
            return double.TryParse(s, out var v) ? v : defaultValue;
        }


        // Simulation engine is unified in Simulation/DiscreteEventEngine.cs
        // and shared between this console application and the Avalonia GUI.
    }
}