using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows.Input;
using VisionMasterLite.Engines;
using VisionMasterLite.Models;

namespace VisionMasterLite.ViewModels
{
    public class MainViewModel : ObservableObject
    {
        public ObservableCollection<OperatorBase> Nodes { get; set; }
        public ObservableCollection<Connection> Connections { get; set; }
        public ICommand RunCommand { get; }

        public MainViewModel()
        {
            Nodes = new ObservableCollection<OperatorBase>();
            Connections = new ObservableCollection<Connection>();
            RunCommand = new RelayCommand(RunProcess);
        }

        private void RunProcess()
        {
            ProcessFlow processFlow = new ProcessFlow
            {
                Nodes = new List<OperatorBase>(Nodes),
                Connections = new List<Connection>(Connections)
            };

            ProcessEngine engine = new ProcessEngine();
            engine.Execute(processFlow);
        }
    }
}
