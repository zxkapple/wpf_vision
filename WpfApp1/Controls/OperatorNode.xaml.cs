using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using VisionMasterLite.Models;

namespace VisionMasterLite.Controls
{
    public partial class OperatorNode : UserControl
    {
        private bool _isDragging;
        private Point _startPoint;
        private double _startLeft;
        private double _startTop;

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
    }
}
