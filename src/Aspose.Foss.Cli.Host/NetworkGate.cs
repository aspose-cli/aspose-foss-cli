using System.Net;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Host;

/// <summary>
/// A proxy that refuses every connection. The engines reach the network only through
/// <see cref="HttpClient"/> and <see cref="WebRequest"/>, and both ask the default proxy first.
/// </summary>
internal sealed class NetworkGate : IWebProxy
{
    private const int Listed = 20;

    // SocketsHttpHandler catches exceptions thrown by IWebProxy and falls back to a direct connection, while
    // 0.0.0.0 routes to loopback on Linux/macOS. An unsupported proxy scheme fails in proxy validation before
    // any socket or DNS call on every platform.
    private static readonly Uri BlockedProxy = new("blocked://local/");

    // One instance for the process, so an HttpClient an engine keeps across calls still reports here.
    private static readonly NetworkGate Instance = new();

    private readonly List<string> refused = [];
    private readonly HashSet<string> seen = new(StringComparer.Ordinal);

    public ICredentials? Credentials { get; set; }

    public static void Close()
    {
        lock (Instance.refused)
        {
            Instance.refused.Clear();
            Instance.seen.Clear();
        }

        HttpClient.DefaultProxy = Instance;
#pragma warning disable SYSLIB0014 // An engine may still request through the older WebRequest, which has a default proxy of its own.
        WebRequest.DefaultWebProxy = Instance;
#pragma warning restore SYSLIB0014
    }

    /// <summary>The one <c>NETWORK_BLOCKED</c> warning, when anything was refused.</summary>
    public static IEnumerable<Warning> Blocked()
    {
        lock (Instance.refused)
        {
            if (Instance.refused.Count == 0)
            {
                return [];
            }

            string listed = string.Join(", ", Instance.refused.Take(Listed));
            string more = Instance.refused.Count > Listed ? $" and {Instance.refused.Count - Listed} more" : "";
            return [new Warning("NETWORK_BLOCKED", $"The CLI does not connect to the network; it refused {listed}{more}.")];
        }
    }

    public Uri GetProxy(Uri destination)
    {
        string origin = $"{destination.Scheme}://{destination.Host}:{destination.Port}";
        lock (refused)
        {
            if (seen.Add(origin))
            {
                refused.Add(origin);
            }
        }

        return BlockedProxy;
    }

    public bool IsBypassed(Uri host) => false;
}
