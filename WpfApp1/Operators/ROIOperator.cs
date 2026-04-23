using System;
using System.Collections.Generic;
using OpenCvSharp;
using VisionMasterLite.Models;

namespace VisionMasterLite.Operators
{
    public class ROIOperator : OperatorBase
    {
        private const string ImageInputPortName = "Image";
        private const string RoiImageOutputPortName = "ROIImage";

        private int _x;
        private int _y;
        private int _width;
        private int _height;

        public int X
        {
            get => _x;
            set => SetProperty(ref _x, value);
        }

        public int Y
        {
            get => _y;
            set => SetProperty(ref _y, value);
        }

        public int Width
        {
            get => _width;
            set => SetProperty(ref _width, value);
        }

        public int Height
        {
            get => _height;
            set => SetProperty(ref _height, value);
        }

        public ROIOperator()
        {
            Name = "ROI裁剪";
            Category = "图像处理";

            Inputs.Add(new InputPort
            {
                Name = ImageInputPortName,
                DataType = typeof(Mat)
            });

            Outputs.Add(new OutputPort
            {
                Name = RoiImageOutputPortName,
                DataType = typeof(Mat)
            });
        }

        public override void Execute(Dictionary<string, object> inputs)
        {
            if (inputs == null)
            {
                throw new ArgumentNullException(nameof(inputs));
            }

            if (!inputs.TryGetValue(ImageInputPortName, out object imageObj))
            {
                throw new InvalidOperationException($"缺少输入端口数据: {ImageInputPortName}");
            }

            if (!(imageObj is Mat inputImage))
            {
                throw new InvalidCastException($"输入端口 {ImageInputPortName} 的数据类型必须是 Mat。");
            }

            if (inputImage.Empty())
            {
                throw new InvalidOperationException("输入图像为空，无法进行 ROI 裁剪。");
            }

            OutputPort outputPort = Outputs.Find(port => port != null && port.Name == RoiImageOutputPortName);
            if (outputPort == null)
            {
                throw new InvalidOperationException($"未找到输出端口: {RoiImageOutputPortName}");
            }

            // 默认行为：未配置 ROI 时直通原图，避免首次运行被 0,0,100,100 误裁剪。
            if (Width <= 0 || Height <= 0)
            {
                UpdateOutput(outputPort, inputImage.Clone());
                return;
            }

            if (X < 0 || Y < 0)
            {
                throw new InvalidOperationException("ROI 的 X 和 Y 不能为负数。");
            }

            if (X + Width > inputImage.Width || Y + Height > inputImage.Height)
            {
                throw new InvalidOperationException(
                    $"ROI 超出图像边界。图像大小: {inputImage.Width}x{inputImage.Height}, ROI: ({X}, {Y}, {Width}, {Height})");
            }

            Mat roiImage;
            Rect roiRect = new Rect(X, Y, Width, Height);
            try
            {
                using (Mat roiView = new Mat(inputImage, roiRect))
                {
                    roiImage = roiView.Clone();
                }
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("ROI 裁剪失败。", ex);
            }

            UpdateOutput(outputPort, roiImage);
        }

        private static void UpdateOutput(OutputPort outputPort, Mat newImage)
        {
            if (outputPort.Data is Mat oldRoiImage)
            {
                oldRoiImage.Dispose();
            }

            outputPort.Data = newImage;
        }
    }
}
