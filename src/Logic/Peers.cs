using System.Collections.Generic;

namespace QolCraft;

// NGO supplies the sender identity. A repeated Hello must never reset its sequence.
internal sealed class Peers
{
    readonly Dictionary<ulong, int> lastAccepted = new();
    public int Count => lastAccepted.Count;
    public bool Hello(ulong sender, string offered, string expected)
    {
        if (offered != expected)
        {
            Disconnect(sender);
            return false;
        }
        if (!lastAccepted.ContainsKey(sender)) lastAccepted.Add(sender, 0);
        return true;
    }
    public bool Accept(ulong sender, Packet packet)
    {
        if (packet.Kind != Kind.Deposit && packet.Kind != Kind.SetLock) return false;
        if (!lastAccepted.TryGetValue(sender, out int last) || packet.Serial <= last) return false;
        lastAccepted[sender] = packet.Serial;
        return true;
    }
    public void Disconnect(ulong sender) => lastAccepted.Remove(sender);
    public void Clear() => lastAccepted.Clear();
}
