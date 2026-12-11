using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace QolCraft;

internal sealed class LockBook
{
    readonly Dictionary<int, HashSet<int>> bags = new();
    readonly string directory;
    string loaded;
    bool dirty;
    public LockBook(string directory) => this.directory = directory;
    string PathFor(string save)
    {
        using var hash = SHA256.Create();
        var key = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(save))).Replace("-", "");
        return Path.Combine(directory, key + ".locks");
    }
    public void Load(string save)
    {
        bags.Clear();
        loaded = save;
        dirty = false;
        if (string.IsNullOrEmpty(save) || !File.Exists(PathFor(save))) return;
        foreach (var line in File.ReadLines(PathFor(save)))
        {
            var pair = line.Split(' ');
            if (pair.Length == 2 && int.TryParse(pair[0], out int bag) && int.TryParse(pair[1], out int id)) Set(bag, id, true);
        }
        dirty = false;
    }
    public bool Has(int bag, int id) => bags.TryGetValue(bag, out var ids) && ids.Contains(id);
    public void Set(int bag, int id, bool value)
    {
        if (!bags.TryGetValue(bag, out var ids))
        {
            if (!value) return;
            bags[bag] = ids = new();
        }
        dirty |= value ? ids.Add(id) : ids.Remove(id);
    }
    public void Saved(string save)
    {
        if (string.IsNullOrEmpty(save) || string.IsNullOrEmpty(loaded) || (!dirty && save == loaded)) return;
        Directory.CreateDirectory(directory);
        var path = PathFor(save);
        var tmp = path + ".tmp";
        File.WriteAllLines(tmp, bags.SelectMany(b => b.Value.Select(id => $"{b.Key} {id}")));
        if (File.Exists(path)) File.Replace(tmp, path, null);
        else File.Move(tmp, path);
        if (save == loaded) dirty = false;
    }
}
