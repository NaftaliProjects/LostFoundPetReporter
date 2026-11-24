using System.Threading.Channels;

namespace LostFoundPetReporter.API.Services.BackgroundServices
{
    public interface IMatchingQueue
    {
        ValueTask QueueForMatchingAsync(Report report);
        ValueTask<Report> DequeueAsync(CancellationToken cancellationToken = default);
    }

    public class MatchingQueue : IMatchingQueue
    {
        private readonly Channel<Report> _queue = Channel.CreateUnbounded<Report>();

        public ValueTask QueueForMatchingAsync(Report report)
            => _queue.Writer.WriteAsync(report);

        public ValueTask<Report> DequeueAsync(CancellationToken cancellationToken)
            => _queue.Reader.ReadAsync(cancellationToken);
    }
}
