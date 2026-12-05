
using System;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using McDonaldsSimulation.Simulation;

namespace QueueModelingGUI.ViewModels
{
    public class MainWindowViewModel : INotifyPropertyChanged
    {
        // MODEL SELECTION
        public string[] QueueModels { get; } =
        {
            "M/M/1", "M/M/c", "M/G/1", "G/G/1"
        };

        private int _selectedModelIndex = 0;

        public int SelectedModelIndex
        {
            get => _selectedModelIndex;
            set
            {
                if (_selectedModelIndex == value) return;

                _selectedModelIndex = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ShowNumServers));

                // Reset input formats when model changes
                SelectedArrivalIndex = 0;
                SelectedServiceIndex = 0;
            }
        }

        // NUMBER OF SERVERS
        private string _numServers = "2";

        public string NumServers
        {
            get => _numServers;
            set
            {
                _numServers = value;
                OnPropertyChanged();
            }
        }

        public bool ShowNumServers => SelectedModelIndex == 1;

        // ARRIVAL FORMATS
        public string[] ArrivalFormats { get; } =
        {
            "Mean Interarrival (assume exponential)",
            "Mean & Variance",
            "Exponential (θ)",
            "Gamma (k, θ)",
            "Direct Rate (λ)",
            "Uniform (a, b)",
            "Poisson Process Rate (λ)"
        };

        private int _selectedArrivalIndex = 0;

        public int SelectedArrivalIndex
        {
            get => _selectedArrivalIndex;
            set
            {
                _selectedArrivalIndex = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ShowArrivalBoxB));
            }
        }

        private string _arrivalInputA = "";
        public string ArrivalInputA
        {
            get => _arrivalInputA;
            set
            {
                _arrivalInputA = value;
                OnPropertyChanged();
            }
        }

        private string _arrivalInputB = "";
        public string ArrivalInputB
        {
            get => _arrivalInputB;
            set
            {
                _arrivalInputB = value;
                OnPropertyChanged();
            }
        }

        public bool ShowArrivalBoxB =>
            SelectedArrivalIndex == 1 ||
            SelectedArrivalIndex == 3 ||
            SelectedArrivalIndex == 5;

        // SERVICE FORMATS
        public string[] ServiceFormats { get; } =
        {
            "Mean Service (assume exponential)",
            "Mean & Variance",
            "Exponential (θ)",
            "Gamma (k, θ)",
            "Direct Rate (μ)",
            "Uniform (a, b)"
        };

        private int _selectedServiceIndex = 0;

        public int SelectedServiceIndex
        {
            get => _selectedServiceIndex;
            set
            {
                _selectedServiceIndex = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ShowServiceBoxB));
            }
        }

        private string _serviceInputA = "";
        public string ServiceInputA
        {
            get => _serviceInputA;
            set
            {
                _serviceInputA = value;
                OnPropertyChanged();
            }
        }

        private string _serviceInputB = "";
        public string ServiceInputB
        {
            get => _serviceInputB;
            set
            {
                _serviceInputB = value;
                OnPropertyChanged();
            }
        }

        public bool ShowServiceBoxB =>
            SelectedServiceIndex == 1 ||
            SelectedServiceIndex == 3 ||
            SelectedServiceIndex == 5;

        // TIME UNIT
        public string[] TimeUnits { get; } =
        {
            "Minutes", "Seconds", "Hours"
        };

        private int _selectedTimeUnitIndex = 0;

        public int SelectedTimeUnitIndex
        {
            get => _selectedTimeUnitIndex;
            set
            {
                _selectedTimeUnitIndex = value;
                OnPropertyChanged();
            }
        }

        // RESULTS
        private string _rho = "—";
        public string Rho
        {
            get => _rho;
            set { _rho = value; OnPropertyChanged(); }
        }

        private string _p0 = "—";
        public string P0
        {
            get => _p0;
            set { _p0 = value; OnPropertyChanged(); }
        }

        private string _lq = "—";
        public string Lq
        {
            get => _lq;
            set { _lq = value; OnPropertyChanged(); }
        }

        private string _ls = "—";
        public string Ls
        {
            get => _ls;
            set { _ls = value; OnPropertyChanged(); }
        }

        private string _wq = "—";
        public string Wq
        {
            get => _wq;
            set { _wq = value; OnPropertyChanged(); }
        }

        private string _ws = "—";
        public string Ws
        {
            get => _ws;
            set { _ws = value; OnPropertyChanged(); }
        }

        // CALCULATION
        public void Calculate()
        {
            // Read input values
            if (!TryRead(ArrivalInputA, out double a1) ||
                !TryRead(ServiceInputA, out double s1))
            {
                ShowError("Enter valid numeric inputs.");
                return;
            }

            double a2 = 0;
            double s2 = 0;

            if (ShowArrivalBoxB &&
                !TryRead(ArrivalInputB, out a2))
            {
                ShowError("Enter a valid second arrival value.");
                return;
            }

            if (ShowServiceBoxB &&
                !TryRead(ServiceInputB, out s2))
            {
                ShowError("Enter a valid second service value.");
                return;
            }

            // Calculate arrival mean and CV squared
            if (!TryGetMeanAndCV2(
                SelectedArrivalIndex, a1, a2,
                true, out double meanA, out double cv2A))
            {
                ShowError("Invalid arrival inputs.");
                return;
            }

            // Calculate service mean and CV squared
            if (!TryGetMeanAndCV2(
                SelectedServiceIndex, s1, s2,
                false, out double meanS, out double cv2S))
            {
                ShowError("Invalid service inputs.");
                return;
            }

            // Convert selected time unit to minutes
            double multiplier = SelectedTimeUnitIndex switch
            {
                1 => 60.0,       // Seconds to minutes
                2 => 1.0 / 60.0, // Hours to minutes
                _ => 1.0
            };

            double lambdaPerMin = (1.0 / meanA) * multiplier;
            double muPerMin = (1.0 / meanS) * multiplier;

            if (!double.IsFinite(lambdaPerMin) ||
                !double.IsFinite(muPerMin) ||
                lambdaPerMin <= 0 || muPerMin <= 0)
            {
                ShowError("Invalid arrival or service rate.");
                return;
            }

            // Server count
            int c = 1;

            if (SelectedModelIndex == 1)
            {
                if (!int.TryParse(NumServers, out c) || c < 1)
                {
                    ShowError("Enter a valid number of servers.");
                    return;
                }
            }

            // Calculate queue results
            var res = QueueMathEngine.Calculate(
                SelectedModelIndex,
                lambdaPerMin,
                muPerMin,
                cv2A,
                cv2S,
                c
            );

            if (!res.IsStable)
            {
                ShowError("Unstable system (λ ≥ c·μ).");
                return;
            }

            // Display results
            Rho = res.Rho.ToString("F4");
            P0 = double.IsNaN(res.P0)
                ? "N/A"
                : res.P0.ToString("F4");

            Lq = res.Lq.ToString("F4");
            Ls = res.Ls.ToString("F4");
            Wq = res.Wq.ToString("F4");
            Ws = res.Ws.ToString("F4");
        }

        // INPUT DISTRIBUTION CALCULATIONS
        private bool TryGetMeanAndCV2(
            int formatIndex,
            double val1,
            double val2,
            bool isArrival,
            out double mean,
            out double cv2)
        {
            mean = 0;
            cv2 = 1;

            switch (formatIndex)
            {
                case 0: // Mean, assuming exponential
                    if (val1 <= 0) return false;

                    mean = val1;
                    cv2 = 1;
                    break;

                case 1: // Mean and variance
                    if (val1 <= 0 || val2 < 0) return false;

                    mean = val1;
                    cv2 = val2 / (val1 * val1);
                    break;

                case 2: // Exponential theta
                    if (val1 <= 0) return false;

                    mean = val1;
                    cv2 = 1;
                    break;

                case 3: // Gamma k, theta
                    if (val1 <= 0 || val2 <= 0) return false;

                    mean = val1 * val2;
                    cv2 = 1.0 / val1;
                    break;

                case 4: // Direct rate
                    if (val1 <= 0) return false;

                    mean = 1.0 / val1;
                    cv2 = 1;
                    break;

                case 5: // Uniform a, b
                    if (val1 <= 0 || val2 <= val1) return false;

                    mean = (val1 + val2) / 2.0;

                    double variance =
                        Math.Pow(val2 - val1, 2) / 12.0;

                    cv2 = variance / (mean * mean);
                    break;

                case 6: // Poisson arrival process rate
                    if (!isArrival || val1 <= 0) return false;

                    mean = 1.0 / val1;
                    cv2 = 1;
                    break;

                default:
                    return false;
            }

            return double.IsFinite(mean) &&
                   double.IsFinite(cv2) &&
                   mean > 0 &&
                   cv2 >= 0;
        }

        // NUMERIC INPUT VALIDATION
        private bool TryRead(string input, out double value)
        {
            return double.TryParse(
                input,
                NumberStyles.Float,
                CultureInfo.CurrentCulture,
                out value
            ) && double.IsFinite(value);
        }

        private void ShowError(string message)
        {
            Rho = message;
            P0 = Lq = Ls = Wq = Ws = "—";
        }

        // PROPERTY CHANGED
        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged(
            [CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(propertyName)
            );
        }
    }
}
