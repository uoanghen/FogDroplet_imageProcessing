using NLog;
using FogDroplet_imageProcessing.Services;

namespace FogDroplet_imageProcessing.Data
{
    /// <summary>
    /// 基于 NLog 的日志服务实现
    /// </summary>
    public class NLogService : ILogService
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        public void Info(string message)
        {
            Logger.Info(message);
        }

        public void Warn(string message)
        {
            Logger.Warn(message);
        }

        public void Error(string message)
        {
            Logger.Error(message);
        }

        public void Error(string message, System.Exception ex)
        {
            Logger.Error(ex, message);
        }
    }
}