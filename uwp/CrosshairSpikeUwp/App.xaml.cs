using System;
using Microsoft.Gaming.XboxGameBar;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace CrosshairSpikeUwp
{
    sealed partial class App : Application
    {
        private XboxGameBarWidget _widget;

        public App()
        {
            SpikeLog.Write("App ctor start");
            InitializeComponent();
            SpikeLog.Write("App ctor InitializeComponent done");
            Suspending += OnSuspending;
            UnhandledException += delegate (object sender, Windows.UI.Xaml.UnhandledExceptionEventArgs e)
            {
                SpikeLog.Write("UNHANDLED " + e.Exception);
            };
            SpikeLog.Write("App ctor");
        }

        protected override void OnActivated(IActivatedEventArgs args)
        {
            try
            {
                SpikeLog.Write("OnActivated kind=" + args.Kind);
                XboxGameBarWidgetActivatedEventArgs widgetArgs = null;
                string uriText = "";
                if (args.Kind == ActivationKind.Protocol)
                {
                    var protocolArgs = args as IProtocolActivatedEventArgs;
                    if (protocolArgs != null && string.Equals(protocolArgs.Uri.Scheme, "ms-gamebarwidget", StringComparison.OrdinalIgnoreCase))
                    {
                        uriText = protocolArgs.Uri.ToString();
                        widgetArgs = args as XboxGameBarWidgetActivatedEventArgs;
                    }
                }

                if (widgetArgs == null)
                {
                    SpikeLog.Write("OnActivated: not a Game Bar widget activation");
                    return;
                }

                SpikeLog.Write("Widget activation launch=" + widgetArgs.IsLaunchActivation + " uri=" + uriText);

                if (widgetArgs.IsLaunchActivation)
                {
                    var rootFrame = new Frame();
                    rootFrame.NavigationFailed += OnNavigationFailed;
                    Window.Current.Content = rootFrame;

                    _widget = new XboxGameBarWidget(widgetArgs, Window.Current.CoreWindow, rootFrame);
                    SpikeLog.Write("XboxGameBarWidget created; extId=" + _widget.AppExtensionId + " bounds=" + _widget.WindowBounds);
                    rootFrame.Navigate(typeof(DesignerPage), _widget);
                    Window.Current.Closed += OnWindowClosed;
                    Window.Current.Activate();
                    SpikeLog.Write("Window activated; rootFrame content=" + (rootFrame.Content == null ? "null" : rootFrame.Content.GetType().Name));
                }
            }
            catch (Exception ex)
            {
                SpikeLog.Write("OnActivated EXCEPTION " + ex);
            }
        }

        private void OnWindowClosed(object sender, Windows.UI.Core.CoreWindowEventArgs e)
        {
            SpikeLog.Write("Window Closed");
            _widget = null;
            Window.Current.Closed -= OnWindowClosed;
        }

        protected override void OnLaunched(LaunchActivatedEventArgs e)
        {
            SpikeLog.Write("OnLaunched");
            try
            {
                Windows.UI.ViewManagement.ApplicationView view = Windows.UI.ViewManagement.ApplicationView.GetForCurrentView();
                view.SetPreferredMinSize(new Size(920, 720));
                Windows.UI.ViewManagement.ApplicationView.PreferredLaunchViewSize = new Size(960, 760);
                Windows.UI.ViewManagement.ApplicationView.PreferredLaunchWindowingMode = Windows.UI.ViewManagement.ApplicationViewWindowingMode.PreferredLaunchViewSize;
            }
            catch (Exception ex)
            {
                SpikeLog.Write("preferred size failed: " + ex.Message);
            }
            Frame rootFrame = Window.Current.Content as Frame;
            if (rootFrame == null)
            {
                rootFrame = new Frame();
                rootFrame.NavigationFailed += OnNavigationFailed;
                Window.Current.Content = rootFrame;
            }
            if (e.PrelaunchActivated == false && rootFrame.Content == null)
            {
                // Normal launch (outside Game Bar) is only used to inspect the designer UI.
                // Game Bar activation goes through OnActivated above.
                rootFrame.Navigate(typeof(DesignerPage), null);
            }
            Window.Current.Activate();
        }

        private void OnNavigationFailed(object sender, NavigationFailedEventArgs e)
        {
            SpikeLog.Write("NavigationFailed " + e.SourcePageType);
        }

        private void OnSuspending(object sender, SuspendingEventArgs e)
        {
            var deferral = e.SuspendingOperation.GetDeferral();
            SpikeLog.Write("Suspending");
            _widget = null;
            deferral.Complete();
        }
    }
}
