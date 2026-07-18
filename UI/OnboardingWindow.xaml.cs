using System;
using System.Windows;

namespace Dorso.UI
{
    public partial class OnboardingWindow : Window
    {
        public event Action? OnComplete;

        public OnboardingWindow()
        {
            InitializeComponent();
        }

        private void Start_Click(object sender, RoutedEventArgs e)
        {
            OnComplete?.Invoke();
            DialogResult = true;
            Close();
        }
    }
}
