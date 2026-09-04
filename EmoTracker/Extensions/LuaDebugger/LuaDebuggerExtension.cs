using EmoTracker.Core;
using EmoTracker.Data.Debugging;
using Newtonsoft.Json.Linq;
using Serilog;
using System;

namespace EmoTracker.Extensions.LuaDebugger
{
    public class LuaDebuggerExtension : ObservableObject, IExtension
    {
        const int DefaultPort = 27126;

        public string Name => "Lua Debugger";
        public string UID => "emotracker_lua_debugger";
        public int Priority => -490;

        private bool mbActive;
        public bool Active
        {
            get => mbActive;
            private set => SetProperty(ref mbActive, value);
        }

        private string mStatusText = "Stopped";
        public string StatusText
        {
            get => mStatusText;
            private set => SetProperty(ref mStatusText, value);
        }

        public object StatusBarControl => null;

        LuaDebugServer mServer;

        public void Start()
        {
            if (!UserDirectory.IsDevMode)
                return;

            try
            {
                int port = DefaultPort;
                string portEnv = Environment.GetEnvironmentVariable("EMOTRACKER_DAP_PORT");
                if (!string.IsNullOrEmpty(portEnv) && int.TryParse(portEnv, out int envPort))
                    port = envPort;

                LuaDebuggee.Sink = msg => Log.Information(msg);

                mServer = new LuaDebugServer(port);
                mServer.Start();
                Active = true;
                StatusText = $"Listening on port {port}";
                Log.Information("[LuaDbg] DAP server listening on port {Port}", port);
                if (LuaDebuggee.sTrace)
                    Log.Information("[LuaDbg] EMOTRACKER_DAP_TRACE is on — verbose tracing enabled");
            }
            catch (Exception ex)
            {
                Active = false;
                StatusText = $"Error: {ex.Message}";
                Log.Error(ex, "[LuaDbg] Failed to start DAP server");
            }
        }

        public void Stop()
        {
            try { mServer?.Stop(); } catch { }
            mServer = null;
            Active = false;
            StatusText = "Stopped";
        }

        public JToken SerializeToJson() => null;
        public bool DeserializeFromJson(JToken token) => true;
    }
}
