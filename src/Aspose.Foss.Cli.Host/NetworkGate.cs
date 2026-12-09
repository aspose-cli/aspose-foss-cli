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

    // Nothing listens on the unspecified address: .NET refuses the connection before a packet leaves.
    private static readonly Uri Nowhere = new("http://0.0.0.0:9/");

    // One instance for the process, so an HttpClient an engine keeps across calls still reports here.
    private static readonly NetworkGate Instance = new();

    private readonly List<string> refused = [];

    public ICredentials? Credentials { get; set; }

    public static void Close()
    {
        lock (Instance.refused)
        {
            Instance.refused.Clear();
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
            if (!refused.Contains(origin))
            {
                refused.Add(origin);
            }
        }

        return Nowhere;
    }

    public bool IsBypassed(Uri host) => false;
}
