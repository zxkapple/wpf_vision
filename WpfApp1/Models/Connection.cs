using System;
using System.Collections.Generic;

namespace VisionMasterLite.Models
{
    public class Connection
    {
        public Guid Id { get; set; }
        public Guid SourceNodeId { get; set; }
        public string SourcePortName { get; set; }
        public Guid TargetNodeId { get; set; }
        public string TargetPortName { get; set; }

        public Connection()
        {
            Id = Guid.NewGuid();
        }
    }

    public class ProcessFlow
    {
        public string Name { get; set; }
        public List<OperatorBase> Nodes { get; set; }
        public List<Connection> Connections { get; set; }

        public ProcessFlow()
        {
            Nodes = new List<OperatorBase>();
            Connections = new List<Connection>();
        }
    }
}
