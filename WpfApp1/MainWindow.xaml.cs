using System;
using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using VisionMasterLite.Controls;
using VisionMasterLite.Models;
using VisionMasterLite.Operators;
using VisionMasterLite.ViewModels;

namespace WpfApp1
{
    /// <summary>
    /// MainWindow.xaml 的交互逻辑
    /// </summary>
    public partial class MainWindow : Window
    {
        private MainViewModel _viewModel;
        private readonly Dictionary<Guid, OperatorNode> _nodeMap = new Dictionary<Guid, OperatorNode>();
        private readonly List<ConnectionPathBinding> _connectionPaths = new List<ConnectionPathBinding>();

        private bool _isConnecting;
        private OperatorNode _sourceNode;
        private string _sourcePortName;
        private Path _previewConnectionPath;

        public MainWindow()
        {
            InitializeComponent();
            _viewModel = new MainViewModel();
            DataContext = _viewModel;
            ImageViewer.RoiCommitted += ImageViewer_RoiCommitted;
        }

        private void ImageViewer_RoiCommitted(object sender, RoiCommittedEventArgs e)
        {
            if (!(_viewModel.SelectedOperator is ROIOperator roiOperator))
            {
                return;
            }

            Rect roi = e.Roi;
            if (roi.IsEmpty || roi.Width <= 0 || roi.Height <= 0)
            {
                return;
            }

            roiOperator.X = Math.Max(0, (int)Math.Round(roi.X));
            roiOperator.Y = Math.Max(0, (int)Math.Round(roi.Y));
            roiOperator.Width = Math.Max(1, (int)Math.Round(roi.Width));
            roiOperator.Height = Math.Max(1, (int)Math.Round(roi.Height));
        }

        private void OperatorToolboxList_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            if (!(sender is ListBox listBox))
            {
                return;
            }

            if (!(listBox.SelectedItem is ListBoxItem listBoxItem))
            {
                return;
            }

            if (!(listBoxItem.Content is string operatorName))
            {
                return;
            }

            DragDrop.DoDragDrop(listBoxItem, operatorName, DragDropEffects.Copy);
        }

        private void FlowCanvas_DragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.StringFormat))
            {
                e.Effects = DragDropEffects.Copy;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }

            e.Handled = true;
        }

        private void FlowCanvas_Drop(object sender, DragEventArgs e)
        {
            if (!(sender is Canvas canvas))
            {
                return;
            }

            if (!e.Data.GetDataPresent(DataFormats.StringFormat))
            {
                return;
            }

            string operatorName = (string)e.Data.GetData(DataFormats.StringFormat);
            OperatorBase op = CreateOperator(operatorName);
            OperatorNode node = new OperatorNode
            {
                Data = op
            };
            node.PortClicked += OperatorNode_PortClicked;
            node.PreviewMouseLeftButtonDown += Node_PreviewMouseLeftButtonDown;
            node.MouseMove += Node_MouseMove;

            Point dropPosition = e.GetPosition(canvas);
            canvas.Children.Add(node);
            Canvas.SetLeft(node, dropPosition.X - (node.Width / 2));
            Canvas.SetTop(node, dropPosition.Y - (node.Height / 2));

            _viewModel.Nodes.Add(op);
            _nodeMap[op.Id] = node;
            _viewModel.SelectedOperator = op;
            RefreshConnectionPaths();
        }

        private void FlowCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource == FlowCanvas)
            {
                _viewModel.SelectedOperator = null;
            }
        }

        private void Node_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is OperatorNode node)
            {
                _viewModel.SelectedOperator = node.Data;
            }
        }

        private void BrowseImagePathButton_Click(object sender, RoutedEventArgs e)
        {
            if (!(_viewModel.SelectedOperator is ImageReadOperator imageReadOperator))
            {
                return;
            }

            OpenFileDialog dialog = new OpenFileDialog
            {
                Title = "选择图像文件",
                Filter = "图像文件|*.bmp;*.jpg;*.jpeg;*.png;*.tif;*.tiff|所有文件|*.*",
                CheckFileExists = true,
                Multiselect = false
            };

            if (dialog.ShowDialog(this) == true)
            {
                imageReadOperator.FilePath = dialog.FileName;
            }
        }

        private void ClearRoiButton_Click(object sender, RoutedEventArgs e)
        {
            if (!(_viewModel.SelectedOperator is ROIOperator roiOperator))
            {
                return;
            }

            roiOperator.X = 0;
            roiOperator.Y = 0;
            roiOperator.Width = 0;
            roiOperator.Height = 0;

            ImageViewer.CurrentROI = Rect.Empty;
        }

        private void FlowCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isConnecting)
            {
                RefreshConnectionPaths();
                return;
            }

            Point mousePoint = e.GetPosition(FlowCanvas);
            if (!TryGetSourcePortCenter(out Point sourcePoint))
            {
                return;
            }

            EnsurePreviewPath();
            UpdatePathGeometry(_previewConnectionPath, sourcePoint, mousePoint);
            RefreshConnectionPaths();
        }

        private void Node_MouseMove(object sender, MouseEventArgs e)
        {
            if (!(sender is OperatorNode))
            {
                return;
            }

            if (_isConnecting && TryGetSourcePortCenter(out Point sourcePoint))
            {
                EnsurePreviewPath();
                UpdatePathGeometry(_previewConnectionPath, sourcePoint, e.GetPosition(FlowCanvas));
            }

            RefreshConnectionPaths();
        }

        private void OperatorNode_PortClicked(object sender, PortClickedEventArgs e)
        {
            if (!(sender is OperatorNode node))
            {
                return;
            }

            if (e.IsOutputPort)
            {
                StartConnection(node, e.PortName);
                return;
            }

            if (!_isConnecting)
            {
                return;
            }

            CompleteConnection(node, e.PortName);
        }

        private void StartConnection(OperatorNode sourceNode, string sourcePortName)
        {
            _isConnecting = true;
            _sourceNode = sourceNode;
            _sourcePortName = sourcePortName;

            EnsurePreviewPath();
            if (TryGetSourcePortCenter(out Point sourcePoint))
            {
                UpdatePathGeometry(_previewConnectionPath, sourcePoint, sourcePoint);
            }
        }

        private void CompleteConnection(OperatorNode targetNode, string targetPortName)
        {
            if (!TryGetSourcePortCenter(out Point sourcePoint))
            {
                ClearPreviewConnection();
                return;
            }

            if (!targetNode.TryGetPortCenter(targetPortName, false, FlowCanvas, out Point targetPoint))
            {
                ClearPreviewConnection();
                return;
            }

            Connection connection = new Connection
            {
                SourceNodeId = _sourceNode.Data.Id,
                SourcePortName = _sourcePortName,
                TargetNodeId = targetNode.Data.Id,
                TargetPortName = targetPortName
            };

            _viewModel.Connections.Add(connection);

            Path path = CreateConnectionPath();
            UpdatePathGeometry(path, sourcePoint, targetPoint);
            FlowCanvas.Children.Insert(0, path);
            _connectionPaths.Add(new ConnectionPathBinding(connection, path));
            ClearPreviewConnection();
        }

        private bool TryGetSourcePortCenter(out Point point)
        {
            if (_sourceNode == null || string.IsNullOrWhiteSpace(_sourcePortName))
            {
                point = new Point();
                return false;
            }

            return _sourceNode.TryGetPortCenter(_sourcePortName, true, FlowCanvas, out point);
        }

        private void RefreshConnectionPaths()
        {
            foreach (ConnectionPathBinding binding in _connectionPaths)
            {
                if (!TryGetPortCenter(binding.Connection.SourceNodeId, binding.Connection.SourcePortName, true, out Point sourcePoint))
                {
                    continue;
                }

                if (!TryGetPortCenter(binding.Connection.TargetNodeId, binding.Connection.TargetPortName, false, out Point targetPoint))
                {
                    continue;
                }

                UpdatePathGeometry(binding.Path, sourcePoint, targetPoint);
            }
        }

        private bool TryGetPortCenter(Guid nodeId, string portName, bool isOutputPort, out Point center)
        {
            if (!_nodeMap.TryGetValue(nodeId, out OperatorNode node))
            {
                center = new Point();
                return false;
            }

            return node.TryGetPortCenter(portName, isOutputPort, FlowCanvas, out center);
        }

        private void EnsurePreviewPath()
        {
            if (_previewConnectionPath != null)
            {
                return;
            }

            _previewConnectionPath = CreateConnectionPath();
            FlowCanvas.Children.Insert(0, _previewConnectionPath);
        }

        private void ClearPreviewConnection()
        {
            _isConnecting = false;
            _sourceNode = null;
            _sourcePortName = null;

            if (_previewConnectionPath != null)
            {
                FlowCanvas.Children.Remove(_previewConnectionPath);
                _previewConnectionPath = null;
            }
        }

        private static Path CreateConnectionPath()
        {
            return new Path
            {
                Stroke = Brushes.Black,
                StrokeThickness = 2
            };
        }

        private static void UpdatePathGeometry(Path path, Point startPoint, Point endPoint)
        {
            path.Data = new LineGeometry(startPoint, endPoint);
        }

        private OperatorBase CreateOperator(string operatorName)
        {
            if (string.Equals(operatorName, "图像读取", StringComparison.Ordinal))
            {
                return new ImageReadOperator();
            }

            if (string.Equals(operatorName, "图像显示", StringComparison.Ordinal))
            {
                return new ImageShowOperator();
            }

            if (string.Equals(operatorName, "ROI裁剪", StringComparison.Ordinal))
            {
                return new ROIOperator();
            }

            CanvasOperator op = new CanvasOperator
            {
                Name = operatorName,
                Category = "基础"
            };

            op.Inputs.Add(new InputPort { Name = "In1" });
            op.Outputs.Add(new OutputPort { Name = "Out1" });
            return op;
        }

        private sealed class CanvasOperator : OperatorBase
        {
            public override void Execute(Dictionary<string, object> inputs)
            {
            }
        }

        private sealed class ConnectionPathBinding
        {
            public Connection Connection { get; }
            public Path Path { get; }

            public ConnectionPathBinding(Connection connection, Path path)
            {
                Connection = connection;
                Path = path;
            }
        }
    }
}
