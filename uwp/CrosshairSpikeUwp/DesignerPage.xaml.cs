using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Gaming.XboxGameBar;
using Microsoft.Gaming.XboxGameBar.Input;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;
using Windows.UI;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Navigation;
using Windows.System;

namespace CrosshairSpikeUwp
{
    public sealed partial class DesignerPage : Page
    {
        private static readonly string[] ShapeNames = { "方块", "圆形", "爱心", "三角", "菱形", "五角星" };

        private static readonly Color[] SwatchColors =
        {
            Color.FromArgb(255, 255, 255, 255), Color.FromArgb(255, 0, 0, 0),
            Color.FromArgb(255, 255, 0, 0), Color.FromArgb(255, 0, 255, 0),
            Color.FromArgb(255, 0, 255, 209), Color.FromArgb(255, 0, 128, 255),
            Color.FromArgb(255, 255, 255, 0), Color.FromArgb(255, 255, 140, 0),
            Color.FromArgb(255, 255, 105, 180), Color.FromArgb(255, 180, 80, 255),
            Color.FromArgb(255, 90, 255, 90), Color.FromArgb(255, 60, 255, 140),
            Color.FromArgb(255, 160, 160, 160), Color.FromArgb(255, 80, 80, 80),
            Color.FromArgb(255, 255, 255, 255), Color.FromArgb(255, 0, 0, 0),
            Color.FromArgb(255, 200, 40, 40), Color.FromArgb(255, 40, 200, 40),
            Color.FromArgb(255, 0, 180, 220), Color.FromArgb(255, 40, 80, 255),
            Color.FromArgb(255, 220, 220, 60), Color.FromArgb(255, 255, 100, 40),
            Color.FromArgb(255, 220, 70, 180), Color.FromArgb(255, 255, 255, 255)
        };

        private readonly CrosshairSettings _cfg;
        private readonly DispatcherTimer _saveTimer;
        private readonly DispatcherTimer _sharpTimer;

        private XboxGameBarWidget _widget;
        private XboxGameBarHotkeyWatcher _hotkeyWatcher;
        private XboxGameBarAppTargetTracker _targetTracker;
        private bool _initialized;
        private bool _isActive;
        private bool _suppress;
        private bool _overlayMode;
        private bool _wasInOverlayMode;
        private bool _hotkeyHidden;
        private double _normalizedRequestedOpacity = 1.0;

        private BitmapImage _customImage;
        private int _customImageWidth;
        private int _customImageHeight;
        private BitmapImage _sharpImage;
        private IRandomAccessStream _sharpStream;
        private int _sharpVersion;

        private int _colorEditWhich;

        public DesignerPage()
        {
            InitializeComponent();

            _cfg = CrosshairSettings.Load();

            _saveTimer = new DispatcherTimer();
            _saveTimer.Interval = TimeSpan.FromMilliseconds(250);
            _saveTimer.Tick += delegate { _saveTimer.Stop(); _cfg.Save(); };
            _sharpTimer = new DispatcherTimer();
            _sharpTimer.Interval = TimeSpan.FromMilliseconds(160);
            _sharpTimer.Tick += async delegate { _sharpTimer.Stop(); await BuildSharpImageAsync(); };
            Unloaded += delegate { SaveNow(); };

            PresetBox.ItemsSource = CrosshairPresets.Names;
            ShapeBox.ItemsSource = ShapeNames;
            BuildSwatches();

            _initialized = true;
            _suppress = true;
            try
            {
                if (PresetBox.Items.Count > 0) PresetBox.SelectedIndex = 0;
                ShapeBox.SelectedIndex = 0;
            }
            finally
            {
                _suppress = false;
            }

            LoadDesignerControlsFromStyle();
            LoadSettingsControlsFromConfig();
            SetActiveTab(true);
            UpdateAllVisuals();
            SpikeLog.Write("DesignerPage ctor");
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            _widget = e.Parameter as XboxGameBarWidget;
            _isActive = true;
            SpikeLog.Write("OnNavigatedTo widget=" + (_widget != null));
            if (_widget != null)
            {
                _widget.GameBarDisplayModeChanged += OnWidgetStateChanged;
                _widget.ClickThroughEnabledChanged += OnWidgetStateChanged;
                _widget.RequestedOpacityChanged += OnWidgetStateChanged;
                _widget.VisibleChanged += OnWidgetStateChanged;
                _widget.WindowStateChanged += OnWidgetStateChanged;
                _widget.PinnedChanged += OnWidgetStateChanged;
                _widget.WindowBoundsChanged += OnWidgetStateChanged;

                try
                {
                    _hotkeyWatcher = XboxGameBarHotkeyWatcher.CreateWatcher(_widget,
                        new VirtualKey[] { VirtualKey.Control, VirtualKey.Menu, VirtualKey.X });
                    _hotkeyWatcher.HotkeySetStateChanged += OnHotkeySetStateChanged;
                    _hotkeyWatcher.Start();
                    SpikeLog.Write("Hotkey watcher started");
                }
                catch (Exception ex)
                {
                    SpikeLog.Write("Hotkey watcher init error " + ex.Message);
                    _hotkeyWatcher = null;
                }

                try
                {
                    _targetTracker = new XboxGameBarAppTargetTracker(_widget);
                    _targetTracker.TargetChanged += OnAppTargetChanged;
                    SpikeLog.Write("AppTargetTracker started");
                }
                catch (Exception ex)
                {
                    SpikeLog.Write("AppTargetTracker init error " + ex.Message);
                    _targetTracker = null;
                }
            }
            ApplyWidgetState();
            UpdateAllVisuals();
            InitializeImageAsync();
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            _isActive = false;
            SaveNow();
            if (_widget != null)
            {
                try
                {
                    if (_hotkeyWatcher != null)
                    {
                        _hotkeyWatcher.HotkeySetStateChanged -= OnHotkeySetStateChanged;
                        _hotkeyWatcher.Stop();
                    }
                    if (_targetTracker != null)
                    {
                        _targetTracker.TargetChanged -= OnAppTargetChanged;
                    }
                }
                catch (Exception ex)
                {
                    SpikeLog.Write("Watcher cleanup error " + ex.Message);
                }
                _hotkeyWatcher = null;
                _targetTracker = null;
                _widget.GameBarDisplayModeChanged -= OnWidgetStateChanged;
                _widget.ClickThroughEnabledChanged -= OnWidgetStateChanged;
                _widget.RequestedOpacityChanged -= OnWidgetStateChanged;
                _widget.VisibleChanged -= OnWidgetStateChanged;
                _widget.WindowStateChanged -= OnWidgetStateChanged;
                _widget.PinnedChanged -= OnWidgetStateChanged;
                _widget.WindowBoundsChanged -= OnWidgetStateChanged;
            }
            SpikeLog.Write("OnNavigatedFrom");
            base.OnNavigatedFrom(e);
        }

        private void OnWidgetStateChanged(XboxGameBarWidget sender, object args)
        {
            QueueStateUpdate();
        }

        private void OnHotkeySetStateChanged(XboxGameBarHotkeyWatcher sender, HotkeySetStateChangedArgs args)
        {
            if (!args.HotkeySetDown) return;
            QueueHotkeyToggle();
        }

        private void OnAppTargetChanged(XboxGameBarAppTargetTracker sender, object args)
        {
            QueueStateUpdate();
        }

        private async void QueueHotkeyToggle()
        {
            try
            {
                await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, delegate
                {
                    if (!_isActive) return;
                    _hotkeyHidden = !_hotkeyHidden;
                    SpikeLog.Write("Hotkey Ctrl+Alt+X hidden=" + _hotkeyHidden);
                    UpdatePinnedVisibility();
                });
            }
            catch (Exception ex)
            {
                SpikeLog.Write("QueueHotkeyToggle error " + ex.Message);
            }
        }

        private bool GetTargetFullscreen()
        {
            try
            {
                if (_targetTracker == null) return false;
                XboxGameBarAppTarget target = _targetTracker.GetTarget();
                return target != null && target.IsFullscreen;
            }
            catch (Exception ex)
            {
                SpikeLog.Write("GetTarget error " + ex.Message);
                return false;
            }
        }

        private void UpdatePinnedVisibility()
        {
            bool visible = _overlayMode && !_hotkeyHidden;
            if (visible && _cfg.OnlyWhenFullscreen) visible = GetTargetFullscreen();
            PinnedRoot.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void QueueStateUpdate()
        {
            try
            {
                await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, delegate
                {
                    if (_isActive) ApplyWidgetState();
                });
            }
            catch (Exception ex)
            {
                SpikeLog.Write("QueueStateUpdate error " + ex.Message);
            }
        }

        private void ApplyWidgetState()
        {
            if (_widget == null || !_isActive) return;

            try
            {
                XboxGameBarDisplayMode mode = _widget.GameBarDisplayMode;
                bool pinned = _widget.Pinned;
                bool clickThrough = _widget.ClickThroughEnabled;
                double requestedOpacity = _widget.RequestedOpacity;
                bool visible = _widget.Visible;
                Rect bounds = _widget.WindowBounds;
                bool overlayMode = pinned && mode == XboxGameBarDisplayMode.PinnedOnly;

                double normalizedOpacity = requestedOpacity > 1.0 ? requestedOpacity / 100.0 : requestedOpacity;
                if (normalizedOpacity < 0.0) normalizedOpacity = 0.0;
                if (normalizedOpacity > 1.0) normalizedOpacity = 1.0;
                _normalizedRequestedOpacity = normalizedOpacity;
                _overlayMode = overlayMode;

                DesignerPanel.Visibility = overlayMode ? Visibility.Collapsed : Visibility.Visible;
                UpdatePinnedVisibility();

                SpikeLog.Write("STATE mode=" + mode + " pinned=" + pinned + " clickThrough=" + clickThrough
                    + " requestedOpacity=" + requestedOpacity + " visible=" + visible
                    + " bounds=" + bounds + " overlay=" + overlayMode);

                if (overlayMode && !_wasInOverlayMode)
                {
                    _wasInOverlayMode = true;
                    CenterPinnedAsync();
                }
                else if (!overlayMode)
                {
                    _wasInOverlayMode = false;
                }

                UpdateAllVisuals();
            }
            catch (Exception ex)
            {
                SpikeLog.Write("ApplyWidgetState EXCEPTION " + ex);
            }
        }

        private async void CenterPinnedAsync()
        {
            try
            {
                SpikeLog.Write("CenterWindowAsync begin");
                await _widget.CenterWindowAsync();
                SpikeLog.Write("CenterWindowAsync complete bounds=" + _widget.WindowBounds);
            }
            catch (Exception ex)
            {
                SpikeLog.Write("CenterWindowAsync error " + ex.Message);
            }
        }

        private void OnRootSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (_initialized) UpdateAllVisuals();
        }

        // ── 页签 ─────────────────────────────────────────────────────

        private void OnDesignerTabClick(object sender, RoutedEventArgs e)
        {
            SetActiveTab(true);
        }

        private void OnSettingsTabClick(object sender, RoutedEventArgs e)
        {
            SetActiveTab(false);
        }

        private void SetActiveTab(bool designer)
        {
            DesignerScroll.Visibility = designer ? Visibility.Visible : Visibility.Collapsed;
            SettingsScroll.Visibility = designer ? Visibility.Collapsed : Visibility.Visible;

            SolidColorBrush activeBg = new SolidColorBrush(Color.FromArgb(255, 76, 194, 255));
            SolidColorBrush activeFg = new SolidColorBrush(Color.FromArgb(255, 16, 16, 16));
            SolidColorBrush inactiveBg = new SolidColorBrush(Color.FromArgb(255, 46, 46, 46));
            SolidColorBrush inactiveFg = new SolidColorBrush(Color.FromArgb(255, 225, 225, 225));

            DesignerTabButton.Background = designer ? activeBg : inactiveBg;
            DesignerTabButton.Foreground = designer ? activeFg : inactiveFg;
            SettingsTabButton.Background = designer ? inactiveBg : activeBg;
            SettingsTabButton.Foreground = designer ? inactiveFg : activeFg;
        }

        // ── 设置页 ───────────────────────────────────────────────────

        private void LoadSettingsControlsFromConfig()
        {
            bool old = _suppress;
            _suppress = true;
            try
            {
                ImageSizeSlider.Value = Clamp(_cfg.TargetSize, 8, 512);
                OverallOpacitySlider.Value = Clamp(_cfg.Opacity, 0, 100);
                OffsetXSlider.Value = Clamp(_cfg.OffsetX, -1000, 1000);
                OffsetYSlider.Value = Clamp(_cfg.OffsetY, -1000, 1000);
                PixelSharpToggle.IsOn = _cfg.PixelSharp;
                FullscreenOnlyToggle.IsOn = _cfg.OnlyWhenFullscreen;
                _cfg.OffsetX = Clamp(_cfg.OffsetX, -300, 300);
                _cfg.OffsetY = Clamp(_cfg.OffsetY, -260, 260);
                OffsetXSlider.Value = _cfg.OffsetX;
                OffsetYSlider.Value = _cfg.OffsetY;
            }
            finally
            {
                _suppress = old;
            }
        }

        private void OnSettingsSliderChanged(object sender, RangeBaseValueChangedEventArgs e)
        {
            if (!_initialized || _suppress) return;
            _cfg.TargetSize = (int)Math.Round(ImageSizeSlider.Value);
            _cfg.Opacity = (int)Math.Round(OverallOpacitySlider.Value);
            _cfg.OffsetX = (int)Math.Round(OffsetXSlider.Value);
            _cfg.OffsetY = (int)Math.Round(OffsetYSlider.Value);
            ScheduleSharpRebuild();
            UpdateAllVisuals();
            ScheduleSave();
        }

        private void OnSettingsToggled(object sender, RoutedEventArgs e)
        {
            if (!_initialized || _suppress) return;
            _cfg.PixelSharp = PixelSharpToggle.IsOn;
            _cfg.OnlyWhenFullscreen = FullscreenOnlyToggle.IsOn;
            if (!_cfg.PixelSharp) _sharpImage = null;
            ScheduleSharpRebuild();
            UpdateAllVisuals();
            ScheduleSave();
            if (_widget != null && _isActive) ApplyWidgetState();
        }

        private void OnCenterClick(object sender, RoutedEventArgs e)
        {
            bool old = _suppress;
            _suppress = true;
            try
            {
                OffsetXSlider.Value = 0;
                OffsetYSlider.Value = 0;
            }
            finally
            {
                _suppress = old;
            }
            _cfg.OffsetX = 0;
            _cfg.OffsetY = 0;
            UpdateAllVisuals();
            SaveNow();
            SetFooter("偏移已归零。", false);
        }

        private void OnUseDesignerClick(object sender, RoutedEventArgs e)
        {
            _cfg.Source = CrosshairSource.Generated;
            _sharpImage = null;
            SaveNow();
            UpdateAllVisuals();
            SetFooter("当前使用设计器准星。", false);
        }

        private async void OnPickImageClick(object sender, RoutedEventArgs e)
        {
            try
            {
                FileOpenPicker picker = new FileOpenPicker();
                picker.SuggestedStartLocation = PickerLocationId.PicturesLibrary;
                picker.ViewMode = PickerViewMode.Thumbnail;
                picker.FileTypeFilter.Add(".png");
                picker.FileTypeFilter.Add(".jpg");
                picker.FileTypeFilter.Add(".jpeg");
                picker.FileTypeFilter.Add(".bmp");
                picker.FileTypeFilter.Add(".gif");

                StorageFile file = await picker.PickSingleFileAsync();
                if (file == null) return;

                // 先完整解码校验，再覆盖已保存的图片。
                using (IRandomAccessStream stream = await file.OpenAsync(FileAccessMode.Read))
                {
                    BitmapDecoder decoder = await BitmapDecoder.CreateAsync(stream);
                    uint pw = decoder.PixelWidth;
                    uint ph = decoder.PixelHeight;
                    if (pw == 0 || ph == 0 || pw > 8192 || ph > 8192)
                    {
                        SetFooter("图片尺寸超出支持范围（最大 8192 × 8192）。", true);
                        return;
                    }
                }

                Directory.CreateDirectory(CrosshairSettings.AppDir);
                StorageFolder appFolder = await StorageFolder.GetFolderFromPathAsync(CrosshairSettings.AppDir);
                await file.CopyAsync(appFolder, "crosshair.png", NameCollisionOption.ReplaceExisting);

                _cfg.Source = CrosshairSource.Image;
                await LoadCustomImageAsync();
                ScheduleSharpRebuild();
                SaveNow();
                UpdateAllVisuals();
                SetFooter("已导入图片：" + file.Name, false);
            }
            catch (Exception ex)
            {
                SpikeLog.Write("PickImage error " + ex);
                SetFooter("图片导入失败：" + ex.Message, true);
            }
        }

        // ── 图片加载 ─────────────────────────────────────────────────

        private async void InitializeImageAsync()
        {
            await LoadCustomImageAsync();
            UpdateAllVisuals();
        }

        private async Task LoadCustomImageAsync()
        {
            _customImage = null;
            _customImageWidth = 0;
            _customImageHeight = 0;
            if (!_cfg.HasCustomImage) return;

            try
            {
                StorageFile file = await StorageFile.GetFileFromPathAsync(CrosshairSettings.ImagePath);
                using (IRandomAccessStream stream = await file.OpenAsync(FileAccessMode.Read))
                {
                    BitmapDecoder decoder = await BitmapDecoder.CreateAsync(stream);
                    _customImageWidth = (int)decoder.PixelWidth;
                    _customImageHeight = (int)decoder.PixelHeight;
                }
                BitmapImage bmp = new BitmapImage();
                bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                bmp.UriSource = new Uri("ms-appdata:///local/CrosshairWidget/crosshair.png");
                _customImage = bmp;
                if (_cfg.Source == CrosshairSource.Image && _cfg.PixelSharp) ScheduleSharpRebuild();
            }
            catch (Exception ex)
            {
                SpikeLog.Write("LoadCustomImage error " + ex.Message);
                _customImage = null;
            }
        }

        private void ComputeImageSize(out double w, out double h)
        {
            int iw = Math.Max(1, _customImageWidth);
            int ih = Math.Max(1, _customImageHeight);
            double scale = (double)_cfg.TargetSize / Math.Max(iw, ih);
            w = Math.Max(1.0, Math.Round(iw * scale));
            h = Math.Max(1.0, Math.Round(ih * scale));
        }

        private void ScheduleSharpRebuild()
        {
            _sharpVersion++;
            if (_cfg.Source == CrosshairSource.Image && _cfg.PixelSharp && _customImage != null)
            {
                _sharpTimer.Stop();
                _sharpTimer.Start();
            }
            else
            {
                _sharpImage = null;
            }
        }

        private async Task BuildSharpImageAsync()
        {
            int version = _sharpVersion;
            _sharpImage = null;
            if (_cfg.Source != CrosshairSource.Image || !_cfg.PixelSharp || _customImage == null)
            {
                UpdateAllVisuals();
                return;
            }

            try
            {
                StorageFile file = await StorageFile.GetFileFromPathAsync(CrosshairSettings.ImagePath);
                using (IRandomAccessStream read = await file.OpenAsync(FileAccessMode.Read))
                {
                    BitmapDecoder decoder = await BitmapDecoder.CreateAsync(read);
                    int iw = (int)decoder.PixelWidth;
                    int ih = (int)decoder.PixelHeight;
                    double scale = (double)_cfg.TargetSize / Math.Max(1, Math.Max(iw, ih));
                    uint sw = (uint)Math.Max(1, Math.Round(iw * scale));
                    uint sh = (uint)Math.Max(1, Math.Round(ih * scale));

                    BitmapTransform transform = new BitmapTransform
                    {
                        ScaledWidth = sw,
                        ScaledHeight = sh,
                        InterpolationMode = BitmapInterpolationMode.NearestNeighbor
                    };

                    SoftwareBitmap software = await decoder.GetSoftwareBitmapAsync(
                        BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, transform,
                        ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);

                    InMemoryRandomAccessStream outStream = new InMemoryRandomAccessStream();
                    try
                    {
                        BitmapEncoder encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, outStream);
                        encoder.SetSoftwareBitmap(software);
                        await encoder.FlushAsync();
                        software.Dispose();
                        outStream.Seek(0);

                        BitmapImage result = new BitmapImage();
                        await result.SetSourceAsync(outStream);

                        if (version != _sharpVersion)
                        {
                            outStream.Dispose();
                            return;
                        }
                        _sharpImage = result;
                        IRandomAccessStream old = _sharpStream;
                        _sharpStream = outStream;
                        if (old != null) old.Dispose();
                    }
                    catch
                    {
                        software.Dispose();
                        outStream.Dispose();
                        throw;
                    }
                }
            }
            catch (Exception ex)
            {
                SpikeLog.Write("BuildSharpImage error " + ex.Message);
                _sharpImage = null;
            }
            UpdateAllVisuals();
        }

        // ── 设计器控件 ───────────────────────────────────────────────

        private void LoadDesignerControlsFromStyle()
        {
            bool old = _suppress;
            _suppress = true;
            try
            {
                CrosshairStyle s = _cfg.Style;
                LengthSlider.Value = Clamp(s.Length, 0, 40);
                ThicknessSlider.Value = Clamp(s.Thickness, 1, 10);
                GapSlider.Value = Clamp(s.Gap, 0, 20);
                AngleSlider.Value = Clamp(s.Angle, 0, 359);
                ArmsSlider.Value = Clamp(s.Arms, 2, 8);
                ArmOpacitySlider.Value = Clamp(s.ArmOpacity, 0, 100);
                DotOpacitySlider.Value = Clamp(s.DotOpacity, 0, 100);

                OutlineCheckBox.IsChecked = s.OutlineEnabled;
                InnerCheckBox.IsChecked = s.InnerEnabled;
                DotCheckBox.IsChecked = s.DotEnabled;
                TShapeCheckBox.IsChecked = s.HideTopArm;

                OutlineThicknessSlider.Value = Clamp(s.OutlineThickness, 0, 6);
                InnerThicknessSlider.Value = Clamp(s.InnerThickness, 0, 6);
                DotSizeSlider.Value = Clamp(s.DotSize, 1, 30);
                ShapeBox.SelectedIndex = Clamp(s.CenterShape, 0, 5);
            }
            finally
            {
                _suppress = old;
            }
        }

        private void ApplyDesignerControlsToStyle()
        {
            CrosshairStyle s = _cfg.Style;
            s.Length = ToInt(LengthSlider.Value);
            s.Thickness = ToInt(ThicknessSlider.Value);
            s.Gap = ToInt(GapSlider.Value);
            s.Angle = ToInt(AngleSlider.Value);
            s.Arms = ToInt(ArmsSlider.Value);
            s.ArmOpacity = ToInt(ArmOpacitySlider.Value);
            s.DotOpacity = ToInt(DotOpacitySlider.Value);

            s.OutlineEnabled = OutlineCheckBox.IsChecked == true;
            s.OutlineThickness = ToInt(OutlineThicknessSlider.Value);
            s.InnerEnabled = InnerCheckBox.IsChecked == true;
            s.InnerThickness = ToInt(InnerThicknessSlider.Value);
            s.DotEnabled = DotCheckBox.IsChecked == true;
            s.DotSize = ToInt(DotSizeSlider.Value);
            s.CenterShape = Math.Max(0, ShapeBox.SelectedIndex);
            s.HideTopArm = TShapeCheckBox.IsChecked == true;
        }

        private void OnDesignerSliderChanged(object sender, RangeBaseValueChangedEventArgs e)
        {
            if (!_initialized || _suppress) return;
            ApplyDesignerControlsToStyle();
            OnStyleEdited();
        }

        private void OnDesignerOptionChanged(object sender, RoutedEventArgs e)
        {
            if (!_initialized || _suppress) return;
            ApplyDesignerControlsToStyle();
            OnStyleEdited();
        }

        private void OnShapeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_initialized || _suppress) return;
            ApplyDesignerControlsToStyle();
            OnStyleEdited();
        }

        private void OnStyleEdited()
        {
            _cfg.Source = CrosshairSource.Generated;
            UpdateAllVisuals();
            ScheduleSave();
        }

        private void OnPresetChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_initialized || _suppress) return;
            int idx = PresetBox.SelectedIndex;
            if (idx < 0 || idx >= CrosshairPresets.Names.Length) return;
            ApplyPreset(idx);
        }

        private void OnResetPresetClick(object sender, RoutedEventArgs e)
        {
            int idx = PresetBox.SelectedIndex;
            if (idx < 0) idx = 0;
            ApplyPreset(idx);
        }

        private void ApplyPreset(int idx)
        {
            _cfg.Style.CopyFrom(CrosshairPresets.Create(idx));
            LoadDesignerControlsFromStyle();
            _cfg.Source = CrosshairSource.Generated;
            UpdateAllVisuals();
            ScheduleSave();
            SetFooter("已应用预设：" + CrosshairPresets.Names[idx], false);
        }

        // ── 颜色选择 ─────────────────────────────────────────────────

        private void BuildSwatches()
        {
            for (int c = 0; c < 8; c++)
                SwatchGrid.ColumnDefinitions.Add(new ColumnDefinition());
            for (int r = 0; r < 3; r++)
                SwatchGrid.RowDefinitions.Add(new RowDefinition());

            for (int i = 0; i < SwatchColors.Length && i < 24; i++)
            {
                var b = new Button
                {
                    Tag = i,
                    Width = 26,
                    Height = 20,
                    MinWidth = 0,
                    MinHeight = 0,
                    Padding = new Thickness(0),
                    Margin = new Thickness(2),
                    Background = new SolidColorBrush(SwatchColors[i]),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)),
                    BorderThickness = new Thickness(1),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                b.Click += OnSwatchClick;
                Grid.SetRow(b, i / 8);
                Grid.SetColumn(b, i % 8);
                SwatchGrid.Children.Add(b);
            }
        }

        private void OnColorButtonClick(object sender, RoutedEventArgs e)
        {
            FrameworkElement element = sender as FrameworkElement;
            if (element == null || element.Tag == null) return;
            int which;
            if (!int.TryParse(element.Tag.ToString(), out which)) return;

            OpenColorEditor(which);

            if (which == 0)
            {
                // MainColorButton 的 Button.Flyout 会在点击时自动打开。
                return;
            }
            try
            {
                MainColorButton.Flyout.ShowAt(element);
            }
            catch (Exception ex)
            {
                SpikeLog.Write("Show color flyout error " + ex.Message);
            }
        }

        private static string ColorTitle(int which)
        {
            switch (which)
            {
                case 1: return "外描边颜色";
                case 2: return "次描边颜色";
                case 3: return "中心点颜色";
                default: return "主体颜色";
            }
        }

        private Color GetStyleColor(int which)
        {
            CrosshairStyle s = _cfg.Style;
            switch (which)
            {
                case 1: return s.OutlineColor;
                case 2: return s.InnerColor;
                case 3: return s.DotColor;
                default: return s.MainColor;
            }
        }

        private void ApplyStyleColor(int which, Color c)
        {
            CrosshairStyle s = _cfg.Style;
            switch (which)
            {
                case 1:
                    s.OutlineColor = c;
                    break;
                case 2:
                    s.InnerColor = c;
                    break;
                case 3:
                    s.DotColor = c;
                    break;
                default:
                {
                    Color oldMain = s.MainColor;
                    Color oldDot = s.DotColor;
                    s.MainColor = c;
                    // 中心点颜色如果之前一直跟随主体色，就一起改；单独改过则保持。
                    if (oldDot.A == oldMain.A && oldDot.R == oldMain.R && oldDot.G == oldMain.G && oldDot.B == oldMain.B)
                        s.DotColor = c;
                    break;
                }
            }
        }

        private void OpenColorEditor(int which)
        {
            _colorEditWhich = which;
            Color c = GetStyleColor(which);
            _suppress = true;
            try
            {
                ColorEditorTitle.Text = ColorTitle(which);
                RedSlider.Value = c.R;
                GreenSlider.Value = c.G;
                BlueSlider.Value = c.B;
                RedValue.Text = c.R.ToString();
                GreenValue.Text = c.G.ToString();
                BlueValue.Text = c.B.ToString();
                ColorPreview.Background = new SolidColorBrush(Color.FromArgb(255, c.R, c.G, c.B));
                ColorHexText.Text = Hex(c);
            }
            finally
            {
                _suppress = false;
            }
        }

        private void OnColorSliderChanged(object sender, RangeBaseValueChangedEventArgs e)
        {
            if (!_initialized || _suppress) return;
            byte r = (byte)Math.Round(RedSlider.Value);
            byte g = (byte)Math.Round(GreenSlider.Value);
            byte b = (byte)Math.Round(BlueSlider.Value);
            Color old = GetStyleColor(_colorEditWhich);
            Color c = Color.FromArgb(old.A, r, g, b);

            RedValue.Text = r.ToString();
            GreenValue.Text = g.ToString();
            BlueValue.Text = b.ToString();
            ColorPreview.Background = new SolidColorBrush(Color.FromArgb(255, r, g, b));
            ColorHexText.Text = Hex(c);

            if (!_cfg.Style.DotEnabled && _colorEditWhich == 3)
            {
                // 仍然允许先选点颜色，之后启用中心点时生效。
            }
            ApplyStyleColor(_colorEditWhich, c);
            _cfg.Source = CrosshairSource.Generated;
            UpdateAllVisuals();
            ScheduleSave();
        }

        private void OnSwatchClick(object sender, RoutedEventArgs e)
        {
            if (!_initialized || _suppress) return;
            Button button = sender as Button;
            if (button == null || button.Tag == null) return;
            int idx;
            if (!int.TryParse(button.Tag.ToString(), out idx)) return;
            if (idx < 0 || idx >= SwatchColors.Length) return;

            Color baseColor = SwatchColors[idx];
            Color old = GetStyleColor(_colorEditWhich);
            Color c = Color.FromArgb(old.A, baseColor.R, baseColor.G, baseColor.B);
            ApplyStyleColor(_colorEditWhich, c);
            _cfg.Source = CrosshairSource.Generated;

            _suppress = true;
            try
            {
                RedSlider.Value = c.R;
                GreenSlider.Value = c.G;
                BlueSlider.Value = c.B;
                RedValue.Text = c.R.ToString();
                GreenValue.Text = c.G.ToString();
                BlueValue.Text = c.B.ToString();
                ColorPreview.Background = new SolidColorBrush(Color.FromArgb(255, c.R, c.G, c.B));
                ColorHexText.Text = Hex(c);
            }
            finally
            {
                _suppress = false;
            }

            UpdateAllVisuals();
            ScheduleSave();
        }

        private void OnColorDoneClick(object sender, RoutedEventArgs e)
        {
            ColorFlyout.Hide();
        }

        // ── 视觉更新 ─────────────────────────────────────────────────

        private void UpdateAllVisuals()
        {
            if (!_initialized) return;

            UpdateValueLabels();
            UpdateColorButtons();

            CrosshairStyle s = _cfg.Style;

            if (_cfg.Source == CrosshairSource.Generated)
            {
                SourceInfoText.Text = "当前来源：设计器准星";
            }
            else if (_customImage != null)
            {
                SourceInfoText.Text = string.Format("当前来源：自定义图片（{0} × {1} px）", _customImageWidth, _customImageHeight);
            }
            else
            {
                SourceInfoText.Text = "当前来源：自定义图片（正在加载或文件缺失）";
            }

            // 预览（前景窗口里的预览忽略整体透明度，方便设计）
            PreviewCanvas.Children.Clear();
            PreviewCanvas.Opacity = 1.0;
            if (_cfg.Source == CrosshairSource.Generated)
            {
                int side = CrosshairVectorRenderer.ComputeSide(s);
                PreviewCanvas.Width = side;
                PreviewCanvas.Height = side;
                CrosshairVectorRenderer.Render(PreviewCanvas, s, side / 2.0, side / 2.0);
                PreviewInfo.Text = string.Format("设计器 · {0} × {1} px · 预览自适应缩放", side, side);
            }
            else if (_customImage != null)
            {
                double w, h;
                ComputeImageSize(out w, out h);
                PreviewCanvas.Width = w;
                PreviewCanvas.Height = h;
                ImageSource imageSource = (_cfg.PixelSharp && _sharpImage != null) ? (ImageSource)_sharpImage : (ImageSource)_customImage;
                Image img = new Image { Width = w, Height = h, Stretch = Stretch.Fill, Source = imageSource };
                Canvas.SetLeft(img, 0);
                Canvas.SetTop(img, 0);
                PreviewCanvas.Children.Add(img);
                PreviewInfo.Text = string.Format("自定义图片 · {0} × {1} px · 预览自适应缩放", (int)Math.Round(w), (int)Math.Round(h));
            }
            else
            {
                PreviewCanvas.Width = 100;
                PreviewCanvas.Height = 100;
                PreviewInfo.Text = "正在加载自定义图片…";
            }

            // 钉住层：尺寸为整个小组件窗口；准星位于窗口中心 + 偏移
            double pw = Root.ActualWidth > 0 ? Root.ActualWidth : 760.0;
            double ph = Root.ActualHeight > 0 ? Root.ActualHeight : 640.0;
            PinnedCanvas.Width = pw;
            PinnedCanvas.Height = ph;
            PinnedCanvas.Children.Clear();

            double centerX = pw / 2.0 + _cfg.OffsetX;
            double centerY = ph / 2.0 + _cfg.OffsetY;

            if (_cfg.Source == CrosshairSource.Generated)
            {
                CrosshairVectorRenderer.Render(PinnedCanvas, s, centerX, centerY);
            }
            else if (_customImage != null)
            {
                double w, h;
                ComputeImageSize(out w, out h);
                ImageSource imageSource = (_cfg.PixelSharp && _sharpImage != null) ? (ImageSource)_sharpImage : (ImageSource)_customImage;
                Image img = new Image { Width = w, Height = h, Stretch = Stretch.Fill, Source = imageSource };
                Canvas.SetLeft(img, centerX - w / 2.0);
                Canvas.SetTop(img, centerY - h / 2.0);
                PinnedCanvas.Children.Add(img);
            }

            double overall = _cfg.Opacity / 100.0;
            if (overall < 0) overall = 0;
            if (overall > 1) overall = 1;
            PinnedRoot.Opacity = _overlayMode ? _normalizedRequestedOpacity * overall : 1.0;
        }

        private void UpdateValueLabels()
        {
            LengthValue.Text = ToInt(LengthSlider.Value).ToString();
            ThicknessValue.Text = ToInt(ThicknessSlider.Value).ToString();
            GapValue.Text = ToInt(GapSlider.Value).ToString();
            AngleValue.Text = ToInt(AngleSlider.Value).ToString();
            ArmsValue.Text = ToInt(ArmsSlider.Value).ToString();
            ArmOpacityValue.Text = ToInt(ArmOpacitySlider.Value) + "%";
            DotOpacityValue.Text = ToInt(DotOpacitySlider.Value) + "%";
            ImageSizeValue.Text = ToInt(ImageSizeSlider.Value) + " px";
            OverallOpacityValue.Text = ToInt(OverallOpacitySlider.Value) + "%";
            OffsetXValue.Text = ToInt(OffsetXSlider.Value) + " px";
            OffsetYValue.Text = ToInt(OffsetYSlider.Value) + " px";
        }

        private void UpdateColorButtons()
        {
            CrosshairStyle s = _cfg.Style;
            StyleColorButton(MainColorButton, s.MainColor);
            StyleColorButton(OutlineColorButton, s.OutlineColor);
            StyleColorButton(InnerColorButton, s.InnerColor);
            StyleColorButton(DotColorButton, s.DotColor);
        }

        private void StyleColorButton(Button b, Color c)
        {
            b.Background = new SolidColorBrush(Color.FromArgb(255, c.R, c.G, c.B));
            double lum = c.R * 0.299 + c.G * 0.587 + c.B * 0.114;
            b.Foreground = new SolidColorBrush(lum > 140 ? Color.FromArgb(255, 0, 0, 0) : Color.FromArgb(255, 255, 255, 255));
            b.Content = Hex(c);
        }

        private static string Hex(Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        private void SetFooter(string text, bool error)
        {
            FooterText.Text = text;
            FooterText.Foreground = new SolidColorBrush(error
                ? Color.FromArgb(255, 230, 160, 80)
                : Color.FromArgb(255, 142, 142, 142));
        }

        // ── 保存 ─────────────────────────────────────────────────────

        private void ScheduleSave()
        {
            if (_saveTimer == null) return;
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        private void SaveNow()
        {
            if (_saveTimer != null) _saveTimer.Stop();
            if (_cfg != null) _cfg.Save();
        }

        // ── 工具 ─────────────────────────────────────────────────────

        private static int ToInt(double value)
        {
            return (int)Math.Round(value);
        }

        private static int Clamp(int v, int lo, int hi)
        {
            if (v < lo) return lo;
            if (v > hi) return hi;
            return v;
        }
    }
}
