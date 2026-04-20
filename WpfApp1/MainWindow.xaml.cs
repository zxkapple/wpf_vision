using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using VisionMasterLite.Controls;
using VisionMasterLite.Models;
using VisionMasterLite.ViewModels;

namespace WpfApp1
{
    /// <summary>
    /// MainWindow.xaml 的交互逻辑
    /// </summary>
    public partial class MainWindow : Window
    {
        private MainViewModel _viewModel;

        public MainWindow()
        {
            InitializeComponent();
            _viewModel = new MainViewModel();
            DataContext = _viewModel;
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

            Point dropPosition = e.GetPosition(canvas);
            canvas.Children.Add(node);
            Canvas.SetLeft(node, dropPosition.X - (node.Width / 2));
            Canvas.SetTop(node, dropPosition.Y - (node.Height / 2));

            _viewModel.Nodes.Add(op);
        }

        private OperatorBase CreateOperator(string operatorName)
        {
            return new CanvasOperator
            {
                Name = operatorName,
                Category = "基础"
            };
        }

        private sealed class CanvasOperator : OperatorBase
        {
            public override void Execute(Dictionary<string, object> inputs)
            {
            }
        }
    }
}
