using System;
using System.IO;
using System.Reflection;
using System.Threading;

namespace BimTranslate.Shuwei
{
    /// <summary>
    /// 从插件所在目录解析程序集。当前插件为单文件 DLL（Core/UI 已编入同一程序集），
    /// 此解析器用于兜底未来新增的第三方依赖，避免宿主未探测插件子目录时出现 FileNotFoundException。
    /// </summary>
    internal static class PluginAssemblyResolver
    {
        private static int _registered;

        public static void Register()
        {
            if (Interlocked.Exchange(ref _registered, 1) != 0)
            {
                return;
            }

            AppDomain.CurrentDomain.AssemblyResolve += OnAssemblyResolve;
        }

        private static Assembly OnAssemblyResolve(object sender, ResolveEventArgs args)
        {
            try
            {
                var simpleName = new AssemblyName(args.Name).Name;
                if (string.IsNullOrEmpty(simpleName))
                {
                    return null;
                }

                var directory = Path.GetDirectoryName(typeof(PluginAssemblyResolver).Assembly.Location);
                if (string.IsNullOrEmpty(directory))
                {
                    return null;
                }

                var candidate = Path.Combine(directory, simpleName + ".dll");
                if (File.Exists(candidate))
                {
                    return Assembly.LoadFrom(candidate);
                }
            }
            catch (Exception)
            {
                // 解析失败时返回 null，交由运行时按默认策略处理。
            }

            return null;
        }
    }
}