using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Management.Automation;

namespace MyNewProject
{
    public class MyNewProjectAlc : AssemblyLoadContext
    {
        private static readonly MyNewProjectAlc s_alc = new(
            Path.Combine(
                Path.GetDirectoryName(typeof(MyNewProjectAlc).Assembly.Location),
                "Dependencies"));

        private readonly string _dependencyFolder;

        private MyNewProjectAlc(string folder)
            : base("MyNewProjectALC", isCollectible: false)
        {
            _dependencyFolder = folder;
        }

        protected override Assembly Load(AssemblyName assemblyName)
        {
            string path = Path.Combine(_dependencyFolder, assemblyName.Name) + ".dll";

            if (File.Exists(path))
            {
                return LoadFromAssemblyPath(path);
            }

            return null;
        }

        internal static Assembly ResolvingHandler(AssemblyLoadContext context, AssemblyName name)
        {
            if (name.FullName.Equals(
                    "SharedDependency, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null",
                    StringComparison.OrdinalIgnoreCase))
            {
                return s_alc.LoadFromAssemblyName(name);
            }

            return null;
        }
    }

    public class ModuleInit : IModuleAssemblyInitializer, IModuleAssemblyCleanup
    {
        public void OnImport()
        {
            AssemblyLoadContext.Default.Resolving += MyNewProjectAlc.ResolvingHandler;
        }

        public void OnRemove(PSModuleInfo module)
        {
            AssemblyLoadContext.Default.Resolving -= MyNewProjectAlc.ResolvingHandler;
        }
    }
}
