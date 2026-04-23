using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace VisionMasterLite.Controls
{
    public partial class ImageDisplayControl : UserControl
    {
        private const double ZoomStep = 1.1;
        private const double MinScale = 0.05;
        private const double MaxScale = 20.0;

        private bool _isPanning;
        private Point _lastPanPoint;
        private double _currentScale = 1.0;

        public static readonly DependencyProperty SourceProperty =
            DependencyProperty.Register(
                nameof(Source),
                typeof(ImageSource),
                typeof(ImageDisplayControl),
                new FrameworkPropertyMetadata(null, OnSourceChanged));

        public static readonly DependencyProperty ZoomPercentProperty =
            DependencyProperty.Register(
                nameof(ZoomPercent),
                typeof(double),
                typeof(ImageDisplayControl),
                new FrameworkPropertyMetadata(100.0));

        public ImageSource Source
        {
            get => (ImageSource)GetValue(SourceProperty);
            set => SetValue(SourceProperty, value);
        }

        public double ZoomPercent
        {
            get => (double)GetValue(ZoomPercentProperty);
            private set => SetValue(ZoomPercentProperty, value);
        }

        public ImageDisplayControl()
        {
            InitializeComponent();
            Loaded += (_, __) => ResetView();
            SizeChanged += (_, __) => ResetView();
        }

        private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (!(d is ImageDisplayControl control))
            {
                return;
            }

            control.DisplayImage.Source = e.NewValue as ImageSource;
            control.Dispatcher.BeginInvoke(new Action(control.ResetView));
        }

        private void Viewport_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (DisplayImage.Source == null)
            {
                return;
            }

            double requestedFactor = e.Delta > 0 ? ZoomStep : 1.0 / ZoomStep;
            double targetScale = _currentScale * requestedFactor;
            if (targetScale < MinScale)
            {
                targetScale = MinScale;
            }
            else if (targetScale > MaxScale)
            {
                targetScale = MaxScale;
            }

            double scaleRatio = targetScale / _currentScale;
            Point mouse = e.GetPosition(ViewportBorder);

            PanTransform.X = mouse.X - scaleRatio * (mouse.X - PanTransform.X);
            PanTransform.Y = mouse.Y - scaleRatio * (mouse.Y - PanTransform.Y);

            _currentScale = targetScale;
            ZoomTransform.ScaleX = _currentScale;
            ZoomTransform.ScaleY = _currentScale;
            UpdateZoomPercent();
            e.Handled = true;
        }

        private void Viewport_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                ResetView();
                e.Handled = true;
                return;
            }

            if (DisplayImage.Source == null)
            {
                return;
            }

            _isPanning = true;
            _lastPanPoint = e.GetPosition(ViewportBorder);
            Cursor = Cursors.Hand;
            ViewportBorder.CaptureMouse();
            e.Handled = true;
        }

        private void Viewport_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isPanning)
            {
                return;
            }

            Point current = e.GetPosition(ViewportBorder);
            Vector delta = current - _lastPanPoint;
            _lastPanPoint = current;

            PanTransform.X += delta.X;
            PanTransform.Y += delta.Y;
        }

        private void Viewport_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            EndPan();
        }

        private void Viewport_MouseLeave(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                EndPan();
            }
        }

        private void EndPan()
        {
            if (!_isPanning)
            {
                return;
            }

            _isPanning = false;
            Cursor = Cursors.Arrow;
            if (ViewportBorder.IsMouseCaptured)
            {
                ViewportBorder.ReleaseMouseCapture();
            }
        }

        private void ResetView()
        {
            _currentScale = 1.0;
            ZoomTransform.ScaleX = 1.0;
            ZoomTransform.ScaleY = 1.0;
            PanTransform.X = 0.0;
            PanTransform.Y = 0.0;
            UpdateZoomPercent();
        }

        private void UpdateZoomPercent()
        {
            ZoomPercent = Math.Round(_currentScale * 100.0, 1);
        }
    }
}
