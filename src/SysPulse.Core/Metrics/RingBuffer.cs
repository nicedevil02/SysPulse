namespace SysPulse.Core.Metrics;

/// <summary>
/// Fixed-capacity circular buffer with zero allocations during steady-state pushing.
/// </summary>
/// <typeparam name="T">Unmanaged value type stored in the buffer.</typeparam>
public sealed class RingBuffer<T> where T : struct
{
    private readonly T[] _buffer;
    private int _head;
    private int _count;

    public int Capacity => _buffer.Length;
    public int Count => _count;

    public RingBuffer(int capacity = 120)
    {
        if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be positive.");
        _buffer = new T[capacity];
        _head = 0;
        _count = 0;
    }

    public void Push(T value)
    {
        _buffer[_head] = value;
        _head = (_head + 1) % _buffer.Length;
        if (_count < _buffer.Length)
        {
            _count++;
        }
    }

    public void Clear()
    {
        _head = 0;
        _count = 0;
        Array.Clear(_buffer, 0, _buffer.Length);
    }

    /// <summary>
    /// Gets item at chronological index i (0 is oldest available, Count - 1 is newest).
    /// </summary>
    public T this[int index]
    {
        get
        {
            if ((uint)index >= (uint)_count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            int start = (_head - _count + _buffer.Length) % _buffer.Length;
            int actualIdx = (start + index) % _buffer.Length;
            return _buffer[actualIdx];
        }
    }

    /// <summary>
    /// Copies chronological values into destination span without heap allocation.
    /// </summary>
    public int CopyTo(Span<T> destination)
    {
        int toCopy = Math.Min(_count, destination.Length);
        int start = (_head - _count + _buffer.Length) % _buffer.Length;

        for (int i = 0; i < toCopy; i++)
        {
            int idx = (start + i) % _buffer.Length;
            destination[i] = _buffer[idx];
        }

        return toCopy;
    }
}
