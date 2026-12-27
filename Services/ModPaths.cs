using System.Reflection;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Server;

namespace MassivesoftCore.Services;

[Injectable(InjectionType.Singleton)]
public class ModPaths(ModHelper modHelper)
{
    public string ModPath { get; } = modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());
}
