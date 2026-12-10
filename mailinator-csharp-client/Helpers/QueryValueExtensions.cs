namespace mailinator_csharp_client.Helpers
{
    /// <summary>Formats values for query strings as the Mailinator OpenAPI specification defines them.</summary>
    internal static class QueryValueExtensions
    {
        /// <summary>
        /// Returns "true" or "false". <see cref="bool.ToString()"/> returns "True" or "False"; the API
        /// currently accepts both, but the specification defines these parameters as booleans.
        /// </summary>
        internal static string ToQueryValue(this bool value)
        {
            return value ? "true" : "false";
        }
    }
}
