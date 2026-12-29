using SafeSharp.Library;

namespace SafeSharp
{
    /// <summary>ADR-0056. With a lock, so that there is no second mechanism to trust. That is slower than one instruction.</summary>
    public sealed class AtomicLong
    {
        private readonly Locked<long> _value;

        public AtomicLong(long value)
        {
            _value = new Locked<long>(value);
        }

        public long Read() => Change(AtomicKind.Add, 0, 0);

        public long Add(long amount) => Change(AtomicKind.Add, amount, 0) + amount;

        public long Exchange(long value) => Change(AtomicKind.Exchange, value, 0);

        public long CompareExchange(long value, long expected) => Change(AtomicKind.CompareExchange, value, expected);

        private long Change(AtomicKind kind, long operand, long expected)
        {
            var change = new AtomicChange(kind, operand, expected);
            _value.Change(ref change);
            return change.Before;
        }
    }
}

namespace SafeSharp.Library
{
    internal enum AtomicKind
    {
        Add,
        Exchange,
        CompareExchange,
    }

    internal struct AtomicChange : IChange<long>
    {
        private readonly AtomicKind _kind;
        private readonly long _operand;
        private readonly long _expected;

        public AtomicChange(AtomicKind kind, long operand, long expected)
        {
            _kind = kind;
            _operand = operand;
            _expected = expected;
            Before = 0;
        }

        public long Before { get; private set; }

        public void Change(ref long value)
        {
            Before = value;
            if (_kind == AtomicKind.Add)
            {
                value += _operand;
            }
            else if (_kind == AtomicKind.Exchange || value == _expected)
            {
                value = _operand;
            }
        }
    }
}
