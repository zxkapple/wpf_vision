using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;
using VisionMasterLite.Engines;
using VisionMasterLite.Models;

namespace VisionMasterLite.ViewModels
{
    public class MainViewModel : ObservableObject
    {
        private ImageSource _displayImage;
        private string _displayImageInfo = "未显示图像";
        private OperatorBase _selectedOperator;

        public ObservableCollection<OperatorBase> Nodes { get; set; }
        public ObservableCollection<Connection> Connections { get; set; }
        public ICommand RunCommand { get; }
        public ICommand ClearDisplayCommand { get; }
        public ImageSource DisplayImage
        {
            get => _displayImage;
            set => SetProperty(ref _displayImage, value);
        }

        public string DisplayImageInfo
        {
            get => _displayImageInfo;
            set => SetProperty(ref _displayImageInfo, value);
        }

        public OperatorBase SelectedOperator
        {
            get => _selectedOperator;
            set => SetProperty(ref _selectedOperator, value);
        }

        public MainViewModel()
        {
            Nodes = new ObservableCollection<OperatorBase>();
            Connections = new ObservableCollection<Connection>();
            RunCommand = new AsyncRelayCommand(RunProcessAsync);
            ClearDisplayCommand = new RelayCommand(ClearDisplay);
        }

        private async Task RunProcessAsync()
        {
            try
            {
                ProcessFlow processFlow = new ProcessFlow
                {
                    Nodes = new List<OperatorBase>(Nodes),
                    Connections = new List<Connection>(Connections)
                };

                ProcessEngine engine = new ProcessEngine();
                await Task.Run(() => engine.Execute(processFlow));
            }
            catch (Exception ex)
            {
                string message = ex.InnerException?.Message ?? ex.Message;
                MessageBox.Show(message, "运行失败", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void ClearDisplay()
        {
            DisplayImage = null;
            DisplayImageInfo = "未显示图像";
        }
    }
}
