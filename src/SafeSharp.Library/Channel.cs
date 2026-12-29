using System.Collections.Generic;
using SafeSharp.Library;

namespace SafeSharp
{
    /// <summary>ADR-0056. Ordinary code with a lock: nothing about it is trusted.</summary>
    public sealed class Channel<T>
    {
        private readonly Locked<ChannelContent<T>> _content;

        public Channel(int capacity)
        {
            if (capacity < 1)
            {
                Failure.ArgumentOutOfRange();
            }

            _content = new Locked<ChannelContent<T>>(new ChannelContent<T>(capacity));
        }

        public bool Send(T item)
        {
            var send = new ChannelSend<T>(item);
            _content.WaitFor(ref send);
            return send.IsSent;
        }

        public bool Receive(out T? item)
        {
            var receive = new ChannelReceive<T>();
            _content.WaitFor(ref receive);
            item = receive.Take();
            return receive.IsReceived;
        }

        public void Complete()
        {
            var complete = new ChannelComplete<T>();
            _content.Change(ref complete);
        }
    }
}

namespace SafeSharp.Library
{
    internal sealed class ChannelContent<T>
    {
        public readonly Queue<T> Items = new Queue<T>();
        public readonly int Capacity;
        public bool IsComplete;

        public ChannelContent(int capacity)
        {
            Capacity = capacity;
        }
    }

    internal sealed class ChannelSend<T> : IAttempt<ChannelContent<T>>
    {
        private T? _item;

        public ChannelSend(T item)
        {
            _item = item;
        }

        public bool IsSent { get; private set; }

        public bool CanChange(in ChannelContent<T> content) => content.IsComplete || content.Items.Count < content.Capacity;

        public void Change(ref ChannelContent<T> content)
        {
            if (!content.IsComplete)
            {
                content.Items.Enqueue(Slot.Take(ref _item)!);
                IsSent = true;
            }
        }
    }

    internal sealed class ChannelReceive<T> : IAttempt<ChannelContent<T>>
    {
        private T? _item;

        public bool IsReceived { get; private set; }

        public bool CanChange(in ChannelContent<T> content) => content.IsComplete || content.Items.Count > 0;

        public void Change(ref ChannelContent<T> content)
        {
            IsReceived = content.Items.TryDequeue(out var item);
            _item = item;
        }

        public T? Take()
        {
            return Slot.Take(ref _item);
        }
    }

    internal sealed class ChannelComplete<T> : IChange<ChannelContent<T>>
    {
        public void Change(ref ChannelContent<T> content)
        {
            content.IsComplete = true;
        }
    }
}
