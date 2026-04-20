using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;

namespace VisionMasterLite.Models
{
    public abstract class OperatorBase : ObservableObject
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public string Category { get; set; }
        public List<InputPort> Inputs { get; set; }
        public List<OutputPort> Outputs { get; set; }

        public OperatorBase()
        {
            Id = Guid.NewGuid();
            Inputs = new List<InputPort>();
            Outputs = new List<OutputPort>();
        }

        public abstract void Execute(Dictionary<string, object> inputs);
    }

    public class InputPort
    {
        public string Name { get; set; }
        public Type DataType { get; set; }
        public object Data { get; set; }

        public InputPort()
        {
        }
    }

    public class OutputPort
    {
        public string Name { get; set; }
        public Type DataType { get; set; }
        public object Data { get; set; }

        public OutputPort()
        {
        }
    }
}
