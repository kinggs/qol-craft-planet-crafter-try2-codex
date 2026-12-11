using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace QolCraft;

[TestFixture]
internal class PolicyTests
{
    static Item Iron(int id) => new() { Id = id, Group = "Iron" };
    static Item Food(int id, int quality, bool protect = false) => new() { Id = id, Group = "Food" + quality, Supply = Supply.Food, Quality = quality, Protected = protect };
    static Bin Bag(int id, int size, Role role, params Item[] items) => new() { Id = id, Capacity = size, Role = role, Distance = id, Items = items.ToList() };
    static Outcome Run(Bin pack, Bin[] bins, int target = 0, bool pull = true) => Stock.Run(pack, bins,
        new Dictionary<Supply, int> { { Supply.Food, target } }, pull, (_, _, _) => true);
    [TestCase("[private]", true)]
    [TestCase("Iron (Private)", true)]
    [TestCase("PRIVATE", true)]
    [TestCase("Deprived", false)]
    [TestCase("privateer", false)]
    [TestCase("nonprivate", false)]
    [TestCase("iron_private", false)]
    [TestCase(null, false)]
    public void LabelBoundary(string label, bool expected) => Assert.That(Stock.IsPrivate(label), Is.EqualTo(expected));

    [Test]
    public void PartialFitAcrossMatchingStorage()
    {
        var pack = Bag(1, 12, Role.Excluded, Enumerable.Range(1, 10).Select(Iron).ToArray());
        var a = Bag(2, 4, Role.CommunalStorage, Iron(12));
        var b = Bag(3, 5, Role.CommunalStorage, Iron(13));
        var result = Run(pack, new[] { a, b });
        Assert.That(result.Deposited, Is.EqualTo(7));
        Assert.That(result.Full["Iron"], Is.EqualTo(3));
        Assert.That(pack.Items.Count, Is.EqualTo(3));
    }
    [TestCase(Role.ProducerOutput)]
    [TestCase(Role.Excluded)]
    [TestCase(Role.CommunalStorage)]
    public void OnlyOccupiedCommunalMatchesAcceptExtras(Role role)
    {
        var occupied = Bag(2, 5, role, Iron(2));
        var result = Run(Bag(1, 1, Role.Excluded, Iron(1)), new[] { occupied, Bag(3, 8, Role.CommunalStorage) });
        Assert.That(result.Deposited, Is.EqualTo(role == Role.CommunalStorage ? 1 : 0));
    }
    [Test]
    public void KeepBestAndLockedBeforeDeposit()
    {
        var pack = Bag(1, 4, Role.Excluded, Food(1, 25), Food(2, 60), Food(3, 10, true));
        var result = Run(pack, new[] { Bag(2, 5, Role.CommunalStorage, Food(10, 25), Food(11, 60)) }, 2);
        Assert.That(pack.Items.Select(i => i.Id), Is.EquivalentTo(new[] { 2, 3 }));
        Assert.That(result.Restocked, Is.Zero);
    }
    [TestCase(90, 10, 90)]
    [TestCase(20, 60, 60)]
    [TestCase(60, 60, 60)]
    public void PullByQualityThenProducer(int lockerQuality, int producerQuality, int best)
    {
        var pack = Bag(1, 1, Role.Excluded, Iron(1));
        var locker = Bag(2, 4, Role.CommunalStorage, Iron(2), Food(3, lockerQuality));
        var machine = Bag(3, 5, Role.ProducerOutput, Food(4, producerQuality));
        var result = Run(pack, new[] { locker, machine, Bag(4, 2, Role.Excluded, Food(5, 999)) }, 1);
        Assert.That(result.Deposited, Is.EqualTo(1));
        Assert.That(pack.Items.Single().Quality, Is.EqualTo(best));
        Assert.That(pack.Items.Single().Id, Is.EqualTo(producerQuality >= lockerQuality ? 4 : 3));
    }
    [Test]
    public void NativeRejectionLeavesBothSnapshotsIntact()
    {
        var pack = Bag(1, 1, Role.Excluded, Iron(1));
        var locker = Bag(2, 3, Role.CommunalStorage, Iron(2), Food(3, 30));
        var result = Stock.Run(pack, new[] { locker }, new Dictionary<Supply, int> { { Supply.Food, 1 } }, true, (_, _, _) => false);
        Assert.That(pack.Items.Single().Id, Is.EqualTo(1));
        Assert.That(locker.Items.Count, Is.EqualTo(2));
        Assert.That(result.PackFull, Is.True);
        Assert.That(result.Low["Food"], Is.EqualTo(1));
    }
    [Test]
    public void RestockTogglePreservesReserveAndSuppressesPull()
    {
        var pack = Bag(1, 4, Role.Excluded, Food(1, 20));
        var result = Run(pack, new[] { Bag(2, 3, Role.CommunalStorage, Food(2, 20)) }, 2, false);
        Assert.That(pack.Items.Single().Id, Is.EqualTo(1));
        Assert.That(result.Low, Is.Empty);
    }
    [Test]
    public void BusyAndShortagesReachFeedback()
    {
        var result = Run(Bag(1, 5, Role.Excluded), Array.Empty<Bin>(), 2);
        result.Busy = 1;
        Assert.That(result.Summary(id => id), Is.EqualTo("Low: Food ×2 · Busy: 1"));
    }
    [Test]
    public void ReportedShortfallFitsWithoutZeroCounts()
    {
        var result = new Outcome { Unmatched = 2 };
        result.Low["Oxygen"] = 1;
        Assert.That(Outcome.HudText(result.Summary(id => id)), Is.EqualTo("Low: Oxygen ×1 · No match: 2"));
    }
    [Test]
    public void PartialFitUsesDisplayNameInLogAndHud()
    {
        var result = new Outcome { Deposited = 7 };
        result.Full["Vegetable3Growable"] = 1;
        string log = result.Summary(id => id == "Vegetable3Growable" ? "Haricots" : null);
        Assert.That(log, Is.EqualTo("Deposited 7 · Full: Haricots ×1"));
        Assert.That(Outcome.HudText(log), Is.EqualTo(log));
        Assert.That(result.Summary(id => null), Does.Contain("Full: item ×1"));
    }
    [Test]
    public void LongMixedSummaryKeepsCompleteClausesAndFullLog()
    {
        var result = new Outcome { Deposited = 1, Restocked = 3, Busy = 2 };
        result.Full["Veg"] = 2;
        string log = result.Summary(id => "Beans");
        Assert.That(log, Does.EndWith("Restocked 3 · Busy: 2"));
        Assert.That(Outcome.HudText(log), Is.EqualTo("Deposited 1 · Full: Beans ×2…"));
    }
    [Test]
    public void EmptyResultIsReadable()
    {
        Assert.That(new Outcome().Summary(id => id), Is.EqualTo("Nothing to move"));
    }
    [Test]
    public void SaveRollsBackUnwrittenChangesAndIsolatesWorldAndBag()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var locks = new LockBook(dir);
            locks.Load("../World A");
            locks.Set(2, 5, true);
            Assert.That(Directory.GetFiles(dir), Is.Empty);
            locks.Saved("../World A");
            locks.Set(2, 5, false);
            locks.Load("../World A");
            Assert.That(locks.Has(2, 5), Is.True);
            Assert.That(locks.Has(3, 5), Is.False);
            locks.Saved("Clone");
            locks.Load("B");
            Assert.That(locks.Has(2, 5), Is.False);
            locks.Load("Clone");
            Assert.That(locks.Has(2, 5), Is.True);
            locks.Set(2, 5, false);
            locks.Saved("Clone");
            locks.Load("Clone");
            Assert.That(locks.Has(2, 5), Is.False);
        }
        finally { Directory.Delete(dir, true); }
    }
    [TestCase(Kind.Hello)]
    [TestCase(Kind.Ack)]
    [TestCase(Kind.Deposit)]
    [TestCase(Kind.SetLock)]
    [TestCase(Kind.Locks)]
    [TestCase(Kind.Result)]
    public void ProtocolRoundTripAndRejectTruncation(Kind kind)
    {
        var bytes = Wire.Encode(new Packet { Kind = kind, Serial = 7, Text = "guest · version", Ids = new[] { 1, 7, 99 }, Locked = true, Item = 123 });
        var decoded = Wire.Decode(bytes);
        Assert.That(decoded.Serial, Is.EqualTo(7));
        Assert.That(decoded.Kind, Is.EqualTo(kind));
        if (kind == Kind.Locks) Assert.That(decoded.Ids, Is.EqualTo(new[] { 1, 7, 99 }));
        if (kind == Kind.SetLock) Assert.That((decoded.Locked, decoded.Item), Is.EqualTo((true, 123)));
        if (kind == Kind.Hello || kind == Kind.Ack || kind == Kind.Result) Assert.That(decoded.Text, Is.EqualTo("guest · version"));
        for (int i = 0; i < bytes.Length; i++) Assert.That(Wire.Decode(bytes.Take(i).ToArray()), Is.Null);
        Assert.That(Wire.Decode(bytes.Append((byte)1).ToArray()), Is.Null);
    }
    [Test]
    public void TwoGuestsCompeteForOneSlotAndReplayAfterHello()
    {
        var peers = new Peers();
        var locker = Bag(3, 2, Role.CommunalStorage, Iron(30));
        var packs = new[] { Bag(1, 1, Role.Excluded, Iron(10)), Bag(2, 1, Role.Excluded, Iron(20)) };
        var request = new Packet { Kind = Kind.Deposit, Serial = 1 };
        int Execute(ulong sender)
        {
            if (!peers.Accept(sender, request)) return -1;
            return Run(packs[(int)sender - 1], new[] { locker }).Deposited;
        }
        Assert.That(Execute(1), Is.EqualTo(-1));
        Assert.That(peers.Hello(1, "build", "build"), Is.True);
        Assert.That(peers.Hello(2, "build", "build"), Is.True);
        Assert.That(Execute(1), Is.EqualTo(1));
        Assert.That(Execute(2), Is.Zero);
        peers.Hello(1, "build", "build");
        Assert.That(Execute(1), Is.EqualTo(-1));
        peers.Disconnect(1);
        Assert.That(Execute(1), Is.EqualTo(-1));
        Assert.That(peers.Hello(1, "old", "build"), Is.False);
        Assert.That(peers.Hello(1, "build", "build"), Is.True);
        Assert.That(Execute(1), Is.Zero);
        Assert.That(packs.SelectMany(b => b.Items).Concat(locker.Items).Select(i => i.Id), Is.EquivalentTo(new[] { 10, 20, 30 }));
    }
    [TestCase(0, 1)]
    [TestCase(101, 1)]
    [TestCase(20, 21)]
    public void RejectOutOfPolicyGuestPreferences(byte radius, byte target)
    {
        var bytes = Wire.Encode(new Packet { Kind = Kind.Deposit, Reach = radius, Water = target });
        Assert.That(Wire.Decode(bytes), Is.Null);
    }
    [Test]
    public void GuestPreferencesRoundTrip()
    {
        var p = Wire.Decode(Wire.Encode(new Packet { Kind = Kind.Deposit, Reach = 15, Sight = true, Restock = false, Producers = true, Water = 3, Food = 4, Oxygen = 1, Purify = 2 }));
        Assert.That((p.Reach, p.Sight, p.Restock, p.Producers), (Is.EqualTo(((byte)15, true, false, true))));
        Assert.That(new[] { p.Water, p.Food, p.Oxygen, p.Purify }, Is.EqualTo(new byte[] { 3, 4, 1, 2 }));
    }
    [TestCase(0, 1)]
    [TestCase(2, 1)]
    [TestCase(1, 0)]
    [TestCase(1, 7)]
    public void RejectUnknownFrames(byte protocol, byte type) => Assert.That(Wire.Decode(new byte[] { protocol, type, 0, 0, 0, 0 }), Is.Null);
}
