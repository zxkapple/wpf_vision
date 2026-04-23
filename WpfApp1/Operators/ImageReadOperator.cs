using System;
using System.Collections.Generic;
using System.IO;
using OpenCvSharp;
using VisionMasterLite.Models;

namespace VisionMasterLite.Operators
{
    public class ImageReadOperator : OperatorBase
    {
        private const string ImageOutputPortName = "Image";
        private string _filePath;

        public string FilePath
        {
            get => _filePath;
            set => SetProperty(ref _filePath, value);
        }

        public ImageReadOperator()
        {
            Name = "图像读取";
            Category = "图像输入";

            Outputs.Add(new OutputPort
            {
                Name = ImageOutputPortName,
                DataType = typeof(Mat)
            });
        }

        public override void Execute(Dictionary<string, object> inputs)
        {
            if (string.IsNullOrWhiteSpace(FilePath))
            {
                throw new InvalidOperationException("FilePath 不能为空。");
            }

            if (!File.Exists(FilePath))
            {
                throw new FileNotFoundException($"图像文件不存在: {FilePath}", FilePath);
            }

            Mat image;
            try
            {
                image = Cv2.ImRead(FilePath, ImreadModes.Color);
            }
            catch (TypeInitializationException ex)
            {
                string reason = ex.InnerException?.Message ?? ex.Message;
                throw new InvalidOperationException(
                    "OpenCvSharp 初始化失败，通常是 OpenCvSharpExtern.dll 与进程位数不匹配（x86/x64）或本机运行库缺失。"
                    + $" 详细信息: {reason}",
                    ex);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"读取图像失败: {FilePath}", ex);
            }

            if (image == null || image.Empty())
            {
                image?.Dispose();
                throw new InvalidOperationException($"图像为空或格式不受支持: {FilePath}");
            }

            OutputPort imagePort = Outputs.Find(port => port != null && port.Name == ImageOutputPortName);
            if (imagePort == null)
            {
                image.Dispose();
                throw new InvalidOperationException($"未找到输出端口: {ImageOutputPortName}");
            }

            if (imagePort.Data is Mat oldImage)
            {
                oldImage.Dispose();
            }

            imagePort.Data = image;
        }
    }
}
