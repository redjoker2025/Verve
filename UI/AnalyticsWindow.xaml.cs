using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Microsoft.Extensions.Logging;

namespace Dorso.UI
{
    public partial class AnalyticsWindow : Window
    {
        public AnalyticsWindow()
        {
            InitializeComponent();
            LoadSampleData();
        }

        private ILogger Logger => App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");

        private void LoadSampleData()
        {
            try
            {
                // In a real implementation, this would load from actual analytics data
                // For now, we'll show sample/demo data
                
                TodaySlouchCountText.Text = "12";
                TodayPostureScoreText.Text = "78%";
                
                WeekSlouchCountText.Text = "67";
                WeekTrendText.Text = "-15%";
                
                StreakDaysText.Text = "5";
                BestStreakText.Text = "Best: 12 days";

                var activities = new List<ActivityItem>
                {
                    new ActivityItem { Icon = "⚠️", Message = "Slouching detected", TimeAgo = "2 minutes ago", Score = "65%", ScoreColor = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 87, 34)) },
                    new ActivityItem { Icon = "✓", Message = "Good posture maintained", TimeAgo = "15 minutes ago", Score = "92%", ScoreColor = new SolidColorBrush(System.Windows.Media.Color.FromRgb(76, 175, 80)) },
                    new ActivityItem { Icon = "⚠️", Message = "Extended slouching period", TimeAgo = "32 minutes ago", Score = "58%", ScoreColor = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 87, 34)) },
                    new ActivityItem { Icon = "✓", Message = "Posture correction made", TimeAgo = "45 minutes ago", Score = "85%", ScoreColor = new SolidColorBrush(System.Windows.Media.Color.FromRgb(76, 175, 80)) },
                    new ActivityItem { Icon = "⚠️", Message = "Multiple slouch warnings", TimeAgo = "1 hour ago", Score = "71%", ScoreColor = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 152, 0)) },
                    new ActivityItem { Icon = "🎯", Message = "Personal best - 2 hours straight!", TimeAgo = "2 hours ago", Score = "98%", ScoreColor = new SolidColorBrush(System.Windows.Media.Color.FromRgb(33, 150, 243)) },
                    new ActivityItem { Icon = "✓", Message = "Good posture session", TimeAgo = "3 hours ago", Score = "88%", ScoreColor = new SolidColorBrush(System.Windows.Media.Color.FromRgb(76, 175, 80)) },
                };

                ActivityList.ItemsSource = activities;
            }
            catch (Exception ex)
            {
                App.Logger?.LogError(ex, "Error loading analytics data");
            }
        }
    }

    public class ActivityItem
    {
        public string Icon { get; set; } = "";
        public string Message { get; set; } = "";
        public string TimeAgo { get; set; } = "";
        public string Score { get; set; } = "";
        public System.Windows.Media.Brush ScoreColor { get; set; } = System.Windows.Media.Brushes.Gray;
    }
}
