using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media.Imaging;
using OpenCvSharp;
using OpenCvSharp.WpfExtensions;
using VisionMasterLite.Models;
using VisionMasterLite.ViewModels;

namespace VisionMasterLite.Operators
{
    public class ImageShowOperator : OperatorBase
    {
        private const string ImageInputPortName = "Image";

        public ImageShowOperator()
        {
            Name = "图像显示";
            Category = "图像输出";

            Inputs.Add(new InputPort
            {
                Name = ImageInputPortName,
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

            if (!(imageObj is Mat image))
            {
                throw new InvalidCastException($"输入端口 {ImageInputPortName} 的数据类型必须是 Mat。");
            }

            if (image.Empty())
            {
                throw new InvalidOperationException("输入图像为空，无法显示。");
            }

            BitmapSource bitmapSource;
            try
            {
                bitmapSource = BitmapSourceConverter.ToBitmapSource(image);
                bitmapSource.Freeze();
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("Mat 转换为 BitmapSource 失败。", ex);
            }

            Application app = Application.Current;
            if (app == null)
            {
                throw new InvalidOperationException("当前应用程序上下文不可用，无法显示图像。");
            }

            MainViewModel viewModel = null;
            app.Dispatcher.Invoke(() =>
            {
                viewModel = app.MainWindow?.DataContext as MainViewModel;
            });

            if (viewModel == null)
            {
                throw new InvalidOperationException("主窗口 DataContext 不是 MainViewModel，无法显示图像。");
            }

            app.Dispatcher.BeginInvoke(new Action(() =>
            {
                viewModel.DisplayImage = bitmapSource;
                viewModel.DisplayImageInfo = $"{image.Width} x {image.Height}";
            }));
        }
    }
}
