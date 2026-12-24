using System;
using System.IO;
using System.Text;

namespace BimTranslate.Core.Diagnostics
{
    /// <summary>插件诊断日志：写入 %LocalAppData%\BimTranslate\logs，便于现场排查启动/运行异常。</summary>
    public static class ErrorLog
    {
        public static string LogDirectory
        {
            get
            {
                var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (string.IsNullOrEmpty(root))
                {
                    root = Path.GetTempPath();
                }

                return Path.Combine(root, "BimTranslate", "logs");
            }
        }

        public static string Write(string component, string message, Exception exception)
        {
            try
            {
                var directory = LogDirectory;
                Directory.CreateDirectory(directory);
                var safeComponent = string.IsNullOrEmpty(component) ? "plugin" : component;
                var path = Path.Combine(directory, safeComponent + ".log");
                var builder = new StringBuilder();
                builder.AppendLine("[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + message);
                if (exception != null)
                {
                    builder.AppendLine(exception.ToString());
                }

                File.AppendAllText(path, builder.ToString(), new UTF8Encoding(false));
                return path;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static string Describe(Exception exception)
        {
            if (exception == null)
            {
                return string.Empty;
            }

            var builder = new StringBuilder();
            var current = exception;
            var depth = 0;
            while (current != null && depth < 6)
            {
                if (depth > 0)
                {
                    builder.Append(" → ");
                }

                builder.Append(current.GetType().Name).Append(": ").Append(current.Message);
                current = current.InnerException;
                depth++;
            }

            return builder.ToString();
        }
    }
}