using System.Text.Json;
using System.Text.Json.Serialization;

namespace ProjectTrust.Shared;

/// <summary>
/// The one JSON setup for the SignalR payloads. The server, the app and the tests must all use it: a mismatch
/// (e.g. enums as strings on one side and numbers on the other) makes the receiving side silently drop the call.
/// </summary>
public static class HubJson
{
    public static void Configure(JsonSerializerOptions o)
    {
        o.AllowOutOfOrderMetadataProperties = true;           // GameViewDto's "$type" may come after other fields
        o.Converters.Add(new JsonStringEnumConverter());     // enums as names (reads numbers too)
    }
}
