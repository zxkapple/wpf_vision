using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace VisionMasterLite.Controls
{
    public sealed class RoiCommittedEventArgs : EventArgs
    {
        public Rect Roi { get; }

        public RoiCommittedEventArgs(Rect roi)
        {
            Roi = roi;
        }
    }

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
        private bool _isRoiEditing;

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
        public event EventHandler<RoiCommittedEventArgs> RoiCommitted;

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
                _isRoiEditing = true;
                Cursor = mode == RoiInteractionMode.Move ? Cursors.SizeAll : Cursors.SizeNWSE;
                UpdateRoiVisuals();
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
            _isRoiEditing = true;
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
            _isRoiEditing = false;
            Cursor = Cursors.Arrow;
            if (!_isPanning && ViewportBorder.IsMouseCaptured)
            {
                ViewportBorder.ReleaseMouseCapture();
            }

            UpdateRoiVisuals();
            RaiseRoiCommitted();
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

            if (!visible)
            {
                TopLeftHandle.Visibility = Visibility.Collapsed;
                TopRightHandle.Visibility = Visibility.Collapsed;
                BottomLeftHandle.Visibility = Visibility.Collapsed;
                BottomRightHandle.Visibility = Visibility.Collapsed;
                return;
            }

            bool showHandles = _isRoiEditing;
            TopLeftHandle.Visibility = showHandles ? Visibility.Visible : Visibility.Collapsed;
            TopRightHandle.Visibility = showHandles ? Visibility.Visible : Visibility.Collapsed;
            BottomLeftHandle.Visibility = showHandles ? Visibility.Visible : Visibility.Collapsed;
            BottomRightHandle.Visibility = showHandles ? Visibility.Visible : Visibility.Collapsed;

            if (_isRoiEditing)
            {
                RoiRectangle.Stroke = Brushes.Red;
                RoiRectangle.StrokeDashArray = null;
                RoiRectangle.Opacity = 1.0;
            }
            else
            {
                RoiRectangle.Stroke = new SolidColorBrush(Color.FromArgb(180, 255, 0, 0));
                RoiRectangle.StrokeDashArray = new DoubleCollection { 4, 2 };
                RoiRectangle.Opacity = 0.75;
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

        private void RaiseRoiCommitted()
        {
            Rect imageRoi = ConvertViewportRoiToImageRoi(_activeRoi);
            RoiCommitted?.Invoke(this, new RoiCommittedEventArgs(imageRoi));
        }

        private Rect ConvertViewportRoiToImageRoi(Rect viewportRoi)
        {
            if (DisplayImage.Source == null || viewportRoi.IsEmpty || viewportRoi.Width <= 0 || viewportRoi.Height <= 0)
            {
                return Rect.Empty;
            }

            double sourceWidth = DisplayImage.Source.Width;
            double sourceHeight = DisplayImage.Source.Height;
            if (sourceWidth <= 0 || sourceHeight <= 0)
            {
                return Rect.Empty;
            }

            Point topLeft = ConvertViewportPointToImagePoint(viewportRoi.TopLeft, sourceWidth, sourceHeight);
            Point bottomRight = ConvertViewportPointToImagePoint(viewportRoi.BottomRight, sourceWidth, sourceHeight);
            Rect imageRoi = NormalizeRect(new Rect(topLeft, bottomRight));

            imageRoi.X = Clamp(imageRoi.X, 0, sourceWidth);
            imageRoi.Y = Clamp(imageRoi.Y, 0, sourceHeight);
            imageRoi.Width = Clamp(imageRoi.Width, 0, sourceWidth - imageRoi.X);
            imageRoi.Height = Clamp(imageRoi.Height, 0, sourceHeight - imageRoi.Y);
            return imageRoi;
        }

        private Point ConvertViewportPointToImagePoint(Point viewportPoint, double sourceWidth, double sourceHeight)
        {
            double preTransformX = (viewportPoint.X - PanTransform.X) / _currentScale;
            double preTransformY = (viewportPoint.Y - PanTransform.Y) / _currentScale;

            double controlWidth = DisplayImage.ActualWidth;
            double controlHeight = DisplayImage.ActualHeight;
            if (controlWidth <= 0 || controlHeight <= 0)
            {
                return new Point(0, 0);
            }

            double fitScale = Math.Min(controlWidth / sourceWidth, controlHeight / sourceHeight);
            double drawnWidth = sourceWidth * fitScale;
            double drawnHeight = sourceHeight * fitScale;
            double offsetX = (controlWidth - drawnWidth) / 2.0;
            double offsetY = (controlHeight - drawnHeight) / 2.0;

            double imageX = (preTransformX - offsetX) / fitScale;
            double imageY = (preTransformY - offsetY) / fitScale;
            return new Point(imageX, imageY);
        }

        private static double Clamp(double value, double min, double max)
        {
            if (value < min)
            {
                return min;
            }

            if (value > max)
            {
                return max;
            }

            return value;
        }
    }
}
