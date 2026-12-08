using System.Collections.Generic;

namespace FeshX.MotionBridge.Editor
{
    public enum DiagnosticSeverity
    {
        Info,
        Warning,
        Error
    }

    public sealed class Diagnostic
    {
        public DiagnosticSeverity Severity;
        public string Code;
        public string Path;
        public string Message;

        public override string ToString()
        {
            string location = string.IsNullOrEmpty(Path) ? string.Empty : Path + ": ";
            return "[" + Severity + "] " + Code + " " + location + Message;
        }
    }

    public sealed class DiagnosticBag : List<Diagnostic>
    {
        public bool HasErrors
        {
            get
            {
                for (int i = 0; i < Count; i++)
                {
                    if (this[i].Severity == DiagnosticSeverity.Error)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public int ErrorCount
        {
            get { return CountOf(DiagnosticSeverity.Error); }
        }

        public int WarningCount
        {
            get { return CountOf(DiagnosticSeverity.Warning); }
        }

        public void Error(string code, string path, string message)
        {
            Add(new Diagnostic
            {
                Severity = DiagnosticSeverity.Error,
                Code = code,
                Path = path,
                Message = message
            });
        }

        public void Warn(string code, string path, string message)
        {
            Add(new Diagnostic
            {
                Severity = DiagnosticSeverity.Warning,
                Code = code,
                Path = path,
                Message = message
            });
        }

        public void Info(string code, string path, string message)
        {
            Add(new Diagnostic
            {
                Severity = DiagnosticSeverity.Info,
                Code = code,
                Path = path,
                Message = message
            });
        }

        private int CountOf(DiagnosticSeverity severity)
        {
            int count = 0;
            for (int i = 0; i < Count; i++)
            {
                if (this[i].Severity == severity)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>稳定的诊断码。改动语义时新增码，不要复用旧码。</summary>
    public static class DiagnosticCodes
    {
        public const string BadJson = "MB0001";
        public const string BadFormat = "MB0002";
        public const string UnsupportedMajor = "MB0003";
        public const string NewerMinor = "MB0004";
        public const string MissingField = "MB0010";
        public const string WrongType = "MB0011";
        public const string BadNumber = "MB0012";
        public const string DuplicateId = "MB0020";
        public const string MissingReference = "MB0021";
        public const string ParentCycle = "MB0022";
        public const string ParentUnsupported = "MB0023";
        public const string UnsafePath = "MB0030";
        public const string MissingAsset = "MB0031";
        public const string AssetMismatch = "MB0032";
        public const string UnknownTrack = "MB0040";
        public const string BadSamples = "MB0041";
        public const string DuplicateOrder = "MB0050";
        public const string UnsupportedFeature = "MB0060";
        public const string SnapshotMismatch = "MB0070";
        public const string SequenceBudget = "MB0071";
        public const string ReferenceMismatch = "MB0072";
        public const string AccuracyMismatch = "MB0073";
        public const string ImportFailed = "MB0090";
    }
}
