using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace QolCraft;

internal enum Role { Excluded, CommunalStorage, ProducerOutput }
internal enum Supply { None, Water, Food, Oxygen, Purify }
internal sealed class Item
{
    public int Id, Quality;
    public string Group;
    public Supply Supply;
    public bool Protected;
}
internal sealed class Bin
{
    public int Id, Capacity;
    public Role Role;
    public float Distance;
    public List<Item> Items = new();
}
internal sealed class Outcome
{
    public int Deposited, Restocked, Busy;
    public bool PackFull;
    public int Unmatched;
    public Dictionary<string, int> Full = new(), Low = new();
    public string Summary(Func<string, string> groupName)
    {
        var clauses = new List<string>();
        if (Deposited > 0) clauses.Add($"Deposited {Deposited}");
        foreach (var pair in Full)
        {
            var name = groupName(pair.Key);
            if (string.IsNullOrWhiteSpace(name) || name == pair.Key && name.Any(char.IsDigit)) name = "item";
            clauses.Add($"Full: {name} ×{pair.Value}");
        }
        if (Restocked > 0) clauses.Add($"Restocked {Restocked}");
        foreach (var pair in Low) clauses.Add($"Low: {pair.Key} ×{pair.Value}");
        if (PackFull) clauses.Add("Backpack full");
        if (Busy > 0) clauses.Add($"Busy: {Busy}");
        if (Unmatched > 0) clauses.Add($"No match: {Unmatched}");
        return clauses.Count == 0 ? "Nothing to move" : string.Join(" · ", clauses);
    }

    public static string HudText(string summary)
    {
        const int limit = 36;
        var elements = StringInfo.ParseCombiningCharacters(summary);
        if (elements.Length <= limit) return summary;
        string prefix = summary.Substring(0, elements[limit - 1]);
        int separator = prefix.LastIndexOf(" · ", StringComparison.Ordinal);
        return (separator > 0 ? prefix.Substring(0, separator) : prefix.TrimEnd()) + "…";
    }
}
internal static class Stock
{
    static readonly Regex Private = new(@"\bprivate\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    public static bool IsPrivate(string name) => name != null && Private.IsMatch(name);

    // The adapter must commit each move before returning true. Subsequent capacity and
    // shortage decisions therefore account for rejected native inventory operations.
    public static Outcome Run(Bin pack, IEnumerable<Bin> nearby, IReadOnlyDictionary<Supply, int> targets,
        bool restock, Func<int, int, int, bool> transfer)
    {
        var result = new Outcome();
        var bins = nearby.Where(b => b.Role != Role.Excluded).OrderBy(b => b.Distance).ThenBy(b => b.Id).ToList();
        var keep = new HashSet<int>(pack.Items.Where(i => i.Protected).Select(i => i.Id));
        foreach (var target in targets)
        {
            var carried = pack.Items.Where(i => i.Supply == target.Key);
            foreach (var i in carried.Where(i => !i.Protected).OrderByDescending(i => i.Quality)
                .ThenBy(i => i.Id).Take(Math.Max(0, target.Value - carried.Count(i => i.Protected)))) keep.Add(i.Id);
        }
        bool Move(Bin from, Bin to, Item i)
        {
            if (!transfer(from.Id, to.Id, i.Id)) return false;
            from.Items.Remove(i);
            to.Items.Add(i);
            return true;
        }
        var matching = bins.Where(b => b.Role == Role.CommunalStorage)
            .SelectMany(b => b.Items.Select(i => i.Group).Distinct().Select(group => (group, b))).ToLookup(x => x.group, x => x.b);
        foreach (var item in pack.Items.Where(i => !keep.Contains(i.Id)).OrderBy(i => i.Quality).ToArray())
        {
            var storage = matching[item.Group];
            var destination = storage.FirstOrDefault(b => b.Items.Count < b.Capacity && Move(pack, b, item));
            if (destination != null) result.Deposited++;
            else if (!storage.Any()) result.Unmatched++;
            else if (storage.Any() && storage.All(b => b.Items.Count >= b.Capacity))
                result.Full[item.Group] = result.Full.TryGetValue(item.Group, out int n) ? n + 1 : 1;
        }
        if (!restock) return result;
        foreach (var target in targets)
        {
            int need = target.Value - pack.Items.Count(i => i.Supply == target.Key);
            if (need <= 0) continue;
            var sources = bins.SelectMany(b => b.Items.Where(i => !i.Protected && i.Supply == target.Key).Select(i => (b, i)))
                .OrderByDescending(x => x.i.Quality).ThenByDescending(x => x.b.Role == Role.ProducerOutput)
                .ThenBy(x => x.b.Distance).ThenBy(x => x.i.Id).ToArray();
            foreach (var source in sources)
            {
                if (need == 0 || pack.Items.Count >= pack.Capacity) break;
                if (Move(source.b, pack, source.i)) { result.Restocked++; need--; }
            }
            if (need > 0)
            {
                result.Low[target.Key.ToString()] = need;
                result.PackFull |= pack.Items.Count >= pack.Capacity;
            }
        }
        return result;
    }
}
