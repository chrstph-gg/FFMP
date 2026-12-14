namespace FFMP;

/// <summary>
/// Thread-safe progress display. Each update is printed on its own line, so it doesn't
/// get mangled by log output from files being processed in parallel.
/// </summary>
public class ProgressBar : IDisposable
{
    private const int BarWidth = 30;

    private readonly object _lock = new();
    private readonly int _total;
    private int _current;

    public ProgressBar(int total)
    {
        _total = Math.Max(total, 1);
        Print();
    }

    /// <summary>Marks one more file as finished (successfully or not).</summary>
    public void Increment()
    {
        lock (_lock)
        {
            if (_current < _total)
            {
                _current++;
            }

            Print();
        }
    }

    private void Print()
    {
        var filled = _current * BarWidth / _total;
        var percent = _current * 100.0 / _total;
        Console.WriteLine($"Progress: [{new string('#', filled)}{new string('-', BarWidth - filled)}] " +
                          $"{_current}/{_total} ({percent:F1}%)");
    }

    public void Dispose()
    {
    }
}
