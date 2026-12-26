using System;
using System.Reflection;
using Eplan.EplApi.DataModel;

namespace EplanEngineering.Runtime
{
    internal static class Eplan29CompatExtensions
    {
        private static readonly PropertyInfo ReportBlockFunctionsProp =
            typeof(ReportBlock).GetProperty("Functions", BindingFlags.Public | BindingFlags.Instance);

        public static Function[] SubFunctionsCompat(this ReportBlock block)
        {
            if (block == null) return new Function[0];
            if (ReportBlockFunctionsProp != null)
            {
                var val = ReportBlockFunctionsProp.GetValue(block, null) as Function[];
                if (val != null) return val;
            }
            // In EPLAN 2.9.4, ReportBlock exposes Placements / Pages via parent page rather than Functions directly
            return new Function[0];
        }
    }
}
