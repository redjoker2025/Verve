using System;
using System.Windows;
using Dorso.Core;
using Microsoft.Extensions.Logging;

namespace Dorso
{
    public partial class App : System.Windows.Application
    {
        public static ILoggerFactory? LoggerFactory { get; private set; }
        public static ILogger Logger { get; private set; } = null!;
        public static MainWindow? MainWindowInstance { get; private set; }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // 添加全局异常处理
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
            DispatcherUnhandledException += App_DispatcherUnhandledException;
            TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;

            InitializeLogging();
            
            try
            {
                Logger.LogInformation("Application starting...");

                MainWindowInstance = new MainWindow();
                MainWindowInstance.Show();

                ShutdownMode = ShutdownMode.OnExplicitShutdown;

                Logger.LogInformation("Application started successfully");
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Fatal error during startup");
                
                MessageBox.Show(
                    $"应用启动失败:\n\n{ex.Message}\n\n请检查日志获取详细信息。",
                    "Dorso - 启动错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
                
                Shutdown();
            }
        }

        private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            Logger.LogError((Exception)e.ExceptionObject, "Unhandled domain exception");
        }

        private void App_DispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
        {
            Logger.LogError(e.Exception, "Unhandled dispatcher exception");
            e.Handled = true;
        }

        private void TaskScheduler_UnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            Logger.LogError(e.Exception, "Unobserved task exception");
            e.SetObserved();
        }

        private void InitializeLogging()
        {
            LoggerFactory = Microsoft.Extensions.Logging.LoggerFactory.Create(builder =>
            {
                builder.AddConsole();
                builder.AddDebug();
                builder.SetMinimumLevel(LogLevel.Information);
            });

            Logger = LoggerFactory.CreateLogger("Dorso");
        }

        protected override void OnExit(ExitEventArgs e)
        {
            Logger.LogInformation("Application exiting...");
            MainWindowInstance?.Cleanup();
            base.OnExit(e);
        }
    }
}
