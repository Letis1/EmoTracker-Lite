using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;

namespace EmoTracker.Data.Debugging
{
    public sealed class DapMessage
    {
        [JsonProperty("seq")]
        public int Seq { get; set; }

        [JsonProperty("type")]
        public string Type { get; set; }

        [JsonProperty("command", NullValueHandling = NullValueHandling.Ignore)]
        public string Command { get; set; }

        [JsonProperty("arguments", NullValueHandling = NullValueHandling.Ignore)]
        public JObject Arguments { get; set; }

        [JsonProperty("request_seq", NullValueHandling = NullValueHandling.Ignore)]
        public int? RequestSeq { get; set; }

        [JsonProperty("success", NullValueHandling = NullValueHandling.Ignore)]
        public bool? Success { get; set; }

        [JsonProperty("message", NullValueHandling = NullValueHandling.Ignore)]
        public string Message { get; set; }

        [JsonProperty("body", NullValueHandling = NullValueHandling.Ignore)]
        public JObject Body { get; set; }

        [JsonProperty("event", NullValueHandling = NullValueHandling.Ignore)]
        public string Event { get; set; }
    }

    public sealed class DapSource
    {
        [JsonProperty("name", NullValueHandling = NullValueHandling.Ignore)]
        public string Name { get; set; }

        [JsonProperty("path", NullValueHandling = NullValueHandling.Ignore)]
        public string Path { get; set; }

        [JsonProperty("sourceReference", NullValueHandling = NullValueHandling.Ignore)]
        public int? SourceReference { get; set; }
    }

    public sealed class DapBreakpoint
    {
        [JsonProperty("id", NullValueHandling = NullValueHandling.Ignore)]
        public int? Id { get; set; }

        [JsonProperty("verified")]
        public bool Verified { get; set; }

        [JsonProperty("line", NullValueHandling = NullValueHandling.Ignore)]
        public int? Line { get; set; }

        [JsonProperty("source", NullValueHandling = NullValueHandling.Ignore)]
        public DapSource Source { get; set; }

        [JsonProperty("message", NullValueHandling = NullValueHandling.Ignore)]
        public string Message { get; set; }
    }

    public sealed class DapThread
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }
    }

    public sealed class DapStackFrame
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("source", NullValueHandling = NullValueHandling.Ignore)]
        public DapSource Source { get; set; }

        [JsonProperty("line")]
        public int Line { get; set; }

        [JsonProperty("column")]
        public int Column { get; set; }

        [JsonProperty("presentationHint", NullValueHandling = NullValueHandling.Ignore)]
        public string PresentationHint { get; set; }
    }

    public sealed class DapScope
    {
        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("variablesReference")]
        public int VariablesReference { get; set; }

        [JsonProperty("expensive")]
        public bool Expensive { get; set; }

        [JsonProperty("presentationHint", NullValueHandling = NullValueHandling.Ignore)]
        public string PresentationHint { get; set; }
    }

    public sealed class DapVariable
    {
        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("value")]
        public string Value { get; set; }

        [JsonProperty("type", NullValueHandling = NullValueHandling.Ignore)]
        public string Type { get; set; }

        [JsonProperty("variablesReference")]
        public int VariablesReference { get; set; }

        [JsonProperty("namedVariables", NullValueHandling = NullValueHandling.Ignore)]
        public int? NamedVariables { get; set; }

        [JsonProperty("indexedVariables", NullValueHandling = NullValueHandling.Ignore)]
        public int? IndexedVariables { get; set; }

        [JsonProperty("presentationHint", NullValueHandling = NullValueHandling.Ignore)]
        public JObject PresentationHint { get; set; }
    }

    public static class DapStopReason
    {
        public const string Step = "step";
        public const string Breakpoint = "breakpoint";
        public const string Exception = "exception";
        public const string Pause = "pause";
        public const string Entry = "entry";
    }
}
