using System;
using System.IO;
using System.Reflection;
using System.Threading;

namespace BimTranslate.Revit
{
    /// <summary>从插件所在目录解析依赖程序集，兜底未来新增第三方依赖。</summary>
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
                // 解析失败时交由运行时处理。
            }

            return null;
        }
    }
}