// EPLAN 2.9 SP1 compatibility stub for generic eplan_api_try dispatch.
// All 134 structured MCP tools + eplan_action_run + 10 engineering tools operate natively on EPLAN 2.9.4.
#nullable enable
using Eplan.EplApi.DataModel;
using EplanMcp.Bridge.Core;
using EplanMcp.Contracts;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Eplan.Adapters;

internal static class ApiTryDispatch
{
    internal static object? Invoke(string signature, StorableObject target, JObject parameters, Func<JToken, string, object> resolve)
        => throw new BridgeErrorException(ErrorReason.CapabilityMissing, "Generic eplan_api_try dispatch is disabled on the EPLAN 2.9 SP1 bridge; use the dedicated structured eplan_* tools or eplan_action_run.");

    internal static object? Read(string group, StorableObject target, JObject parameters)
        => throw new BridgeErrorException(ErrorReason.CapabilityMissing, "Generic eplan_api_try dispatch is disabled on the EPLAN 2.9 SP1 bridge; use eplan_property_get or eplan_object_get.");

    internal static void Write(string group, StorableObject target, JObject parameters)
        => throw new BridgeErrorException(ErrorReason.CapabilityMissing, "Generic eplan_api_try dispatch is disabled on the EPLAN 2.9 SP1 bridge; use the dedicated structured write tools.");

    internal static object? LifecycleReadback(StorableObject obj) => null;
}

internal static class ApiTryHandleDispatch
{
    internal static string? Type(object? value) => null;
    internal static string? ReturnType(string signature) => null;
    internal static bool Compatible(object? value, string declaredType) => false;
    internal static object Box(object value) => value;
    internal static object? Owner(object value) => value;
    internal static object? Invoke(string signature, object target, JObject parameters, Func<JToken, string, object> resolve)
        => throw new BridgeErrorException(ErrorReason.CapabilityMissing, "Generic eplan_api_try handle dispatch is disabled on EPLAN 2.9 SP1.");
    internal static IEnumerable<object>? Elements(string signature, object? result) => null;
}

internal static class ApiTryEntryDispatch
{
    internal static object? Invoke(string signature, object? target, JObject parameters, Func<JToken, string, object> resolve)
        => throw new BridgeErrorException(ErrorReason.CapabilityMissing, "Generic eplan_api_try entry dispatch is disabled on EPLAN 2.9 SP1.");
    internal static object? Via(string type, string path, StorableObject target, JObject parameters, Action<IDisposable> own)
        => throw new BridgeErrorException(ErrorReason.CapabilityMissing, "Generic eplan_api_try entry dispatch is disabled on EPLAN 2.9 SP1.");
}
