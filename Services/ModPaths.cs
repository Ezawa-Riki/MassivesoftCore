// Resolves the installation directory independently of the server's working directory.

using System.Reflection;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Server;

namespace MassivesoftCore.Services;

/// <summary>Exposes paths relative to the running MassivesoftCore assembly.</summary>
/// <param name="modHelper">Resolves the mod directory for the executing assembly.</param>
[Injectable(InjectionType.Singleton)]
public class ModPaths(ModHelper modHelper)
{
    /// <summary>Absolute directory SPT resolved for this mod.</summary>
    public string ModPath { get; } = modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());
}
