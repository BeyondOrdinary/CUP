using System.Collections;
using System.Collections.Generic;

/// <summary>
/// A Hashtable that gives its values in the order they were added. .NET hashes strings differently in every run, and the generator numbers
/// states in the order it walks its tables, so with a Hashtable the same grammar gave a different parser each time.
/// </summary>
public class OrderedTable
{
	private readonly OrderedDictionary<object, object> _items;

	public OrderedTable() : this(0) { }

	public OrderedTable(int capacity) { _items = new OrderedDictionary<object, object>(capacity); }

	private OrderedTable(OrderedTable other) { _items = new OrderedDictionary<object, object>(other._items); }

	/// <summary>The value, or null when there is none, as a Hashtable gives it.</summary>
	public object this[object key]
	{
		get { return _items.TryGetValue(key, out object value) ? value : null; }
		set { _items[key] = value; }
	}

	public int Count { get { return _items.Count; } }

	public ICollection Values { get { return _items.Values; } }

	public bool ContainsKey(object key) { return _items.ContainsKey(key); }

	public void Remove(object key) { _items.Remove(key); }

	public object Clone() { return new OrderedTable(this); }
}
