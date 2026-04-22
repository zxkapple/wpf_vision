using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using VisionMasterLite.Models;

namespace VisionMasterLite.Controls
{
    public sealed class PortClickedEventArgs : EventArgs
    {
        public bool IsOutputPort { get; }
        public string PortName { get; }

        public PortClickedEventArgs(bool isOutputPort, string portName)
        {
            IsOutputPort = isOutputPort;
            PortName = portName;
        }
    }

    public partial class OperatorNode : UserControl
    {
        private bool _isDragging;
        private Point _startPoint;
        private double _startLeft;
        private double _startTop;
        private const double PortRadius = 5d;

        public event EventHandler<PortClickedEventArgs> PortClicked;

        public static readonly DependencyProperty DataProperty =
            DependencyProperty.Register(nameof(Data), typeof(OperatorBase), typeof(OperatorNode), new PropertyMetadata(null));

        public OperatorBase Data
        {
            get => (OperatorBase)GetValue(DataProperty);
            set => SetValue(DataProperty, value);
        }

        public OperatorNode()
        {
            InitializeComponent();
            MouseLeftButtonDown += OperatorNode_MouseLeftButtonDown;
            MouseMove += OperatorNode_MouseMove;
            MouseLeftButtonUp += OperatorNode_MouseLeftButtonUp;
        }

        private void OperatorNode_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!(Parent is Canvas canvas))
            {
                return;
            }

            _isDragging = true;
            _startPoint = e.GetPosition(canvas);
            _startLeft = Canvas.GetLeft(this);
            _startTop = Canvas.GetTop(this);

            if (double.IsNaN(_startLeft))
            {
                _startLeft = 0;
            }

            if (double.IsNaN(_startTop))
            {
                _startTop = 0;
            }

            CaptureMouse();
        }

        private void OperatorNode_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging || !(Parent is Canvas canvas))
            {
                return;
            }

            Point currentPoint = e.GetPosition(canvas);
            Canvas.SetLeft(this, _startLeft + (currentPoint.X - _startPoint.X));
            Canvas.SetTop(this, _startTop + (currentPoint.Y - _startPoint.Y));
        }

        private void OperatorNode_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDragging)
            {
                return;
            }

            _isDragging = false;
            ReleaseMouseCapture();
        }

        private void InputPortEllipse_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!(sender is Ellipse ellipse) || !(ellipse.DataContext is InputPort inputPort))
            {
                return;
            }

            PortClicked?.Invoke(this, new PortClickedEventArgs(false, inputPort.Name));
            e.Handled = true;
        }

        private void OutputPortEllipse_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!(sender is Ellipse ellipse) || !(ellipse.DataContext is OutputPort outputPort))
            {
                return;
            }

            PortClicked?.Invoke(this, new PortClickedEventArgs(true, outputPort.Name));
            e.Handled = true;
        }

        public bool TryGetPortCenter(string portName, bool isOutputPort, UIElement relativeTo, out Point center)
        {
            ItemsControl targetControl = isOutputPort ? OutputPortsControl : InputPortsControl;
            if (targetControl?.Items == null || Data == null)
            {
                center = new Point();
                return false;
            }

            int index = GetPortIndex(portName, isOutputPort);
            if (index < 0)
            {
                center = new Point();
                return false;
            }

            DependencyObject container = targetControl.ItemContainerGenerator.ContainerFromIndex(index);
            if (!(container is Visual visualContainer))
            {
                center = new Point();
                return false;
            }

            Ellipse ellipse = FindChildEllipse(visualContainer);
            if (ellipse == null)
            {
                center = new Point();
                return false;
            }

            center = ellipse.TranslatePoint(new Point(PortRadius, PortRadius), relativeTo);
            return true;
        }

        private int GetPortIndex(string portName, bool isOutputPort)
        {
            if (isOutputPort)
            {
                for (int i = 0; i < Data.Outputs.Count; i++)
                {
                    if (Data.Outputs[i].Name == portName)
                    {
                        return i;
                    }
                }

                return -1;
            }

            for (int i = 0; i < Data.Inputs.Count; i++)
            {
                if (Data.Inputs[i].Name == portName)
                {
                    return i;
                }
            }

            return -1;
        }

        private static Ellipse FindChildEllipse(DependencyObject parent)
        {
            int childrenCount = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < childrenCount; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, i);
                if (child is Ellipse ellipse)
                {
                    return ellipse;
                }

                Ellipse nested = FindChildEllipse(child);
                if (nested != null)
                {
                    return nested;
                }
            }

            return null;
        }
    }
}
