using System;
using System.Threading.Tasks;
using Unity.Services.Core;
using UnityEngine;

namespace CoOpHorror.Voice
{
    // Starts Unity's services (rooms need them, voice shares them). While Vivox is not switched on for the project it
    // reports its missing address as an exception on every start, although nothing is wrong: only that one report is
    // turned into a plain line. Everything else is logged as it is.
    public static class VoiceServices
    {
        public static async Task StartAsync(InitializationOptions options)
        {
            var logger = Debug.unityLogger;
            var before = logger.logHandler;
            var quiet = new Quiet(before);
            logger.logHandler = quiet;
            try { await UnityServices.InitializeAsync(options); }
            finally { if (ReferenceEquals(logger.logHandler, quiet)) logger.logHandler = before; }
        }

        private sealed class Quiet : ILogHandler
        {
            private readonly ILogHandler inner;
            public Quiet(ILogHandler inner) => this.inner = inner;

            public void LogFormat(LogType type, UnityEngine.Object context, string format, params object[] args)
            {
                if (type == LogType.Exception && args != null && args.Length == 2 && args[0] as string == "[Vivox]"
                    && args[1]?.ToString() is { } words && words.Contains("null or empty"))
                {
                    inner.LogFormat(LogType.Log, context, "{0}", "Voice chat is not switched on for this project (Docs/VOICE.md).");
                    return;
                }
                inner.LogFormat(type, context, format, args);
            }

            public void LogException(Exception exception, UnityEngine.Object context) => inner.LogException(exception, context);
        }
    }
}
