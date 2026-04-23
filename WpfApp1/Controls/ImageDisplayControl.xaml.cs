using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace VisionMasterLite.Controls
{
    public partial class ImageDisplayControl : UserControl, INotifyPropertyChanged
    {
        private const double ZoomStep = 1.1;
        private const double MinScale = 0.05;
        private const double MaxScale = 20.0;
        private const double MinRoiSize = 4.0;
        private const double RoiHandleSize = 10.0;

        private bool _isPanning;
        private Point _lastPanPoint;
        private double _currentScale = 1.0;
        private RoiInteractionMode _roiMode = RoiInteractionMode.None;
        private Point _roiAnchorPoint;
        private Rect _roiBeforeDrag = Rect.Empty;
        private Rect _activeRoi = Rect.Empty;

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

        public static readonly DependencyProperty CurrentROIProperty =
            DependencyProperty.Register(
                nameof(CurrentROI),
                typeof(Rect),
                typeof(ImageDisplayControl),
                new FrameworkPropertyMetadata(Rect.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnCurrentRoiChanged));

        public event PropertyChangedEventHandler PropertyChanged;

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

        public Rect CurrentROI
        {
            get => (Rect)GetValue(CurrentROIProperty);
            set => SetValue(CurrentROIProperty, value);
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

        private static void OnCurrentRoiChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (!(d is ImageDisplayControl control))
            {
                return;
            }

            Rect roi = e.NewValue is Rect r ? control.NormalizeRect(r) : Rect.Empty;
            control._activeRoi = roi;
            control.UpdateRoiVisuals();
            control.PropertyChanged?.Invoke(control, new PropertyChangedEventArgs(nameof(CurrentROI)));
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

            Point point = e.GetPosition(ViewportBorder);
            RoiInteractionMode mode = GetRoiInteractionMode(point);
            if (mode != RoiInteractionMode.None)
            {
                _roiMode = mode;
                _roiAnchorPoint = point;
                _roiBeforeDrag = _activeRoi;
                Cursor = mode == RoiInteractionMode.Move ? Cursors.SizeAll : Cursors.SizeNWSE;
                ViewportBorder.CaptureMouse();
                e.Handled = true;
                return;
            }

            _isPanning = true;
            _lastPanPoint = point;
            Cursor = Cursors.Hand;
            ViewportBorder.CaptureMouse();
            e.Handled = true;
        }

        private void Viewport_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isPanning)
            {
                HandleRoiMouseMove(e);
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
            if (_roiMode != RoiInteractionMode.None && e.ChangedButton == MouseButton.Left)
            {
                EndRoiInteraction();
                e.Handled = true;
                return;
            }

            EndPan();
        }

        private void Viewport_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (DisplayImage.Source == null)
            {
                return;
            }

            _roiMode = RoiInteractionMode.Draw;
            _roiAnchorPoint = e.GetPosition(ViewportBorder);
            _roiBeforeDrag = Rect.Empty;
            SetCurrentRoiInternal(new Rect(_roiAnchorPoint, _roiAnchorPoint));
            Cursor = Cursors.Cross;
            ViewportBorder.CaptureMouse();
            e.Handled = true;
        }

        private void Viewport_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_roiMode == RoiInteractionMode.Draw)
            {
                EndRoiInteraction();
                e.Handled = true;
            }
        }

        private void Viewport_MouseLeave(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                EndPan();
            }

            if (e.LeftButton != MouseButtonState.Pressed && e.RightButton != MouseButtonState.Pressed)
            {
                EndRoiInteraction();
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

        private void HandleRoiMouseMove(MouseEventArgs e)
        {
            Point current = e.GetPosition(ViewportBorder);

            if (_roiMode == RoiInteractionMode.None)
            {
                UpdateCursorByPoint(current);
                return;
            }

            Rect nextRoi = _activeRoi;
            switch (_roiMode)
            {
                case RoiInteractionMode.Draw:
                    nextRoi = new Rect(_roiAnchorPoint, current);
                    break;
                case RoiInteractionMode.Move:
                    Vector delta = current - _roiAnchorPoint;
                    nextRoi = new Rect(
                        _roiBeforeDrag.X + delta.X,
                        _roiBeforeDrag.Y + delta.Y,
                        _roiBeforeDrag.Width,
                        _roiBeforeDrag.Height);
                    break;
                case RoiInteractionMode.ResizeTopLeft:
                    nextRoi = new Rect(current, _roiBeforeDrag.BottomRight);
                    break;
                case RoiInteractionMode.ResizeTopRight:
                    nextRoi = new Rect(new Point(_roiBeforeDrag.Left, current.Y), new Point(current.X, _roiBeforeDrag.Bottom));
                    break;
                case RoiInteractionMode.ResizeBottomLeft:
                    nextRoi = new Rect(new Point(current.X, _roiBeforeDrag.Top), new Point(_roiBeforeDrag.Right, current.Y));
                    break;
                case RoiInteractionMode.ResizeBottomRight:
                    nextRoi = new Rect(_roiBeforeDrag.TopLeft, current);
                    break;
            }

            nextRoi = NormalizeRect(nextRoi);
            if (_roiMode != RoiInteractionMode.Draw)
            {
                nextRoi = EnforceMinSize(nextRoi);
            }

            SetCurrentRoiInternal(nextRoi);
            e.Handled = true;
        }

        private void EndRoiInteraction()
        {
            if (_roiMode == RoiInteractionMode.None)
            {
                return;
            }

            _roiMode = RoiInteractionMode.None;
            Cursor = Cursors.Arrow;
            if (!_isPanning && ViewportBorder.IsMouseCaptured)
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

        private void SetCurrentRoiInternal(Rect roi)
        {
            CurrentROI = roi;
        }

        private void UpdateRoiVisuals()
        {
            bool visible = !_activeRoi.IsEmpty && _activeRoi.Width > 0 && _activeRoi.Height > 0;
            Visibility roiVisibility = visible ? Visibility.Visible : Visibility.Collapsed;
            RoiRectangle.Visibility = roiVisibility;
            TopLeftHandle.Visibility = roiVisibility;
            TopRightHandle.Visibility = roiVisibility;
            BottomLeftHandle.Visibility = roiVisibility;
            BottomRightHandle.Visibility = roiVisibility;

            if (!visible)
            {
                return;
            }

            Canvas.SetLeft(RoiRectangle, _activeRoi.X);
            Canvas.SetTop(RoiRectangle, _activeRoi.Y);
            RoiRectangle.Width = _activeRoi.Width;
            RoiRectangle.Height = _activeRoi.Height;

            SetHandlePosition(TopLeftHandle, _activeRoi.Left, _activeRoi.Top);
            SetHandlePosition(TopRightHandle, _activeRoi.Right, _activeRoi.Top);
            SetHandlePosition(BottomLeftHandle, _activeRoi.Left, _activeRoi.Bottom);
            SetHandlePosition(BottomRightHandle, _activeRoi.Right, _activeRoi.Bottom);
        }

        private static void SetHandlePosition(Rectangle handle, double centerX, double centerY)
        {
            Canvas.SetLeft(handle, centerX - RoiHandleSize / 2.0);
            Canvas.SetTop(handle, centerY - RoiHandleSize / 2.0);
        }

        private RoiInteractionMode GetRoiInteractionMode(Point point)
        {
            if (_activeRoi.IsEmpty || _activeRoi.Width <= 0 || _activeRoi.Height <= 0)
            {
                return RoiInteractionMode.None;
            }

            if (IsNear(point, _activeRoi.TopLeft))
            {
                return RoiInteractionMode.ResizeTopLeft;
            }

            if (IsNear(point, _activeRoi.TopRight))
            {
                return RoiInteractionMode.ResizeTopRight;
            }

            if (IsNear(point, _activeRoi.BottomLeft))
            {
                return RoiInteractionMode.ResizeBottomLeft;
            }

            if (IsNear(point, _activeRoi.BottomRight))
            {
                return RoiInteractionMode.ResizeBottomRight;
            }

            return _activeRoi.Contains(point) ? RoiInteractionMode.Move : RoiInteractionMode.None;
        }

        private void UpdateCursorByPoint(Point point)
        {
            RoiInteractionMode mode = GetRoiInteractionMode(point);
            switch (mode)
            {
                case RoiInteractionMode.Move:
                    Cursor = Cursors.SizeAll;
                    break;
                case RoiInteractionMode.ResizeTopLeft:
                case RoiInteractionMode.ResizeBottomRight:
                    Cursor = Cursors.SizeNWSE;
                    break;
                case RoiInteractionMode.ResizeTopRight:
                case RoiInteractionMode.ResizeBottomLeft:
                    Cursor = Cursors.SizeNESW;
                    break;
                default:
                    Cursor = Cursors.Arrow;
                    break;
            }
        }

        private static bool IsNear(Point point, Point corner)
        {
            return Math.Abs(point.X - corner.X) <= RoiHandleSize
                && Math.Abs(point.Y - corner.Y) <= RoiHandleSize;
        }

        private Rect NormalizeRect(Rect roi)
        {
            if (roi.IsEmpty)
            {
                return Rect.Empty;
            }

            double x = Math.Min(roi.Left, roi.Right);
            double y = Math.Min(roi.Top, roi.Bottom);
            double width = Math.Abs(roi.Width);
            double height = Math.Abs(roi.Height);
            return new Rect(x, y, width, height);
        }

        private static Rect EnforceMinSize(Rect roi)
        {
            if (roi.Width < MinRoiSize)
            {
                roi.Width = MinRoiSize;
            }

            if (roi.Height < MinRoiSize)
            {
                roi.Height = MinRoiSize;
            }

            return roi;
        }

        private enum RoiInteractionMode
        {
            None,
            Draw,
            Move,
            ResizeTopLeft,
            ResizeTopRight,
            ResizeBottomLeft,
            ResizeBottomRight
        }
    }
}
