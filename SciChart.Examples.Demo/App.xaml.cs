// *************************************************************************************
// SCICHART® Copyright SciChart Ltd. 2011-2026. All rights reserved.
//
// Web:     http://www.scichart.com
// Support: support@scichart.com
// Sales:   sales@scichart.com
//
// App.xaml.cs is part of the SCICHART® Examples. Permission is hereby granted
// to modify, create derivative works, distribute and publish any part of this source
// code whether for commercial, private or personal use.
//
// The SCICHART® examples are distributed in the hope that they will be useful, but
// without any warranty. It is provided "AS IS" without warranty of any kind, either
// expressed or implied.
// *************************************************************************************
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using log4net;
using log4net.Appender;
using log4net.Layout;
using log4net.Repository.Hierarchy;
using SciChart.Charting;
using SciChart.Charting.Visuals.RenderableSeries.Animations;
using SciChart.Examples.Demo.Helpers;
using SciChart.Examples.Demo.Helpers.UsageTracking;
using SciChart.Examples.ExternalDependencies.Common;
using SciChart.Examples.ExternalDependencies.Controls.ExceptionView;
using SciChart.UI.Bootstrap;
using SciChart.UI.Bootstrap.Utility;
using SciChart.UI.Reactive.Traits;
using Unity;

#if !XPF
using SciChart.Examples.Demo.Controls.BusyIndicator;
#endif

namespace SciChart.Examples.Demo
{
    public partial class App : Application
    {
        private static ILogFacade _log;
        private Bootstrapper _bootstrapper;

        private const string DevMode = "/DEVMODE";
        private const string TestMode = "/UIAUTOMATIONTESTMODE";
        private const int SplashDelay = 3000;

        public App()
        {
            DispatcherUnhandledException += OnDispatcherUnhandledException;

#if SCICHART_DEVTOOLS
            // Dev tools only: the runtime licence key passed by the Demo Launcher, when it runs the Demo with a package
            DevTools.SciChartBuildInfo.ApplyRuntimeKey();
#endif
            InitializeResources();
        }

        public static ILogFacade Log
        {
            get
            {
                if (_log == null)
                {
                    if (UIAutomationTestMode)
                    {
                        _log = new ConsoleLogger();
                    }
                    else
                    {
                        // XmlConfigurator.Configure is internally invoked  
                        _log = LogManagerFacade.GetLogger(typeof(App));
                        
                        // 1. Define the pattern layout
                        var patternLayout = new PatternLayout
                        {
                            ConversionPattern = "%date %-5level %logger - %message%newline"
                        };
                        patternLayout.ActivateOptions();

                        // 2. Configure the rolling file appender
                        // Windows: C:\Users\<USERNAME>\AppData\Local
                        // Linux and MacOS: ~/.local/share (create if doesn't exist)
                        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create);
                    	var logFile = Path.Combine(appData, "SciChart", "SciChart.Examples.Demo.log");

                        var rollingFileAppender = new RollingFileAppender
                        {
                            Name = "RollingFileAppender",
                            File = logFile,
                            AppendToFile = true,
                            RollingStyle = RollingFileAppender.RollingMode.Size,
                            MaxSizeRollBackups = 10,
                            MaximumFileSize = "5MB",
                            StaticLogFileName = true,
                            Layout = patternLayout
                        };
                        
                        // 3. Activate the appender's options
                        rollingFileAppender.ActivateOptions();
                        
                        // 4. Attach the appender to the root logger hierarchy
                        var hierarchy = (Hierarchy)LogManager.GetRepository();
                        hierarchy.Root.AddAppender(rollingFileAppender);
                        
                        // 5. Update logging level threshold and state
                        hierarchy.Root.Level = log4net.Core.Level.All;
                        hierarchy.Configured = true;       
                    }
                }
                return _log;
            }
        }

        /// <summary>
        /// UIAutomationTestMode is enabled when /uiautomationTestMode is passed as command argument, and enables as fast as possible startup without animations, delays or unnecessary services. Used by UIAutomationTests
        /// </summary>
        public static bool UIAutomationTestMode { get; private set; }

        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
#if !XPF
            // The indicator is topmost, so it has to go before the modal exception dialog is shown
            BusyIndicatorService.Instance.HideImmediately();
#endif
            Log.Error("An unhandled exception occurred. Showing view to user...", e.Exception);

            var mainWindowViewModel = ServiceLocator.Container?.Resolve<IMainWindowViewModel>();
            var exampleName = mainWindowViewModel?.SelectedExample?.Title ?? "No Example";
            var message = $"Selected Example: {exampleName}";

            var exceptionView = new ExceptionView(e.Exception, message)
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };

            exceptionView.ShowDialog();

            e.Handled = true;
        }

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            if (e.Args.Contains(DevMode, StringComparer.InvariantCultureIgnoreCase))
            {
                DeveloperModManager.Manage.IsDeveloperMode = true;
            }

            if (e.Args.Contains(TestMode, StringComparer.InvariantCultureIgnoreCase))
            {
                // Used in automation testing, disable animations and delays in transitions
                UIAutomationTestMode = true;
                SeriesAnimationBase.GlobalEnableAnimations = false;
            }

#if SCICHART_DEVTOOLS && XPF
            // Dev tools only. The benchmark is XPF only.
            // Render backend + present mode from the command line, applied BEFORE the engine starts
            // so they take effect for the whole session (manual verification). Examples:
            //   --backend=d3d11|d3d12|vulkan|opengl|metal   --present=readback|zerocopy
            // Drives both 2D and 3D. (The benchmark path applies these too via Run.)
            SciChart.Examples.Demo.DevTools.Benchmark.DemoBenchmark.ApplyRenderConfigFromArgs(e.Args);

            // Headless performance benchmark (--benchmark / /benchmark, or env SC_BENCH=1): host an
            // example, record, write CSV, exit.
            if (SciChart.Examples.Demo.DevTools.Benchmark.DemoBenchmark.IsEnabled(e.Args))
            {
                SciChart.Examples.Demo.DevTools.Benchmark.DemoBenchmark.Run(e.Args);
                return;
            }
#endif

#if !XPF
            // Started up front so the indicator is warm before the user can select an example. Disabled under UI
            // automation, where an extra topmost window would interfere with the tests. Excluded under XPF:
            // the indicator runs a Window on a second Dispatcher thread, which Avalonia's single UI thread
            // cannot support (SystemColors resolves through the Avalonia dispatcher and throws off-thread).
            BusyIndicatorService.Instance.IsEnabled = !UIAutomationTestMode;
            BusyIndicatorService.Instance.Initialize();
#endif
            try
            {
                Thread.CurrentThread.Name = "UI Thread";

                Log.Debug("--------------------------------------------------------------");
                Log.DebugFormat("SciChart.Examples.Demo: Session Started {0:dd MMM yyyy HH:mm:ss}", DateTime.Now);
                Log.Debug("--------------------------------------------------------------");

                var assembliesToSearch = new[]
                {
                    typeof(MainWindowViewModel).Assembly,
                    typeof(AbtBootstrapper).Assembly, // SciChart.UI.Bootstrap
                    typeof(IViewModelTrait).Assembly, // SciChart.UI.Reactive 
                };

                var assemblyDiscovery = new ExplicitAssemblyDiscovery(assembliesToSearch);
                var typeDiscoveryService = new AttributedTypeDiscoveryService(assemblyDiscovery);

                _bootstrapper = new Bootstrapper(ServiceLocator.Container, typeDiscoveryService);

                var initTask = _bootstrapper.InitializeAsync();
                var splashTask = Task.Delay(SplashDelay);
#if !XPF
                MainWindow = new MainWindow();
#else
                MainWindow = new MainWindowXpf();
#endif
#if SCICHART_DEVTOOLS
                // Dev tools only: --testsuite-only opens the Test Suite without showing the Demo window
                var isTestSuiteOnly = DevTools.TestSuite.TestSuiteLauncher.IsOnlyRequested(e.Args);
#else
                const bool isTestSuiteOnly = false;
#endif
                if (!isTestSuiteOnly)
                {
                    MainWindow.Show();
                }

                await Task.WhenAll(initTask, splashTask);

                if (UIAutomationTestMode)
                {
                    VisualXcceleratorEngine.EnableForceWaitForGPU = true;
                }
                else
                {
                    // Do this on background thread
                    _ = Task.Run(() =>
                    {
                        // Syncing usages 
                        var syncHelper = ServiceLocator.Container.Resolve<ISyncUsageHelper>();
                        syncHelper.LoadFromIsolatedStorage();

                        // Try sync with service
                        syncHelper.GetRatingsFromServer();
                        syncHelper.SendUsagesToServer();
                        syncHelper.SetUsageOnExamples();
                    });
                }

                _bootstrapper.OnInitComplete();

#if SCICHART_DEVTOOLS
                // Dev tools only: tells a SciChart package (run by the Demo Launcher) from the source build
                DevTools.SciChartBuildInfo.ShowVersionInTitle(MainWindow);

                // Dev tools only: --testsuite opens the Test Suite, once the services its view models use are registered
                if (DevTools.TestSuite.TestSuiteLauncher.IsRequested(e.Args))
                {
                    DevTools.TestSuite.TestSuiteLauncher.Show(shutdownOnClose: isTestSuiteOnly);
                }
#endif
            }
            catch (Exception ex)
            {
                Log.Error("Exception:\n\n{0}", ex);

                MessageBox.Show(ex.Message, "Unhandled Exception");
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            base.OnExit(e);
#if !XPF
            try
            {
                BusyIndicatorService.Instance.Shutdown();
            }
            catch (Exception ex)
            {
                Log.Error("Failed to shut down the busy indicator", ex);
            }
#endif
            if (!UIAutomationTestMode)
            {
                var usageCalc = ServiceLocator.Container.Resolve<IUsageCalculator>();

                usageCalc.UpdateUsage(null);

                var syncHelper = ServiceLocator.Container.Resolve<ISyncUsageHelper>();

                // Consider doing this a bit more often.
                // And not on close as it generates server errors.
                // syncHelper.SendUsagesToServer();
                syncHelper.WriteToIsolatedStorage();
            }
        }

        private static void InitializeResources()
        {
            Current.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri($"{AppConstants.ExamplesComponentPath}Themes/Navy.xaml", UriKind.RelativeOrAbsolute)
            });

            Current.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri($"{AppConstants.ExternalComponentPath}Themes/Navy.xaml", UriKind.RelativeOrAbsolute)
            });

            Current.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri($"{AppConstants.ExternalComponentPath}Resources/Styles/Controls.xaml", UriKind.RelativeOrAbsolute)
            });

            Current.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri($"{AppConstants.DemoComponentPath}Themes/Navy.xaml", UriKind.RelativeOrAbsolute)
            });

            Current.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri($"{AppConstants.DemoComponentPath}Resources/Styles/Controls.xaml", UriKind.RelativeOrAbsolute)
            });

#if XPF
            // SC-9855: Avalonia XPF 1.6.6 renders FontWeight="SemiBold" incorrectly on Linux/MacOS.
            // We reset HeadingFontWeight to Normal for XPF build
            Current.Resources["HeadingFontWeight"] = FontWeights.Normal;
#endif
        } 
    }
}