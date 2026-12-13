using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia.Threading;
using McDonaldsSimulation.Simulation;
using QueueModelingGUI.Commands;
using QueueModelingGUI.Models;

namespace QueueModelingGUI.ViewModels
{
    public class MainWindowViewModel : INotifyPropertyChanged
    {
        private readonly DiscreteEventEngine _simulator = new();
        private readonly DispatcherTimer _timer;

        private double _lastLambdaPerMin;
        private double _lastMuPerMin;
        private double _lastCv2A = 1.0;
        private double _lastCv2S = 1.0;
        private int _lastNumServers = 1;
        private QueueResults? _lastAnalyticalResult;

        public MainWindowViewModel()
        {
            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(50)
            };
            _timer.Tick += OnSimulationTick;

            CalculateCommand = new RelayCommand(Calculate);
            StartCommand = new RelayCommand(StartSimulation, () => CanStartSimulation);
            PauseCommand = new RelayCommand(PauseSimulation, () => IsSimulationRunning);
            ResumeCommand = new RelayCommand(ResumeSimulation, () => IsSimulationPaused && !_simulator.IsCompleted);
            ResetCommand = new RelayCommand(ResetSimulation);

            UpdateDynamicLabels();
            ValidateConfigurationLive();
            UpdateCommandStates();
        }

        // ============================================================
        // QUEUE MODELS (8 required models)
        // ============================================================
        public QueueModelDefinition[] ModelDefinitions { get; } =
        {
            new("M/M/1", "Markovian arrivals & service, single server (exact)", 0, false, true, true),
            new("M/M/c", "Markovian arrivals & service, multi-server Erlang-C (exact)", 1, true, true, true),
            new("M/G/1", "Markovian arrivals, general service, single server (Pollaczek-Khinchine)", 2, false, true, false),
            new("M/G/c", "Markovian arrivals, general service, multi-server (Allen-Cunneen)", 4, true, true, false),
            new("G/M/1", "General arrivals, Markovian service, single server (Kingman)", 3, false, false, true),
            new("G/M/c", "General arrivals, Markovian service, multi-server (Allen-Cunneen)", 5, true, false, true),
            new("G/G/1", "General arrivals & service, single server (Kingman)", 3, false, false, false),
            new("G/G/c", "General arrivals & service, multi-server (Allen-Cunneen)", 5, true, false, false)
        };

        public string[] QueueModels { get; } =
        {
            "M/M/1", "M/M/c", "M/G/1", "M/G/c", "G/M/1", "G/M/c", "G/G/1", "G/G/c"
        };

        public QueueModelDefinition CurrentModel =>
            ModelDefinitions[Math.Clamp(_selectedModelIndex, 0, ModelDefinitions.Length - 1)];

        private int _selectedModelIndex = 1; // Default M/M/c for McDonald's counters
        public int SelectedModelIndex
        {
            get => _selectedModelIndex;
            set
            {
                if (_selectedModelIndex == value || value < 0 || value >= QueueModels.Length) return;
                _selectedModelIndex = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ShowNumServers));
                OnPropertyChanged(nameof(CurrentModelName));
                OnPropertyChanged(nameof(ModelDescription));

                SelectedArrivalIndex = 4; // Direct Rate λ
                SelectedServiceIndex = 4; // Direct Rate μ
                OnPropertyChanged(nameof(ServerInputText));
                UpdateDynamicLabels();
                ValidateConfigurationLive();
            }
        }

        public string CurrentModelName => CurrentModel.Name;
        public string ModelDescription => CurrentModel.Description;

        // ============================================================
        // PRESETS
        // ============================================================
        public string[] PresetScenarios { get; } =
        {
            "Custom Configuration",
            "Off-Peak Counter (M/M/1)",
            "Lunch Rush Counters (M/M/3)",
            "Standard Shift (M/G/2)",
            "Weekend Rush (G/G/4)"
        };

        private int _selectedPresetIndex = 0;
        public int SelectedPresetIndex
        {
            get => _selectedPresetIndex;
            set
            {
                if (_selectedPresetIndex == value) return;
                _selectedPresetIndex = value;
                OnPropertyChanged();
                ApplyPreset(value);
            }
        }

        private void ApplyPreset(int index)
        {
            switch (index)
            {
                case 1: // Off-Peak M/M/1
                    SelectedModelIndex = 0;
                    SelectedTimeUnitIndex = 0;
                    SelectedArrivalIndex = 4; // Direct Rate λ
                    ArrivalInputA = "0.35";
                    SelectedServiceIndex = 4; // Direct Rate μ
                    ServiceInputA = "0.55";
                    break;
                case 2: // Lunch Rush M/M/3
                    SelectedModelIndex = 1;
                    NumServers = "3";
                    SelectedTimeUnitIndex = 0;
                    SelectedArrivalIndex = 4;
                    ArrivalInputA = "1.20";
                    SelectedServiceIndex = 4;
                    ServiceInputA = "0.50";
                    break;
                case 3: // Standard Shift M/G/2
                    SelectedModelIndex = 3;
                    NumServers = "2";
                    SelectedTimeUnitIndex = 0;
                    SelectedArrivalIndex = 0;
                    ArrivalInputA = "2.2";
                    SelectedServiceIndex = 1; // Mean & Variance
                    ServiceInputA = "1.6";
                    ServiceInputB = "0.64";
                    break;
                case 4: // Weekend Rush G/G/4
                    SelectedModelIndex = 7;
                    NumServers = "4";
                    SelectedTimeUnitIndex = 0;
                    SelectedArrivalIndex = 1;
                    ArrivalInputA = "0.75";
                    ArrivalInputB = "0.35";
                    SelectedServiceIndex = 1;
                    ServiceInputA = "2.1";
                    ServiceInputB = "0.90";
                    break;
            }
        }

        // ============================================================
        // SERVERS & TIME UNIT
        // ============================================================
        private string _numServers = "2";
        public string NumServers
        {
            get => _numServers;
            set
            {
                _numServers = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ServerInputText));
                ValidateConfigurationLive();
            }
        }

        public string ServerInputText
        {
            get => ShowNumServers ? _numServers : "1 (Fixed)";
            set
            {
                if (ShowNumServers)
                {
                    NumServers = value;
                }
            }
        }

        public bool ShowNumServers => CurrentModel.HasMultipleServers;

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
                if (_selectedTimeUnitIndex == value) return;
                _selectedTimeUnitIndex = value;
                OnPropertyChanged();
                UpdateDynamicLabels();
                ValidateConfigurationLive();
            }
        }

        private string UnitShort => SelectedTimeUnitIndex switch
        {
            1 => "sec",
            2 => "hr",
            _ => "min"
        };

        // ============================================================
        // ARRIVAL & SERVICE INPUTS
        // ============================================================
        public string[] ArrivalFormats { get; } =
        {
            "Mean Interarrival (E[A])",
            "Mean & Variance (E[A], V[A])",
            "Exponential (θ)",
            "Gamma (k, θ)",
            "Direct Rate (λ)",
            "Uniform (a, b)",
            "Poisson Process Rate (λ)"
        };

        private int _selectedArrivalIndex = 4;
        public int SelectedArrivalIndex
        {
            get => _selectedArrivalIndex;
            set
            {
                _selectedArrivalIndex = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ShowArrivalBoxB));
                UpdateDynamicLabels();
                ValidateConfigurationLive();
            }
        }

        private string _arrivalInputA = "0.80";
        public string ArrivalInputA
        {
            get => _arrivalInputA;
            set { _arrivalInputA = value; OnPropertyChanged(); ValidateConfigurationLive(); }
        }

        private string _arrivalInputB = "";
        public string ArrivalInputB
        {
            get => _arrivalInputB;
            set { _arrivalInputB = value; OnPropertyChanged(); ValidateConfigurationLive(); }
        }

        public bool ShowArrivalBoxB =>
            SelectedArrivalIndex == 1 ||
            SelectedArrivalIndex == 3 ||
            SelectedArrivalIndex == 5;

        public string[] ServiceFormats { get; } =
        {
            "Mean Service (E[S])",
            "Mean & Variance (E[S], V[S])",
            "Exponential (θ)",
            "Gamma (k, θ)",
            "Direct Rate (μ)",
            "Uniform (a, b)",
            "Poisson Process Rate (μ)"
        };

        private int _selectedServiceIndex = 4;
        public int SelectedServiceIndex
        {
            get => _selectedServiceIndex;
            set
            {
                _selectedServiceIndex = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ShowServiceBoxB));
                UpdateDynamicLabels();
                ValidateConfigurationLive();
            }
        }

        private string _serviceInputA = "0.55";
        public string ServiceInputA
        {
            get => _serviceInputA;
            set { _serviceInputA = value; OnPropertyChanged(); ValidateConfigurationLive(); }
        }

        private string _serviceInputB = "";
        public string ServiceInputB
        {
            get => _serviceInputB;
            set { _serviceInputB = value; OnPropertyChanged(); ValidateConfigurationLive(); }
        }

        public bool ShowServiceBoxB =>
            SelectedServiceIndex == 1 ||
            SelectedServiceIndex == 3 ||
            SelectedServiceIndex == 5;

        // Dynamic Labels
        private string _arrivalLabelA = "Mean E[A] (min)";
        public string ArrivalLabelA { get => _arrivalLabelA; set { _arrivalLabelA = value; OnPropertyChanged(); } }

        private string _arrivalLabelB = "Variance V[A] (min²)";
        public string ArrivalLabelB { get => _arrivalLabelB; set { _arrivalLabelB = value; OnPropertyChanged(); } }

        private string _serviceLabelA = "Mean E[S] (min)";
        public string ServiceLabelA { get => _serviceLabelA; set { _serviceLabelA = value; OnPropertyChanged(); } }

        private string _serviceLabelB = "Variance V[S] (min²)";
        public string ServiceLabelB { get => _serviceLabelB; set { _serviceLabelB = value; OnPropertyChanged(); } }

        private string _modelNote = "";
        public string ModelNote { get => _modelNote; set { _modelNote = value; OnPropertyChanged(); } }

        private string _arrivalPreviewText = "";
        public string ArrivalPreviewText { get => _arrivalPreviewText; set { _arrivalPreviewText = value; OnPropertyChanged(); } }

        private string _servicePreviewText = "";
        public string ServicePreviewText { get => _servicePreviewText; set { _servicePreviewText = value; OnPropertyChanged(); } }

        private string _arrivalErrorText = "";
        public string ArrivalErrorText
        {
            get => _arrivalErrorText;
            set { _arrivalErrorText = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasArrivalError)); }
        }
        public bool HasArrivalError => !string.IsNullOrWhiteSpace(ArrivalErrorText);

        private string _serviceErrorText = "";
        public string ServiceErrorText
        {
            get => _serviceErrorText;
            set { _serviceErrorText = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasServiceError)); }
        }
        public bool HasServiceError => !string.IsNullOrWhiteSpace(ServiceErrorText);

        private string _configValidationSummary = "";
        public string ConfigValidationSummary { get => _configValidationSummary; set { _configValidationSummary = value; OnPropertyChanged(); } }

        private string _configStatusForeground = "#4ADE80";
        public string ConfigStatusForeground { get => _configStatusForeground; set { _configStatusForeground = value; OnPropertyChanged(); } }

        private string _configStatusBackground = "#052E16";
        public string ConfigStatusBackground { get => _configStatusBackground; set { _configStatusBackground = value; OnPropertyChanged(); } }

        private void UpdateDynamicLabels()
        {
            string u = UnitShort;
            (ArrivalLabelA, ArrivalLabelB) = SelectedArrivalIndex switch
            {
                0 => ($"Mean Interarrival E[A] ({u})", ""),
                1 => ($"Mean E[A] ({u})", $"Variance V[A] ({u}²)"),
                2 => ($"Scale θ ({u})", ""),
                3 => ("Shape k", $"Scale θ ({u})"),
                4 => ($"Arrival Rate λ (per {u})", ""),
                5 => ($"Lower Bound a ({u})", $"Upper Bound b ({u})"),
                6 => ($"Poisson Rate λ (per {u})", ""),
                _ => ("Value 1", "Value 2")
            };

            (ServiceLabelA, ServiceLabelB) = SelectedServiceIndex switch
            {
                0 => ($"Mean Service E[S] ({u})", ""),
                1 => ($"Mean E[S] ({u})", $"Variance V[S] ({u}²)"),
                2 => ($"Scale θ ({u})", ""),
                3 => ("Shape k", $"Scale θ ({u})"),
                4 => ($"Service Rate μ (per {u})", ""),
                5 => ($"Lower Bound a ({u})", $"Upper Bound b ({u})"),
                6 => ($"Poisson Rate μ (per {u})", ""),
                _ => ("Value 1", "Value 2")
            };

            var m = CurrentModel;
            if (m.ArrivalIsMarkov && m.ServiceIsMarkov)
                ModelNote = $"{m.Name}: Uses exponential interarrival & service times (CV²_A = 1.0, CV²_S = 1.0).";
            else if (m.ArrivalIsMarkov && !m.ServiceIsMarkov)
                ModelNote = $"{m.Name}: Uses exponential arrivals (CV²_A = 1.0) and general service variance (CV²_S).";
            else if (!m.ArrivalIsMarkov && m.ServiceIsMarkov)
                ModelNote = $"{m.Name}: Uses general arrival variance (CV²_A) and exponential service (CV²_S = 1.0).";
            else
                ModelNote = $"{m.Name}: Uses both arrival and service variability (CV²_A, CV²_S).";
        }

        // ============================================================
        // SIMULATION CONFIGURATION
        // ============================================================
        private string _targetArrivals = "100";
        public string TargetArrivals
        {
            get => _targetArrivals;
            set { _targetArrivals = value; OnPropertyChanged(); }
        }

        private string _simulationSeed = "42";
        public string SimulationSeed
        {
            get => _simulationSeed;
            set { _simulationSeed = value; OnPropertyChanged(); }
        }

        private bool _useFixedSeed = true;
        public bool UseFixedSeed
        {
            get => _useFixedSeed;
            set { _useFixedSeed = value; OnPropertyChanged(); }
        }

        public string[] SpeedOptions { get; } =
        {
            "Smooth (Live)",
            "Fast (5x)",
            "Turbo (20x)",
            "Instant"
        };

        private int _selectedSpeedIndex = 1;
        public int SelectedSpeedIndex
        {
            get => _selectedSpeedIndex;
            set { _selectedSpeedIndex = value; OnPropertyChanged(); }
        }

        // ============================================================
        // ANALYTICAL RESULTS (Preserved property names + extras)
        // ============================================================
        private string _rho = "—";
        public string Rho { get => _rho; set { _rho = value; OnPropertyChanged(); } }

        private string _p0 = "—";
        public string P0 { get => _p0; set { _p0 = value; OnPropertyChanged(); } }

        private string _lq = "—";
        public string Lq { get => _lq; set { _lq = value; OnPropertyChanged(); } }

        private string _ls = "—";
        public string Ls { get => _ls; set { _ls = value; OnPropertyChanged(); } }

        private string _wq = "—";
        public string Wq { get => _wq; set { _wq = value; OnPropertyChanged(); } }

        private string _ws = "—";
        public string Ws { get => _ws; set { _ws = value; OnPropertyChanged(); } }

        private string _derivedRatesSummary = "Configure parameters and click Calculate or Start.";
        public string DerivedRatesSummary
        {
            get => _derivedRatesSummary;
            set { _derivedRatesSummary = value; OnPropertyChanged(); }
        }

        // ============================================================
        // ERROR / STATUS BANNER
        // ============================================================
        private string _errorMessage = "";
        public string ErrorMessage
        {
            get => _errorMessage;
            set
            {
                _errorMessage = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasError));
            }
        }

        public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

        // ============================================================
        // DASHBOARD LIVE KPIs
        // ============================================================
        private string _totalCustomersDisplay = "0";
        public string TotalCustomersDisplay { get => _totalCustomersDisplay; set { _totalCustomersDisplay = value; OnPropertyChanged(); } }

        private string _servedCustomersSubtext = "0 served · 0 in system";
        public string ServedCustomersSubtext { get => _servedCustomersSubtext; set { _servedCustomersSubtext = value; OnPropertyChanged(); } }

        private string _avgWaitingTimeDisplay = "—";
        public string AvgWaitingTimeDisplay { get => _avgWaitingTimeDisplay; set { _avgWaitingTimeDisplay = value; OnPropertyChanged(); } }

        private string _avgServiceTimeDisplay = "—";
        public string AvgServiceTimeDisplay { get => _avgServiceTimeDisplay; set { _avgServiceTimeDisplay = value; OnPropertyChanged(); } }

        private string _serverUtilizationDisplay = "—";
        public string ServerUtilizationDisplay { get => _serverUtilizationDisplay; set { _serverUtilizationDisplay = value; OnPropertyChanged(); } }

        private double _serverUtilizationPercent;
        public double ServerUtilizationPercent { get => _serverUtilizationPercent; set { _serverUtilizationPercent = value; OnPropertyChanged(); } }

        private string _currentQueueLengthDisplay = "0";
        public string CurrentQueueLengthDisplay { get => _currentQueueLengthDisplay; set { _currentQueueLengthDisplay = value; OnPropertyChanged(); } }

        private string _avgQueueLengthSubtext = "Avg Lq: —";
        public string AvgQueueLengthSubtext { get => _avgQueueLengthSubtext; set { _avgQueueLengthSubtext = value; OnPropertyChanged(); } }

        // ============================================================
        // ANALYTICS TAB KPIs & COLLECTIONS
        // ============================================================
        private string _analyticsAvgWait = "—";
        public string AnalyticsAvgWait { get => _analyticsAvgWait; set { _analyticsAvgWait = value; OnPropertyChanged(); } }

        private string _analyticsAvgSystemTime = "—";
        public string AnalyticsAvgSystemTime { get => _analyticsAvgSystemTime; set { _analyticsAvgSystemTime = value; OnPropertyChanged(); } }

        private string _analyticsUtilization = "—";
        public string AnalyticsUtilization { get => _analyticsUtilization; set { _analyticsUtilization = value; OnPropertyChanged(); } }

        private string _analyticsQueueLength = "—";
        public string AnalyticsQueueLength { get => _analyticsQueueLength; set { _analyticsQueueLength = value; OnPropertyChanged(); } }

        private string _analyticsThroughput = "—";
        public string AnalyticsThroughput { get => _analyticsThroughput; set { _analyticsThroughput = value; OnPropertyChanged(); } }

        // ============================================================
        // SIMULATION CLOCK & STATE
        // ============================================================
        private bool _isSimulationRunning;
        public bool IsSimulationRunning
        {
            get => _isSimulationRunning;
            private set
            {
                _isSimulationRunning = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanStartSimulation));
                UpdateCommandStates();
            }
        }

        private bool _isSimulationPaused;
        public bool IsSimulationPaused
        {
            get => _isSimulationPaused;
            private set
            {
                _isSimulationPaused = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanStartSimulation));
                UpdateCommandStates();
            }
        }

        public bool CanStartSimulation => !IsSimulationRunning && !IsSimulationPaused;

        private string _simulationStatusLabel = "Ready";
        public string SimulationStatusLabel
        {
            get => _simulationStatusLabel;
            set { _simulationStatusLabel = value; OnPropertyChanged(); }
        }

        private string _simulationClockDisplay = "0.0 min elapsed";
        public string SimulationClockDisplay
        {
            get => _simulationClockDisplay;
            set { _simulationClockDisplay = value; OnPropertyChanged(); }
        }

        private string _cumulativeFrequencyDisplay = "0 / 100 arrivals (0%)";
        public string CumulativeFrequencyDisplay
        {
            get => _cumulativeFrequencyDisplay;
            set { _cumulativeFrequencyDisplay = value; OnPropertyChanged(); }
        }

        private double _simulationProgress;
        public double SimulationProgress
        {
            get => _simulationProgress;
            set { _simulationProgress = value; OnPropertyChanged(); }
        }

        private IReadOnlyList<CustomerRecord> _ganttCustomers = Array.Empty<CustomerRecord>();
        public IReadOnlyList<CustomerRecord> GanttCustomers
        {
            get => _ganttCustomers;
            set { _ganttCustomers = value; OnPropertyChanged(); }
        }

        private double _ganttCurrentTime;
        public double GanttCurrentTime
        {
            get => _ganttCurrentTime;
            set { _ganttCurrentTime = value; OnPropertyChanged(); }
        }

        private double _ganttChartHeight = 120;
        public double GanttChartHeight
        {
            get => _ganttChartHeight;
            set { _ganttChartHeight = value; OnPropertyChanged(); }
        }

        private double _serverTimelineHeight = 120;
        public double ServerTimelineHeight
        {
            get => _serverTimelineHeight;
            set { _serverTimelineHeight = value; OnPropertyChanged(); }
        }

        // ============================================================
        // CUSTOMER MANAGEMENT & COLLECTIONS
        // ============================================================
        public string[] CustomerStatusFilters { get; } =
        {
            "All Statuses", "Waiting", "In Service", "Completed"
        };

        private int _selectedCustomerFilterIndex = 0;
        public int SelectedCustomerFilterIndex
        {
            get => _selectedCustomerFilterIndex;
            set
            {
                _selectedCustomerFilterIndex = value;
                OnPropertyChanged();
                RefreshCustomerList();
            }
        }

        private string _customerSearchText = "";
        public string CustomerSearchText
        {
            get => _customerSearchText;
            set
            {
                _customerSearchText = value;
                OnPropertyChanged();
                RefreshCustomerList();
            }
        }

        private string _customerCountSummary = "No customers simulated yet.";
        public string CustomerCountSummary
        {
            get => _customerCountSummary;
            set { _customerCountSummary = value; OnPropertyChanged(); }
        }

        public ObservableCollection<CustomerRecord> FilteredCustomers { get; } = new();
        public ObservableCollection<ServerStatusItem> ServerStatuses { get; } = new();
        public ObservableCollection<ComparisonMetricRow> ComparisonRows { get; } = new();

        public bool HasServerStatuses => ServerStatuses.Count > 0;
        public bool HasFilteredCustomers => FilteredCustomers.Count > 0;

        private IReadOnlyList<TimelinePoint> _timelinePoints = Array.Empty<TimelinePoint>();
        public IReadOnlyList<TimelinePoint> TimelinePoints
        {
            get => _timelinePoints;
            set { _timelinePoints = value; OnPropertyChanged(); }
        }

        private IReadOnlyList<ComparisonMetricRow> _chartComparisonItems = Array.Empty<ComparisonMetricRow>();
        public IReadOnlyList<ComparisonMetricRow> ChartComparisonItems
        {
            get => _chartComparisonItems;
            set { _chartComparisonItems = value; OnPropertyChanged(); }
        }

        // ============================================================
        // COMMANDS
        // ============================================================
        public RelayCommand CalculateCommand { get; }
        public RelayCommand StartCommand { get; }
        public RelayCommand PauseCommand { get; }
        public RelayCommand ResumeCommand { get; }
        public RelayCommand ResetCommand { get; }

        private void UpdateCommandStates()
        {
            CalculateCommand.RaiseCanExecuteChanged();
            StartCommand.RaiseCanExecuteChanged();
            PauseCommand.RaiseCanExecuteChanged();
            ResumeCommand.RaiseCanExecuteChanged();
            ResetCommand.RaiseCanExecuteChanged();
        }

        // ============================================================
        // ANALYTICAL CALCULATION (Preserved + Extended)
        // ============================================================
        public void Calculate()
        {
            if (!TryValidateAndComputeRates(
                out double lambdaPerMin,
                out double muPerMin,
                out double cv2A,
                out double cv2S,
                out int c,
                out double meanA,
                out double meanS))
            {
                return;
            }

            var model = CurrentModel;
            double effectiveCv2A = model.ArrivalIsMarkov ? 1.0 : cv2A;
            double effectiveCv2S = model.ServiceIsMarkov ? 1.0 : cv2S;

            var res = QueueMathEngine.Calculate(
                model.MathEngineIndex,
                lambdaPerMin,
                muPerMin,
                effectiveCv2A,
                effectiveCv2S,
                c);

            if (!res.IsStable)
            {
                int minC = (int)Math.Floor(lambdaPerMin / muPerMin) + 1;
                ShowError($"Unstable system for {model.Name}: λ ({lambdaPerMin:F4}/min) ≥ {c}·μ ({c * muPerMin:F4}/min). Try c ≥ {minC} or increase service rate.");
                _lastAnalyticalResult = null;
                return;
            }

            ErrorMessage = "";
            _lastLambdaPerMin = lambdaPerMin;
            _lastMuPerMin = muPerMin;
            _lastCv2A = effectiveCv2A;
            _lastCv2S = effectiveCv2S;
            _lastNumServers = c;
            _lastAnalyticalResult = res;

            Rho = $"{res.Rho:F4} ({res.Rho * 100:F1}%)";
            P0 = double.IsNaN(res.P0) ? "N/A" : res.P0.ToString("F4");
            Lq = $"{res.Lq:F4} cust";
            Ls = $"{res.Ls:F4} cust";
            Wq = $"{res.Wq:F4} min";
            Ws = $"{res.Ws:F4} min";

            DerivedRatesSummary =
                $"Model: {model.Name} (c={c})  |  λ = {lambdaPerMin:F4}/min  |  μ = {muPerMin:F4}/min  |  " +
                $"E[A] = {meanA:F3} {UnitShort}, E[S] = {meanS:F3} {UnitShort}  |  " +
                $"CV²_A = {effectiveCv2A:F3}, CV²_S = {effectiveCv2S:F3}";

            if (!_simulator.IsInitialized)
            {
                AvgWaitingTimeDisplay = $"{res.Wq:F3} min (analytical)";
                AvgServiceTimeDisplay = $"{1.0 / muPerMin:F3} min (mean)";
                ServerUtilizationDisplay = $"{res.Rho * 100:F1}% (analytical)";
                ServerUtilizationPercent = Math.Clamp(res.Rho * 100.0, 0, 100);
                AvgQueueLengthSubtext = $"Analytical Lq: {res.Lq:F3}";
                UpdateAnalyticsAndComparison(res, hasSim: false);
            }
            else
            {
                UpdateAnalyticsAndComparison(res, hasSim: true);
            }
        }

        // ============================================================
        // SIMULATION LIFECYCLE (Start / Pause / Resume / Reset)
        // ============================================================
        public void StartSimulation()
        {
            Calculate();
            if (HasError || _lastAnalyticalResult == null) return;

            if (!int.TryParse(TargetArrivals, out int targetArrivals) ||
                targetArrivals < 1 ||
                targetArrivals > DiscreteEventEngine.MaxSupportedArrivals)
            {
                ShowError($"Target arrivals must be a whole number between 1 and {DiscreteEventEngine.MaxSupportedArrivals:N0}.");
                return;
            }

            int seed;
            if (UseFixedSeed)
            {
                if (!int.TryParse(SimulationSeed, out seed))
                {
                    ShowError("Enter a valid integer seed or uncheck Fixed Seed.");
                    return;
                }
            }
            else
            {
                seed = Environment.TickCount;
                SimulationSeed = seed.ToString(CultureInfo.InvariantCulture);
            }

            _timer.Stop();
            _simulator.Initialize(
                _lastLambdaPerMin,
                _lastMuPerMin,
                _lastCv2A,
                _lastCv2S,
                _lastNumServers,
                targetArrivals,
                seed);

            if (SelectedSpeedIndex == 3) // Instant
            {
                _simulator.RunToEnd();
                IsSimulationRunning = false;
                IsSimulationPaused = false;
                SimulationStatusLabel = "Completed";
                SyncSimulationToUI();
            }
            else
            {
                IsSimulationRunning = true;
                IsSimulationPaused = false;
                SimulationStatusLabel = "Running";
                SyncSimulationToUI();
                _timer.Start();
            }
        }

        public void PauseSimulation()
        {
            if (!IsSimulationRunning) return;
            _timer.Stop();
            IsSimulationRunning = false;
            IsSimulationPaused = true;
            SimulationStatusLabel = "Paused";
        }

        public void ResumeSimulation()
        {
            if (!IsSimulationPaused || _simulator.IsCompleted) return;
            IsSimulationRunning = true;
            IsSimulationPaused = false;
            SimulationStatusLabel = "Running";
            _timer.Start();
        }

        public void ResetSimulation()
        {
            _timer.Stop();
            _simulator.Reset();

            IsSimulationRunning = false;
            IsSimulationPaused = false;
            SimulationStatusLabel = "Ready";

            int targetArrivals = int.TryParse(TargetArrivals, out int parsedTarget) && parsedTarget > 0
                ? parsedTarget
                : 100;
            SimulationClockDisplay = "0.0 min elapsed";
            CumulativeFrequencyDisplay = $"0 / {targetArrivals} arrivals (0%)";
            SimulationProgress = 0.0;

            TotalCustomersDisplay = "0";
            ServedCustomersSubtext = "0 served · 0 in system";
            CurrentQueueLengthDisplay = "0";

            if (_lastAnalyticalResult != null)
            {
                AvgWaitingTimeDisplay = $"{_lastAnalyticalResult.Wq:F3} min (analytical)";
                AvgServiceTimeDisplay = $"{1.0 / _lastMuPerMin:F3} min (mean)";
                ServerUtilizationDisplay = $"{_lastAnalyticalResult.Rho * 100:F1}% (analytical)";
                ServerUtilizationPercent = Math.Clamp(_lastAnalyticalResult.Rho * 100.0, 0, 100);
                AvgQueueLengthSubtext = $"Analytical Lq: {_lastAnalyticalResult.Lq:F3}";
                UpdateAnalyticsAndComparison(_lastAnalyticalResult, hasSim: false);
            }
            else
            {
                AvgWaitingTimeDisplay = "—";
                AvgServiceTimeDisplay = "—";
                ServerUtilizationDisplay = "—";
                ServerUtilizationPercent = 0;
                AvgQueueLengthSubtext = "Avg Lq: —";
                AnalyticsAvgWait = "—";
                AnalyticsAvgSystemTime = "—";
                AnalyticsUtilization = "—";
                AnalyticsQueueLength = "—";
                AnalyticsThroughput = "—";
                ComparisonRows.Clear();
                ChartComparisonItems = Array.Empty<ComparisonMetricRow>();
            }

            FilteredCustomers.Clear();
            ServerStatuses.Clear();
            TimelinePoints = Array.Empty<TimelinePoint>();
            GanttCustomers = Array.Empty<CustomerRecord>();
            GanttCurrentTime = 0;
            GanttChartHeight = 120;
            ServerTimelineHeight = 120;
            CustomerCountSummary = "No customers simulated yet.";
            OnPropertyChanged(nameof(HasServerStatuses));
            OnPropertyChanged(nameof(HasFilteredCustomers));
        }

        private void OnSimulationTick(object? sender, EventArgs e)
        {
            if (!_simulator.IsInitialized)
            {
                _timer.Stop();
                IsSimulationRunning = false;
                return;
            }

            double meanInterarrival = 1.0 / _lastLambdaPerMin;
            double stepMinutes = SelectedSpeedIndex switch
            {
                0 => Math.Max(0.01, meanInterarrival * 0.5), // Smooth
                1 => Math.Max(0.05, meanInterarrival * 5.0), // Fast
                2 => Math.Max(0.1, meanInterarrival * 20.0), // Turbo
                _ => meanInterarrival
            };

            _simulator.StepTo(_simulator.CurrentTime + stepMinutes);
            SyncSimulationToUI();

            if (_simulator.IsCompleted)
            {
                _timer.Stop();
                IsSimulationRunning = false;
                IsSimulationPaused = false;
                SimulationStatusLabel = "Completed";
            }
            else if (_simulator.CumulativeFrequency >= 1.0)
            {
                SimulationStatusLabel = "Draining";
            }
        }

        private void SyncSimulationToUI()
        {
            double t = _simulator.CurrentTime;
            SimulationClockDisplay = $"{t:F1} min elapsed";
            SimulationProgress = _simulator.CumulativeFrequency * 100.0;
            GanttCurrentTime = t;
            CumulativeFrequencyDisplay =
                $"{_simulator.Arrived} / {_simulator.TargetArrivals} arrivals ({_simulator.CumulativeFrequency:P0})";

            TotalCustomersDisplay = _simulator.Arrived.ToString(CultureInfo.InvariantCulture);
            ServedCustomersSubtext = $"{_simulator.Served} served · {_simulator.CurrentInService} serving · {_simulator.CurrentQueueLength} queued";

            AvgWaitingTimeDisplay = $"{_simulator.AverageWaitingTime:F3} min";
            AvgServiceTimeDisplay = _simulator.Served > 0
                ? $"{_simulator.AverageServiceTime:F3} min"
                : $"{1.0 / Math.Max(1e-9, _lastMuPerMin):F3} min (mean)";

            double utilPct = _simulator.ServerUtilization * 100.0;
            ServerUtilizationDisplay = $"{utilPct:F1}%";
            ServerUtilizationPercent = Math.Clamp(utilPct, 0.0, 100.0);

            CurrentQueueLengthDisplay = _simulator.CurrentQueueLength.ToString(CultureInfo.InvariantCulture);
            AvgQueueLengthSubtext = $"Avg Lq: {_simulator.AverageQueueLength:F3} · Ls: {_simulator.AverageSystemLength:F3}";

            ServerStatuses.Clear();
            foreach (var srv in _simulator.GetServerStatuses())
            {
                ServerStatuses.Add(new ServerStatusItem
                {
                    ServerNumber = srv.ServerNumber,
                    IsBusy = srv.IsBusy,
                    CurrentCustomer = srv.IsBusy ? $"C-{srv.CurrentCustomerId:D4}" : "Idle",
                    BusyTime = srv.BusyTime,
                    UtilizationPercent = srv.UtilizationPercent
                });
            }
            ServerTimelineHeight = Math.Max(120, 86 + ServerStatuses.Count * 50.0);
            OnPropertyChanged(nameof(HasServerStatuses));

            var timeline = new List<TimelinePoint>(_simulator.Timeline.Count);
            foreach (var pt in _simulator.Timeline)
            {
                timeline.Add(new TimelinePoint
                {
                    Time = pt.Time,
                    QueueLength = pt.QueueLength,
                    InSystem = pt.InSystem,
                    AvgQueueLength = pt.AvgQueueLength,
                    Utilization = pt.Utilization,
                    AvgWaitingTime = pt.AvgWaitingTime,
                    ThroughputPerHour = pt.ThroughputPerHour
                });
            }
            TimelinePoints = timeline;

            var ganttCustomers = new List<CustomerRecord>(_simulator.Customers.Count);
            foreach (var customer in _simulator.Customers)
            {
                ganttCustomers.Add(new CustomerRecord
                {
                    CustomerId = customer.CustomerId,
                    ArrivalTime = customer.ArrivalTime,
                    ServiceStartTime = customer.ServiceStartTime,
                    ServiceCompletionTime = customer.ServiceCompletionTime,
                    ServiceDuration = customer.ServiceDuration,
                    ServerNumber = customer.ServerNumber,
                    Status = customer.Status,
                    CurrentClock = customer.CurrentClock
                });
            }
            GanttCustomers = ganttCustomers;
            GanttChartHeight = Math.Max(120, 76 + ganttCustomers.Count * 26.0);
            RefreshCustomerList();

            if (_lastAnalyticalResult != null)
            {
                UpdateAnalyticsAndComparison(_lastAnalyticalResult, hasSim: true);
            }
        }

        private void RefreshCustomerList()
        {
            FilteredCustomers.Clear();
            if (!_simulator.IsInitialized)
            {
                CustomerCountSummary = "No customers simulated yet.";
                OnPropertyChanged(nameof(HasFilteredCustomers));
                return;
            }

            var all = _simulator.Customers;
            int waitingCount = 0;
            int inServiceCount = 0;
            int completedCount = 0;

            string filterStatus = SelectedCustomerFilterIndex switch
            {
                1 => "Waiting",
                2 => "In Service",
                3 => "Completed",
                _ => ""
            };
            string query = CustomerSearchText.Trim();

            for (int i = all.Count - 1; i >= 0; i--)
            {
                var c = all[i];
                if (c.Status == "Waiting") waitingCount++;
                else if (c.Status == "In Service") inServiceCount++;
                else if (c.Status == "Completed") completedCount++;

                if (!string.IsNullOrEmpty(filterStatus) && c.Status != filterStatus)
                    continue;

                var record = new CustomerRecord
                {
                    CustomerId = c.CustomerId,
                    ArrivalTime = c.ArrivalTime,
                    ServiceStartTime = c.ServiceStartTime,
                    ServiceCompletionTime = c.ServiceCompletionTime,
                    ServiceDuration = c.ServiceDuration,
                    ServerNumber = c.ServerNumber,
                    Status = c.Status,
                    CurrentClock = c.CurrentClock
                };

                if (!string.IsNullOrEmpty(query) &&
                    !record.CustomerCode.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                    !record.CustomerId.ToString(CultureInfo.InvariantCulture).Contains(query, StringComparison.OrdinalIgnoreCase))
                    continue;

                FilteredCustomers.Add(record);
            }

            CustomerCountSummary =
                $"Total: {all.Count}  ·  Waiting: {waitingCount}  ·  In Service: {inServiceCount}  ·  Completed: {completedCount}";
            OnPropertyChanged(nameof(HasFilteredCustomers));
        }

        private void UpdateAnalyticsAndComparison(QueueResults res, bool hasSim)
        {
            if (hasSim)
            {
                AnalyticsAvgWait = $"{_simulator.AverageWaitingTime:F4} min";
                AnalyticsAvgSystemTime = $"{_simulator.AverageSystemTime:F4} min";
                AnalyticsUtilization = $"{_simulator.ServerUtilization * 100:F2}%";
                AnalyticsQueueLength = $"{_simulator.AverageQueueLength:F4} (live: {_simulator.CurrentQueueLength})";
                AnalyticsThroughput = $"{_simulator.ThroughputPerHour:F1} / hr ({_simulator.ThroughputPerMinute:F3} / min)";
            }
            else
            {
                AnalyticsAvgWait = $"{res.Wq:F4} min (analytical)";
                AnalyticsAvgSystemTime = $"{res.Ws:F4} min (analytical)";
                AnalyticsUtilization = $"{res.Rho * 100:F2}% (analytical)";
                AnalyticsQueueLength = $"{res.Lq:F4} (analytical)";
                AnalyticsThroughput = $"{_lastLambdaPerMin * 60.0:F1} / hr (expected)";
            }

            var rows = new List<ComparisonMetricRow>
            {
                BuildComparisonRow("Lq", "cust", res.Lq, hasSim ? _simulator.AverageQueueLength : double.NaN),
                BuildComparisonRow("Ls", "cust", res.Ls, hasSim ? _simulator.AverageSystemLength : double.NaN),
                BuildComparisonRow("Wq", "min", res.Wq, hasSim ? _simulator.AverageWaitingTime : double.NaN),
                BuildComparisonRow("Ws", "min", res.Ws, hasSim ? _simulator.AverageSystemTime : double.NaN),
                BuildComparisonRow("ρ", "ratio", res.Rho, hasSim ? _simulator.ServerUtilization : double.NaN)
            };

            ComparisonRows.Clear();
            foreach (var row in rows) ComparisonRows.Add(row);
            ChartComparisonItems = hasSim ? rows : Array.Empty<ComparisonMetricRow>();
        }

        private static ComparisonMetricRow BuildComparisonRow(string metric, string unit, double analytical, double sim)
        {
            bool hasSim = !double.IsNaN(sim) && double.IsFinite(sim);
            double diff = hasSim ? sim - analytical : 0;
            return new ComparisonMetricRow
            {
                Metric = metric,
                Unit = unit,
                AnalyticalDisplay = $"{analytical:F4}",
                SimulationDisplay = hasSim ? $"{sim:F4}" : "—",
                DifferenceDisplay = hasSim ? $"{diff:+0.0000;-0.0000;0.0000}" : "—",
                AnalyticalNumeric = analytical,
                SimulationNumeric = hasSim ? sim : 0
            };
        }

        public void RestoreDefaultConfiguration()
        {
            _selectedPresetIndex = 0;
            OnPropertyChanged(nameof(SelectedPresetIndex));
            SelectedModelIndex = 1; // M/M/c
            NumServers = "2";
            SelectedTimeUnitIndex = 0; // Minutes
            SelectedArrivalIndex = 4; // Direct Rate λ
            ArrivalInputA = "0.80";
            ArrivalInputB = "";
            SelectedServiceIndex = 4; // Direct Rate μ
            ServiceInputA = "0.55";
            ServiceInputB = "";
            TargetArrivals = "100";
            UseFixedSeed = true;
            SimulationSeed = "42";
            SelectedSpeedIndex = 1;
            ErrorMessage = "";
            ValidateConfigurationLive();
        }

        private void ValidateConfigurationLive()
        {
            double multiplier = SelectedTimeUnitIndex switch
            {
                1 => 60.0,
                2 => 1.0 / 60.0,
                _ => 1.0
            };

            bool arrivalValid = TryValidateComponent(
                isArrival: true,
                SelectedArrivalIndex,
                ArrivalInputA,
                ArrivalInputB,
                ShowArrivalBoxB,
                out double meanA,
                out double cv2A,
                out string arrErr);

            double lambdaPerMin = arrivalValid ? (1.0 / meanA) * multiplier : 0;
            if (arrivalValid && double.IsFinite(lambdaPerMin) && lambdaPerMin > 0)
            {
                ArrivalErrorText = "";
                double effCv2A = CurrentModel.ArrivalIsMarkov ? 1.0 : cv2A;
                ArrivalPreviewText = $"λ = {lambdaPerMin:F4}/min ({lambdaPerMin * 60:F1}/hr)  ·  E[A] = {meanA:F3} {UnitShort}  ·  CV² = {effCv2A:F3}";
            }
            else
            {
                ArrivalErrorText = string.IsNullOrEmpty(arrErr) ? "Invalid arrival rate or parameters." : arrErr;
                ArrivalPreviewText = "";
            }

            bool serviceValid = TryValidateComponent(
                isArrival: false,
                SelectedServiceIndex,
                ServiceInputA,
                ServiceInputB,
                ShowServiceBoxB,
                out double meanS,
                out double cv2S,
                out string svcErr);

            double muPerMin = serviceValid ? (1.0 / meanS) * multiplier : 0;
            if (serviceValid && double.IsFinite(muPerMin) && muPerMin > 0)
            {
                ServiceErrorText = "";
                double effCv2S = CurrentModel.ServiceIsMarkov ? 1.0 : cv2S;
                ServicePreviewText = $"μ = {muPerMin:F4}/min ({muPerMin * 60:F1}/hr)  ·  E[S] = {meanS:F3} {UnitShort}  ·  CV² = {effCv2S:F3}";
            }
            else
            {
                ServiceErrorText = string.IsNullOrEmpty(svcErr) ? "Invalid service rate or parameters." : svcErr;
                ServicePreviewText = "";
            }

            int c = 1;
            string serverErr = "";
            if (ShowNumServers && (!int.TryParse(NumServers, out c) || c < 1 || c > 50))
            {
                serverErr = !int.TryParse(NumServers, out _)
                    ? "Number of servers (c) must be a whole integer."
                    : "Number of servers (c) must be between 1 and 50.";
            }

            if (!string.IsNullOrEmpty(ArrivalErrorText) || !string.IsNullOrEmpty(ServiceErrorText) || !string.IsNullOrEmpty(serverErr))
            {
                ConfigValidationSummary = !string.IsNullOrEmpty(serverErr)
                    ? serverErr
                    : (!string.IsNullOrEmpty(ArrivalErrorText) ? ArrivalErrorText : ServiceErrorText);
                ConfigStatusForeground = "#FCA5A5";
                ConfigStatusBackground = "#450A0A";
                return;
            }

            double rho = lambdaPerMin / (c * muPerMin);
            if (lambdaPerMin >= c * muPerMin)
            {
                int minC = (int)Math.Floor(lambdaPerMin / muPerMin) + 1;
                ConfigValidationSummary = $"Unstable (ρ = {rho:F2} ≥ 1): λ ({lambdaPerMin:F3}/min) ≥ {c}·μ ({c * muPerMin:F3}/min). Use c ≥ {minC} or increase μ.";
                ConfigStatusForeground = "#FCA5A5";
                ConfigStatusBackground = "#450A0A";
            }
            else
            {
                ConfigValidationSummary = $"Valid & Stable ({CurrentModel.Name}, c={c})  ·  Traffic intensity ρ = {rho * 100:F1}%";
                ConfigStatusForeground = "#86EFAC";
                ConfigStatusBackground = "#052E16";
            }
        }

        // ============================================================
        // VALIDATION & DISTRIBUTION MATH (Preserved)
        // ============================================================
        private bool TryValidateAndComputeRates(
            out double lambdaPerMin,
            out double muPerMin,
            out double cv2A,
            out double cv2S,
            out int c,
            out double meanA,
            out double meanS)
        {
            lambdaPerMin = muPerMin = cv2A = cv2S = meanA = meanS = 0;
            c = 1;

            if (!TryValidateComponent(true, SelectedArrivalIndex, ArrivalInputA, ArrivalInputB, ShowArrivalBoxB, out meanA, out cv2A, out string arrivalError))
            {
                ShowError(arrivalError);
                return false;
            }

            if (!TryValidateComponent(false, SelectedServiceIndex, ServiceInputA, ServiceInputB, ShowServiceBoxB, out meanS, out cv2S, out string serviceError))
            {
                ShowError(serviceError);
                return false;
            }

            double multiplier = SelectedTimeUnitIndex switch
            {
                1 => 60.0,       // Seconds -> per minute
                2 => 1.0 / 60.0, // Hours -> per minute
                _ => 1.0
            };

            lambdaPerMin = (1.0 / meanA) * multiplier;
            muPerMin = (1.0 / meanS) * multiplier;

            if (!double.IsFinite(lambdaPerMin) || !double.IsFinite(muPerMin) ||
                lambdaPerMin <= 0 || muPerMin <= 0)
            {
                ShowError("Derived arrival or service rate is out of valid numeric range.");
                return false;
            }

            if (ShowNumServers)
            {
                if (!int.TryParse(NumServers, out c))
                {
                    ShowError("Number of servers (c) must be a whole integer.");
                    return false;
                }
                if (c < 1 || c > 50)
                {
                    ShowError("Number of servers (c) must be between 1 and 50.");
                    return false;
                }
            }

            return true;
        }

        private bool TryValidateComponent(
            bool isArrival,
            int formatIndex,
            string inputA,
            string inputB,
            bool needsSecondBox,
            out double mean,
            out double cv2,
            out string error)
        {
            mean = 0;
            cv2 = 1;
            error = "";
            string kind = isArrival ? "Arrival" : "Service";
            string symbolRate = isArrival ? "λ" : "μ";
            string symbolMean = isArrival ? "E[A]" : "E[S]";
            string symbolVar = isArrival ? "V[A]" : "V[S]";

            if (string.IsNullOrWhiteSpace(inputA))
            {
                error = $"{kind} primary value is required.";
                return false;
            }
            if (!TryRead(inputA, out double val1))
            {
                error = $"{kind} primary value must be a valid finite number.";
                return false;
            }

            double val2 = 0;
            if (needsSecondBox)
            {
                if (string.IsNullOrWhiteSpace(inputB))
                {
                    error = $"{kind} second parameter is required for the selected format.";
                    return false;
                }
                if (!TryRead(inputB, out val2))
                {
                    error = $"{kind} second parameter must be a valid finite number.";
                    return false;
                }
            }

            switch (formatIndex)
            {
                case 0:
                    if (val1 <= 0) { error = $"Mean {symbolMean} must be greater than 0."; return false; }
                    break;
                case 1:
                    if (val1 <= 0) { error = $"Mean {symbolMean} must be greater than 0."; return false; }
                    if (val2 < 0) { error = $"Variance {symbolVar} cannot be negative."; return false; }
                    break;
                case 2:
                    if (val1 <= 0) { error = $"{kind} scale θ must be greater than 0."; return false; }
                    break;
                case 3:
                    if (val1 <= 0) { error = $"{kind} Gamma shape k must be greater than 0."; return false; }
                    if (val2 <= 0) { error = $"{kind} Gamma scale θ must be greater than 0."; return false; }
                    break;
                case 4:
                case 6:
                    if (val1 <= 0) { error = $"{kind} rate {symbolRate} must be greater than 0."; return false; }
                    break;
                case 5:
                    if (val1 <= 0) { error = $"{kind} Uniform lower bound a must be greater than 0."; return false; }
                    if (val2 <= val1) { error = $"{kind} Uniform upper bound b must be greater than lower bound a."; return false; }
                    break;
                default:
                    error = $"Unsupported {kind.ToLowerInvariant()} format.";
                    return false;
            }

            if (!TryGetMeanAndCV2(formatIndex, val1, val2, isArrival, out mean, out cv2))
            {
                error = $"Invalid {kind.ToLowerInvariant()} parameters.";
                return false;
            }

            return true;
        }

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
                case 0: // Mean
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
                    double variance = Math.Pow(val2 - val1, 2) / 12.0;
                    cv2 = variance / (mean * mean);
                    break;

                case 6: // Poisson process rate
                    if (val1 <= 0) return false;
                    mean = 1.0 / val1;
                    cv2 = 1;
                    break;

                default:
                    return false;
            }

            return double.IsFinite(mean) && double.IsFinite(cv2) && mean > 0 && cv2 >= 0;
        }

        private static bool TryRead(string input, out double value)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                value = 0;
                return false;
            }

            return (double.TryParse(input, NumberStyles.Float, CultureInfo.CurrentCulture, out value) ||
                    double.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) &&
                   double.IsFinite(value);
        }

        private void ShowError(string message)
        {
            ErrorMessage = message;
            Rho = P0 = Lq = Ls = Wq = Ws = "—";
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
