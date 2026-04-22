using System;
using System.Collections.Generic;
using VisionMasterLite.Models;

namespace VisionMasterLite.Engines
{
    public class ProcessEngine
    {
        public void Execute(ProcessFlow processFlow)
        {
            if (processFlow == null)
            {
                throw new ArgumentNullException(nameof(processFlow));
            }

            List<OperatorBase> nodes = processFlow.Nodes ?? throw new InvalidOperationException("流程节点集合不能为空。");
            List<Connection> connections = processFlow.Connections ?? throw new InvalidOperationException("流程连线集合不能为空。");

            Dictionary<Guid, OperatorBase> nodeMap = new Dictionary<Guid, OperatorBase>();
            Dictionary<Guid, int> inDegree = new Dictionary<Guid, int>();
            Dictionary<Guid, List<Connection>> outgoingConnections = new Dictionary<Guid, List<Connection>>();
            Dictionary<Guid, List<Connection>> incomingConnections = new Dictionary<Guid, List<Connection>>();

            foreach (OperatorBase node in nodes)
            {
                if (node == null)
                {
                    throw new InvalidOperationException("流程中存在空节点。");
                }

                if (nodeMap.ContainsKey(node.Id))
                {
                    throw new InvalidOperationException("流程中存在重复的节点 Id。");
                }

                nodeMap[node.Id] = node;
                inDegree[node.Id] = 0;
                outgoingConnections[node.Id] = new List<Connection>();
                incomingConnections[node.Id] = new List<Connection>();
            }

            foreach (Connection connection in connections)
            {
                if (connection == null)
                {
                    throw new InvalidOperationException("流程中存在空连线。");
                }

                if (!nodeMap.ContainsKey(connection.SourceNodeId) || !nodeMap.ContainsKey(connection.TargetNodeId))
                {
                    throw new InvalidOperationException("连线引用了不存在的节点。");
                }

                outgoingConnections[connection.SourceNodeId].Add(connection);
                incomingConnections[connection.TargetNodeId].Add(connection);
                inDegree[connection.TargetNodeId]++;
            }

            Queue<Guid> zeroInDegreeQueue = new Queue<Guid>();
            foreach (KeyValuePair<Guid, int> pair in inDegree)
            {
                if (pair.Value == 0)
                {
                    zeroInDegreeQueue.Enqueue(pair.Key);
                }
            }

            List<Guid> sortedNodeIds = new List<Guid>();
            while (zeroInDegreeQueue.Count > 0)
            {
                Guid currentId = zeroInDegreeQueue.Dequeue();
                sortedNodeIds.Add(currentId);

                List<Connection> outs = outgoingConnections[currentId];
                for (int i = 0; i < outs.Count; i++)
                {
                    Connection connection = outs[i];
                    inDegree[connection.TargetNodeId]--;
                    if (inDegree[connection.TargetNodeId] == 0)
                    {
                        zeroInDegreeQueue.Enqueue(connection.TargetNodeId);
                    }
                }
            }

            if (sortedNodeIds.Count != nodes.Count)
            {
                throw new InvalidOperationException("流程存在环路，无法执行。");
            }

            for (int i = 0; i < sortedNodeIds.Count; i++)
            {
                Guid nodeId = sortedNodeIds[i];
                OperatorBase node = nodeMap[nodeId];
                Dictionary<string, object> inputs = new Dictionary<string, object>();

                List<Connection> ins = incomingConnections[nodeId];
                for (int j = 0; j < ins.Count; j++)
                {
                    Connection connection = ins[j];
                    OperatorBase sourceNode = nodeMap[connection.SourceNodeId];

                    OutputPort sourcePort = FindOutputPort(sourceNode, connection.SourcePortName);
                    InputPort targetPort = FindInputPort(node, connection.TargetPortName);

                    targetPort.Data = sourcePort.Data;
                    inputs[targetPort.Name] = sourcePort.Data;
                }

                try
                {
                    node.Execute(inputs);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException($"节点执行失败: {node.Name}", ex);
                }
            }
        }

        private static OutputPort FindOutputPort(OperatorBase node, string portName)
        {
            if (node.Outputs == null)
            {
                throw new InvalidOperationException($"节点 {node.Name} 的输出端口集合为空。");
            }

            for (int i = 0; i < node.Outputs.Count; i++)
            {
                OutputPort port = node.Outputs[i];
                if (port != null && string.Equals(port.Name, portName, StringComparison.Ordinal))
                {
                    return port;
                }
            }

            throw new InvalidOperationException($"节点 {node.Name} 未找到输出端口: {portName}");
        }

        private static InputPort FindInputPort(OperatorBase node, string portName)
        {
            if (node.Inputs == null)
            {
                throw new InvalidOperationException($"节点 {node.Name} 的输入端口集合为空。");
            }

            for (int i = 0; i < node.Inputs.Count; i++)
            {
                InputPort port = node.Inputs[i];
                if (port != null && string.Equals(port.Name, portName, StringComparison.Ordinal))
                {
                    return port;
                }
            }

            throw new InvalidOperationException($"节点 {node.Name} 未找到输入端口: {portName}");
        }
    }
}
