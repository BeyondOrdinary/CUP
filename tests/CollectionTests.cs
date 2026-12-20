using CUP;
using Xunit;

public class CollectionTests
{
    [Fact]
    public void RemovingUpdatingAndCloningPreserveInsertionOrder()
    {
        var table = new OrderedTable { ["A"] = "a", ["B"] = "b" };
        table.Remove("A");
        table["C"] = "c";
        table["B"] = "updated";
        Assert.Null(table["A"]);
        Assert.Equal(["updated", "c"], table.Values.Cast<string>());

        var clone = (OrderedTable)table.Clone();
        Assert.Equal(["updated", "c"], clone.Values.Cast<string>());
        clone.Remove("B");
        clone["B"] = "new";
        Assert.Equal(["c", "new"], clone.Values.Cast<string>());
        Assert.Equal(["updated", "c"], table.Values.Cast<string>());
    }

    private sealed class CountingItem(production rule) : lalr_item(rule)
    {
        public int HashCalls { get; private set; }
        public override int GetHashCode()
        {
            HashCalls++;
            return int.MinValue;
        }
    }

    [Fact]
    public void EveryHashValueCanBeCached()
    {
        var item = new CountingItem(new production(new non_terminal("cached"), [], 0));
        var set = new lalr_item_set();
        set.add(item);
        int before = item.HashCalls;
        Assert.Equal(int.MinValue, set.GetHashCode());
        Assert.Equal(int.MinValue, set.GetHashCode());
        Assert.Equal(before + 1, item.HashCalls);
    }

    [Fact]
    public void ItemHashIncludesAllCoresAndIgnoresOrderAndLookaheads()
    {
        var lhs = new non_terminal("test");
        var items = Enumerable.Range(0, 8)
            .Select(_ => new lalr_item(new production(lhs, [], 0))).ToArray();
        var forward = new lalr_item_set();
        var reverse = new lalr_item_set();
        Assert.Equal(0, forward.GetHashCode());
        int expected = 0;
        foreach (var item in items)
        {
            forward.add(item);
            expected ^= item.GetHashCode();
            Assert.Equal(expected, forward.GetHashCode());
        }
        foreach (var item in items.Reverse())
        {
            var other = new lalr_item(item.the_production());
            other.lookahead().add(terminal.EOF);
            reverse.add(other);
        }
        Assert.Equal(forward, reverse);
        Assert.Equal(forward.GetHashCode(), reverse.GetHashCode());
        var clone = new lalr_item_set(forward);
        forward.remove(items[^1]);
        Assert.Equal(expected ^ items[^1].GetHashCode(), forward.GetHashCode());
        Assert.Equal(expected, clone.GetHashCode());
        forward.add(items[^1]);
        Assert.Equal(expected, forward.GetHashCode());
    }
}
