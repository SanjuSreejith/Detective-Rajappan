using System;
using System.Collections.Generic;
using UnityEngine;

namespace InvestigationDesigner.Runtime
{
    public enum DiagnosticSeverity
    {
        Info = 0,
        Warning = 1,
        Error = 2
    }

    [Serializable]
    public struct InvestigationDiagnostic
    {
        public DiagnosticSeverity severity;
        public string code;
        public string assetOrId;
        public string message;
    }

    /// <summary>
    /// Collects and deduplicates runtime diagnostics so console warnings/errors
    /// are surfaced clearly with asset/ID context without per-frame flooding.
    /// </summary>
    public class InvestigationDiagnosticLog
    {
        private readonly List<InvestigationDiagnostic> entries = new List<InvestigationDiagnostic>();
        private readonly HashSet<string> emittedKeys = new HashSet<string>(StringComparer.Ordinal);

        public IReadOnlyList<InvestigationDiagnostic> Entries => entries;

        public void Clear()
        {
            entries.Clear();
            emittedKeys.Clear();
        }

        public void Log(DiagnosticSeverity severity, string code, string assetOrId, string message, bool emitToUnityConsole = true)
        {
            string dedupeKey = $"{severity}:{code}:{assetOrId}";
            if (!emittedKeys.Add(dedupeKey))
                return;

            var diag = new InvestigationDiagnostic
            {
                severity = severity,
                code = code,
                assetOrId = assetOrId,
                message = message
            };
            entries.Add(diag);

            if (!emitToUnityConsole)
                return;

            string formatted = $"[InvestigationRuntimeAdapter][{code}] ({assetOrId}) {message}";
            switch (severity)
            {
                case DiagnosticSeverity.Error:
                    Debug.LogError(formatted);
                    break;
                case DiagnosticSeverity.Warning:
                    Debug.LogWarning(formatted);
                    break;
                default:
                    Debug.Log(formatted);
                    break;
            }
        }
    }
}
