using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using VisionMasterLite.Models;

namespace VisionMasterLite.ViewModels
{
    public class MainViewModel : ObservableObject
    {
        public ObservableCollection<OperatorBase> Nodes { get; set; }

        public MainViewModel()
        {
            Nodes = new ObservableCollection<OperatorBase>();
        }
    }
}
