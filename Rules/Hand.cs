namespace BlameTheRef.Rules;

/// <summary>The referee's tools during a match: a draw pile, a hand and a discard pile.</summary>
internal sealed class Hand
{
    private readonly Rng _rng;
    private readonly int _size;
    private readonly List<Tool> _drawPile;
    private readonly List<Tool> _discard = [];
    private readonly List<Tool> _tools = [];

    public Hand(IEnumerable<Tool> tools, int size, Rng rng)
    {
        _drawPile = tools.ToList();
        _size = size;
        _rng = rng;
        DrawUpTo(size);
    }

    public IReadOnlyList<Tool> Tools => _tools.ToList();

    /// <summary>Discards everything but the kept tool, then draws the next hand.</summary>
    public void Refill(Tool? keep, int extra)
    {
        if (keep is not null) _tools.Remove(keep);
        _discard.AddRange(_tools);
        _tools.Clear();
        if (keep is not null) _tools.Add(keep);
        DrawUpTo(_size + extra);
    }

    private void DrawUpTo(int count)
    {
        while (_tools.Count < count)
        {
            if (_drawPile.Count == 0)
            {
                if (_discard.Count == 0) return;
                _drawPile.AddRange(_discard);
                _discard.Clear();
            }
            var index = _rng.Next(_drawPile.Count);
            _tools.Add(_drawPile[index]);
            _drawPile.RemoveAt(index);
        }
    }
}
