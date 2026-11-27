using System;
using System.Collections.Generic;
using nadena.dev.ndmf;
using nadena.dev.ndmf.localization;

namespace Softform.Ndmf
{
    /// <summary>NDMF error whose title is the message itself (English only until localization lands in a later phase).</summary>
    internal sealed class SoftformError : SimpleError
    {
        const string Prefix = "softform|";

        // The lookup must return something different from the key, and null for the description/hint keys.
        static readonly Localizer Loc = new Localizer("en-US", () => new List<(string, Func<string, string>)>
        {
            ("en-US", key => key.StartsWith(Prefix, StringComparison.Ordinal) && !key.EndsWith(":description", StringComparison.Ordinal)
                && !key.EndsWith(":hint", StringComparison.Ordinal) ? key.Substring(Prefix.Length) : null),
        });

        readonly string _message;
        readonly ErrorSeverity _severity;

        public SoftformError(ErrorSeverity severity, string message)
        {
            _severity = severity;
            _message = message;
        }

        public override Localizer Localizer => Loc;
        public override string TitleKey => Prefix + _message;
        public override ErrorSeverity Severity => _severity;

        internal static void Report(IssueLevel level, string message)
        {
            var severity = level == IssueLevel.Error ? ErrorSeverity.Error
                : level == IssueLevel.Warning ? ErrorSeverity.NonFatal
                : ErrorSeverity.Information;
            ErrorReport.ReportError(new SoftformError(severity, message));
        }
    }
}
