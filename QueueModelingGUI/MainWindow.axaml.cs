using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using QueueModelingGUI.ViewModels;

namespace QueueModelingGUI
{
    public partial class MainWindow : Window
    {
        private static readonly IBrush ActiveNavBackground = SolidColorBrush.Parse("#1E293B");
        private static readonly IBrush ActiveNavBorder = SolidColorBrush.Parse("#F97316");
        private static readonly IBrush TransparentBrush = Brushes.Transparent;

        public MainWindow()
        {
            InitializeComponent();
            UpdateSidebarNavHighlight(0);
        }

        private void CalculateButton_Click(
            object? sender,
            RoutedEventArgs e)
        {
            if (DataContext is MainWindowViewModel viewModel)
            {
                viewModel.Calculate();
            }
        }

        private void StartButton_Click(
            object? sender,
            RoutedEventArgs e)
        {
            if (DataContext is MainWindowViewModel viewModel)
            {
                viewModel.StartSimulation();
            }
        }

        private void PauseButton_Click(
            object? sender,
            RoutedEventArgs e)
        {
            if (DataContext is MainWindowViewModel viewModel)
            {
                viewModel.PauseSimulation();
            }
        }

        private void ResumeButton_Click(
            object? sender,
            RoutedEventArgs e)
        {
            if (DataContext is MainWindowViewModel viewModel)
            {
                viewModel.ResumeSimulation();
            }
        }

        private void ResetButton_Click(
            object? sender,
            RoutedEventArgs e)
        {
            if (DataContext is MainWindowViewModel viewModel)
            {
                viewModel.ResetSimulation();
            }
        }

        private void RestoreDefaultsButton_Click(
            object? sender,
            RoutedEventArgs e)
        {
            if (DataContext is MainWindowViewModel viewModel)
            {
                viewModel.RestoreDefaultConfiguration();
            }
        }

        private void DismissErrorButton_Click(
            object? sender,
            RoutedEventArgs e)
        {
            if (DataContext is MainWindowViewModel viewModel)
            {
                viewModel.ErrorMessage = "";
            }
        }

        private void ClearCustomerSearchButton_Click(
            object? sender,
            RoutedEventArgs e)
        {
            if (DataContext is MainWindowViewModel viewModel)
            {
                viewModel.CustomerSearchText = "";
                viewModel.SelectedCustomerFilterIndex = 0;
            }
        }

        private void NavDashboardButton_Click(
            object? sender,
            RoutedEventArgs e)
        {
            SelectNavigationTab(0);
        }

        private void NavCustomersButton_Click(
            object? sender,
            RoutedEventArgs e)
        {
            SelectNavigationTab(1);
        }

        private void NavAnalyticsButton_Click(
            object? sender,
            RoutedEventArgs e)
        {
            SelectNavigationTab(2);
        }

        private void MainTabs_SelectionChanged(
            object? sender,
            SelectionChangedEventArgs e)
        {
            if (MainTabs != null)
            {
                UpdateSidebarNavHighlight(MainTabs.SelectedIndex);
            }
        }

        private void SelectNavigationTab(int index)
        {
            if (MainTabs != null)
            {
                MainTabs.SelectedIndex = index;
            }
            UpdateSidebarNavHighlight(index);
        }

        private void UpdateSidebarNavHighlight(int activeIndex)
        {
            if (NavDashboardButton == null || NavCustomersButton == null || NavAnalyticsButton == null)
                return;

            NavDashboardButton.Background = activeIndex == 0 ? ActiveNavBackground : TransparentBrush;
            NavDashboardButton.BorderBrush = activeIndex == 0 ? ActiveNavBorder : TransparentBrush;

            NavCustomersButton.Background = activeIndex == 1 ? ActiveNavBackground : TransparentBrush;
            NavCustomersButton.BorderBrush = activeIndex == 1 ? ActiveNavBorder : TransparentBrush;

            NavAnalyticsButton.Background = activeIndex == 2 ? ActiveNavBackground : TransparentBrush;
            NavAnalyticsButton.BorderBrush = activeIndex == 2 ? ActiveNavBorder : TransparentBrush;
        }
    }
}
