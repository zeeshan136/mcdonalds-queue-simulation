using System;

namespace McDonaldsSimulation.Simulation
{
    public class QueueResults
    {
        public bool IsStable { get; set; }
        public double Rho { get; set; }
        public double P0 { get; set; }
        public double Lq { get; set; }
        public double Ls { get; set; }
        public double Wq { get; set; }
        public double Ws { get; set; }
    }

    public static class QueueMathEngine
    {
        public static QueueResults Calculate(int modelIndex, double lambda, double mu,
                                             double cv2A, double cv2S, int c = 1)
        {
            var res = new QueueResults();
            if (lambda <= 0 || mu <= 0 || c < 1) return res;

            switch (modelIndex)
            {
                case 0: // M/M/1
                case 1: // M/M/c
                {
                    if (lambda >= c * mu)
                    {
                        res.IsStable = false;
                        return res;
                    }
                    res.IsStable = true;
                    res.Rho = lambda / (c * mu);

                    if (c == 1)
                    {
                        res.P0 = 1 - res.Rho;
                        res.Lq = (res.Rho * res.Rho) / (1 - res.Rho);
                    }
                    else
                    {
                        // Erlang C formula for M/M/c
                        double sum = 0;
                        for (int i = 0; i < c; i++)
                            sum += Math.Pow(lambda / mu, i) / Factorial(i);
                        double lastTerm = Math.Pow(lambda / mu, c)
                                          / (Factorial(c) * (1 - res.Rho));
                        res.P0 = 1.0 / (sum + lastTerm);
                        res.Lq = (res.P0 * Math.Pow(lambda / mu, c) * res.Rho)
                                 / (Factorial(c) * Math.Pow(1 - res.Rho, 2));
                    }
                    res.Ls = res.Lq + lambda / mu; // Ls = Lq + λ/μ
                    break;
                }

                case 2: // M/G/1 (Pollaczek-Khinchine)
                {
                    if (lambda >= mu)
                    {
                        res.IsStable = false;
                        return res;
                    }
                    res.IsStable = true;
                    res.Rho = lambda / mu;
                    res.P0 = 1 - res.Rho;
                    res.Lq = (res.Rho * res.Rho * (1 + cv2S)) / (2 * (1 - res.Rho));
                    res.Ls = res.Lq + res.Rho;
                    break;
                }

                case 3: // G/G/1 (Kingman's Approximation)
                {
                    if (lambda >= mu)
                    {
                        res.IsStable = false;
                        return res;
                    }
                    res.IsStable = true;
                    res.Rho = lambda / mu;
                    res.P0 = double.NaN; // P0 is not exact in Kingman's approximation
                    res.Lq = (res.Rho * res.Rho * (cv2A + cv2S)) / (2 * (1 - res.Rho));
                    res.Ls = res.Lq + res.Rho;
                    break;
                }

                case 4: // M/G/c — Allen-Cunneen / Sakasegawa approximation
                {
                    if (lambda >= c * mu)
                    {
                        res.IsStable = false;
                        return res;
                    }
                    res.IsStable = true;
                    res.Rho = lambda / (c * mu);
                    res.P0 = ApproxP0_MMc(lambda, mu, c);
                    double LqMMc = ApproxLq_MMc(lambda, mu, c);
                    res.Lq = LqMMc * (cv2A + cv2S) / 2.0;
                    res.Ls = res.Lq + lambda / mu;
                    break;
                }

                case 5: // G/G/c — Allen-Cunneen approximation (same formula as M/G/c)
                {
                    if (lambda >= c * mu)
                    {
                        res.IsStable = false;
                        return res;
                    }
                    res.IsStable = true;
                    res.Rho = lambda / (c * mu);
                    res.P0 = ApproxP0_MMc(lambda, mu, c);
                    double LqMMc = ApproxLq_MMc(lambda, mu, c);
                    res.Lq = LqMMc * (cv2A + cv2S) / 2.0;
                    res.Ls = res.Lq + lambda / mu;
                    break;
                }
            }

            res.Wq = res.Lq / lambda;
            res.Ws = res.Ls / lambda;
            return res;
        }

        // ============================================================
        // HELPERS
        // ============================================================
        private static double Factorial(int n)
        {
            double result = 1;
            for (int i = 2; i <= n; i++) result *= i;
            return result;
        }

        // M/M/c probability of empty system
        private static double ApproxP0_MMc(double lambda, double mu, int c)
        {
            double a = lambda / mu;          // offered load
            double sum = 0.0;
            double term = 1.0;
            for (int n = 1; n < c; n++)
            {
                term *= a / n;
                sum += term;
            }
            double lastTerm = Math.Pow(a, c) / Factorial(c) * (c / (c - a));
            return 1.0 / (1.0 + sum + lastTerm);
        }

        // M/M/c expected queue length
        private static double ApproxLq_MMc(double lambda, double mu, int c)
        {
            double rho = lambda / (c * mu);
            double p0  = ApproxP0_MMc(lambda, mu, c);
            double a   = lambda / mu;
            return p0 * Math.Pow(a, c) * rho / (Factorial(c) * Math.Pow(1.0 - rho, 2));
        }
    }
}////kjsdf