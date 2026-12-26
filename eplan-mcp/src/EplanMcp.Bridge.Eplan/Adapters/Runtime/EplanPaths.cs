using Eplan.EplApi.Base;

namespace EplanMcp.Bridge.Eplan.Adapters;

internal static class EplanPaths
{
    internal static string Substitute(string path, string projectPath) => PathMap.SubstitutePath(path);
}
