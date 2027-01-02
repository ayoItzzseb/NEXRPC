using System;

namespace CustomRPC
{
    /// <summary>
    /// Normalizes optional HTTP(S) URLs used by Rich Presence and browser links.
    /// Scheme-less legacy values are interpreted as HTTPS.
    /// </summary>
    internal static class HttpUrlValidator
    {
        internal static bool TryNormalize(string value, int maximumLength, out string normalized)
        {
            normalized = string.Empty;

            if (string.IsNullOrWhiteSpace(value))
                return true;

            if (maximumLength <= 0)
                return false;

            foreach (char character in value)
            {
                if (char.IsControl(character) || character == '\\')
                    return false;
            }

            string input = value.Trim();
            int colon = input.IndexOf(':');
            int delimiter = input.IndexOfAny(new[] { '/', '?', '#' });
            bool hasScheme = colon > 0 && (delimiter < 0 || colon < delimiter)
                && Uri.CheckSchemeName(input.Substring(0, colon));

            // A hostname followed by a numeric port (for example localhost:8080) is
            // a legacy scheme-less URL, not an explicit URI scheme.
            if (hasScheme && IsNumericPortSuffix(input.Substring(colon + 1)))
                hasScheme = false;

            string candidate;
            if (hasScheme)
            {
                string scheme = input.Substring(0, colon);
                if (!scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                    && !scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                    return false;

                if (input.Length <= colon + 2 || input[colon + 1] != '/' || input[colon + 2] != '/')
                    return false;
                if (input.Length <= colon + 3 || input[colon + 3] == '/' || input[colon + 3] == '?'
                    || input[colon + 3] == '#' || char.IsWhiteSpace(input[colon + 3]))
                    return false;

                candidate = input;
            }
            else
            {
                candidate = input.StartsWith("//", StringComparison.Ordinal)
                    ? "https:" + input
                    : "https://" + input;
            }

            Uri uri;
            if (!Uri.TryCreate(candidate, UriKind.Absolute, out uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                || string.IsNullOrWhiteSpace(uri.Host)
                || !string.IsNullOrEmpty(uri.UserInfo))
                return false;

            try
            {
                var builder = new UriBuilder(uri) { Host = uri.IdnHost };
                string result = builder.Uri.AbsoluteUri;
                if (result.Length > maximumLength)
                    return false;

                normalized = result;
                return true;
            }
            catch (UriFormatException)
            {
                return false;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        private static bool IsNumericPortSuffix(string suffix)
        {
            int end = 0;
            while (end < suffix.Length && char.IsDigit(suffix[end]))
                end++;

            if (end == 0)
                return false;

            if (end == suffix.Length)
                return true;

            return suffix[end] == '/' || suffix[end] == '?' || suffix[end] == '#';
        }
    }
}
