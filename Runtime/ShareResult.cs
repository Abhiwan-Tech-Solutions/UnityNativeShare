namespace OpenNativeShare
{
    /// <summary>Outcome of a share operation.</summary>
    public enum ShareResult
    {
        /// <summary>Share UI was shown, but the platform cannot tell what the user did
        /// (also used by the Editor fallback).</summary>
        Unknown = 0,
        /// <summary>The user picked a target / the content was shared.</summary>
        Shared = 1,
        /// <summary>The user dismissed the share UI (not reported on every platform).</summary>
        NotShared = 2,
        /// <summary>Sharing is not available on this platform.</summary>
        NotSupported = 3,
        /// <summary>Something went wrong (bad input, native error...).</summary>
        Failed = 4
    }

    /// <param name="result">What happened.</param>
    /// <param name="target">Name / package of the chosen app when the platform provides it, otherwise empty.</param>
    public delegate void ShareCallback(ShareResult result, string target);
}
