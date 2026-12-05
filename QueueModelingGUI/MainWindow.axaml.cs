
using Avalonia.Controls;
using Avalonia.Interactivity;
using QueueModelingGUI.ViewModels;

namespace QueueModelingGUI
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
        }

        private void CalculateButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (DataContext is MainWindowViewModel viewModel)
            {
                viewModel.Calculate();
            }
        }
    }
}
